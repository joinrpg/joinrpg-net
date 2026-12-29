using System.Text.Json;
using JoinRpg.Domain;
using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.WebPortal.Managers.Characters;
using JoinRpg.XGameApi.Contract;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers.XGameApi;

[Route("x-game-api/{projectId}/characters"), XGameMasterAuthorize()]
public class CharacterApiController(
    ICharacterApiViewService characterApiViewService,
    ISearchApiViewService searchApiViewService) : XGameApiController()
{

    /// <summary>
    /// Load character list. If you aggressively pull characters,
    /// please use modifiedSince parameter.
    /// </summary>
    [HttpGet]
    [Route("")]
    public async Task<IEnumerable<CharacterHeader>> GetList(int projectId,
        [FromQuery]
        DateTime? modifiedSince = null)
    {
        return await characterApiViewService.GetCharacterHeaders(new ProjectIdentification(projectId), modifiedSince);
    }

    /// <summary>
    /// Character details
    /// </summary>
    [HttpGet]
    [Route("{characterId}/")]
    public async Task<CharacterInfo> GetOne(int projectId, int characterId)
    {
        return await characterApiViewService.GetCharacterInfo(new CharacterIdentification(new ProjectIdentification(projectId), characterId));
    }

    /// <summary>
    /// Character details for several characters at once. Use when you need a specific
    /// set of characters, not the full project list.
    /// </summary>
    [HttpGet]
    [Route("by-ids")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<CharacterInfo>>> GetByIds(int projectId, [FromQuery] int[] ids)
    {
        if (ids is not { Length: > 0 })
        {
            return BadRequest("ids is required");
        }

        return Ok(await characterApiViewService.GetCharactersByIds(new ProjectIdentification(projectId), ids));
    }

    /// <summary>
    /// Search characters by name within the project (same search as MCP search_characters).
    /// Returns only id and name — load details via by-ids.
    /// </summary>
    /// <param name="projectId">Project ID</param>
    /// <param name="name">Part of the character name (or character id)</param>
    [HttpGet]
    [Route("search")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<IEnumerable<CharacterSearchResult>>> Search(int projectId, [FromQuery] string? name)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return BadRequest("name is required");
        }

        return Ok(await searchApiViewService.SearchCharacters(new ProjectIdentification(projectId), name));
    }

    /// <summary>
    /// Characters belonging to a group, including nested subgroups
    /// (and field-variant special groups).
    /// </summary>
    [HttpGet]
    [Route("~/x-game-api/{projectId}/groups/{groupId}/characters")]
    public async Task<IEnumerable<CharacterInfo>> GetByGroup(int projectId, int groupId)
    {
        return await characterApiViewService.ListCharactersByGroup(
            new CharacterGroupIdentification(new ProjectIdentification(projectId), groupId));
    }

    /// <summary>
    /// Create new character
    /// </summary>
    [HttpPost]
    [Route("")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesDefaultResponseType]
    public async Task<ActionResult<CharacterHeader>> CreateCharacter(int projectId, [FromBody] CreateCharacterRequest request)
    {
        CharacterHeader character;
        try
        {
            character = await characterApiViewService.CreateCharacter(new ProjectIdentification(projectId), request);
        }
        catch (Exception ex) when (GetBadRequestText(ex) is { } text)
        {
            return BadRequest(text);
        }

        return CreatedAtAction(nameof(GetOne), new { projectId, characterId = character.CharacterId }, character);
    }

    /// <summary>
    /// Change type, visibility and claim settings of an existing character.
    /// Filled fields and regular groups stay unchanged; empty fields may get default values (e.g. PIN code).
    /// A deleted character is restored, same as when it is saved on the site; if all its groups were deleted,
    /// it is moved to the root group.
    /// Send the full set of settings: current values are returned by GET.
    /// 409 — character type can't be changed while there are active claims, the default template of the project
    /// is being closed for claims, or the project is archived or temporarily blocked.
    /// </summary>
    [HttpPost]
    [Route("{characterId}/settings")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    [ProducesDefaultResponseType]
    public async Task<ActionResult<CharacterInfo>> SetCharacterSettings(int projectId, int characterId, [FromBody] CharacterSettingsRequest request)
    {
        try
        {
            return await characterApiViewService.SetCharacterSettings(new CharacterIdentification(projectId, characterId), request);
        }
        catch (Exception ex) when (GetBadRequestText(ex) is { } text)
        {
            return BadRequest(text);
        }
    }

    /// <summary>
    /// Allows to set character fields as master
    /// </summary>
    /// <param name="projectId">Project ID</param>
    /// <param name="characterId">Character ID</param>
    /// <param name="fieldValues">
    /// Key = FieldId, Value = field value (for Select/Multiselect - id of value)
    /// Skipped values will be left unchanged.
    /// 400 when setting a value to a currently empty field that is not available to the character
    /// (deleted, not valid for its type or groups). An already filled field can still be changed or cleared.
    /// Groups are calculated by new values, so a variant and a field it opens can be sent together.
    /// 400 also when setting a claim field (boundTo = Claim) while the character has no approved claim.
    /// 400 also when changing a read-only field (nobody can change it, even a master); sending its current value is allowed.</param>
    [HttpPost]
    [Route("{characterId}/fields")]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesDefaultResponseType]
    public async Task<ActionResult<string>> SetCharacterFields(int projectId, int characterId, [FromBody] Dictionary<int, JsonElement> fieldValues)
    {
        try
        {
            await characterApiViewService.SetCharacterFields(new CharacterIdentification(projectId, characterId), fieldValues);
        }
        catch (Exception ex) when (GetBadRequestText(ex) is { } text)
        {
            return BadRequest(text);
        }
        return "ok";
    }

    /// <summary>
    /// Текст ответа 400, если клиент прислал неверные данные; <c>null</c> — ошибка не в запросе.
    /// </summary>
    private static string? GetBadRequestText(Exception exception) => exception switch
    {
        // Свой текст: в сообщении исключения есть номер персонажа, а у создаваемого его ещё нет.
        CharacterFieldRequiredException required => $"Поле «{required.FieldName}» ({required.FieldId}) обязательно, но не заполнено",
        ArgumentException
            or FieldCannotHaveValueException
            or FieldNotAvailableException
            or ClaimFieldWithoutApprovedClaimException
            or FieldValueInvalidException
            or FieldReadOnlyException
            or FieldUserValueInvalidException
            or FieldUserNotFoundException => exception.Message,
        _ => null,
    };

}
