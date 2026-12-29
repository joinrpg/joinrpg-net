using System.Text.Json;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Portal.Controllers.XGameApi;
using JoinRpg.WebPortal.Managers.Characters;
using JoinRpg.XGameApi.Contract;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Test.Controllers;

/// <summary>
/// x-game-api на попытку изменить поле «только для чтения» отвечает 400 с названием поля, а не 500 (ADR037 §2).
/// </summary>
public class CharacterApiControllerReadOnlyFieldTest
{
    private static readonly FieldReadOnlyException Refusal = new(new ProjectFieldIdentification(new ProjectIdentification(1), 5), "Кодовое имя");

    private readonly CharacterApiController controller = new(new RefusingService(), searchApiViewService: null!);

    [Fact]
    public async Task SetFields_ReturnsBadRequestWithFieldName()
        => ShouldBeRefusal((await controller.SetCharacterFields(1, 10, [])).Result);

    [Fact]
    public async Task Create_ReturnsBadRequestWithFieldName()
        => ShouldBeRefusal((await controller.CreateCharacter(1, null!)).Result);

    private static void ShouldBeRefusal(ActionResult? result)
        => result.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBeOfType<string>().ShouldContain("«Кодовое имя»");

    private sealed class RefusingService : ICharacterApiViewService
    {
        public Task<CharacterHeader> CreateCharacter(ProjectIdentification projectId, CreateCharacterRequest request) => throw Refusal;

        public Task SetCharacterFields(CharacterIdentification characterId, Dictionary<int, JsonElement> fieldValues) => throw Refusal;

        public Task<IReadOnlyCollection<CharacterHeader>> GetCharacterHeaders(ProjectIdentification projectId, DateTime? modifiedSince) => throw new NotSupportedException();

        public Task<CharacterInfo> GetCharacterInfo(CharacterIdentification characterId) => throw new NotSupportedException();

        public Task<IReadOnlyCollection<CharacterInfo>> GetCharactersByIds(ProjectIdentification projectId, IReadOnlyCollection<int> characterIds) => throw new NotSupportedException();

        public Task<IReadOnlyCollection<CharacterInfo>> ListCharactersByGroup(CharacterGroupIdentification groupId) => throw new NotSupportedException();

        public Task<CharacterInfo> SetCharacterSettings(CharacterIdentification characterId, CharacterSettingsRequest request) => throw new NotSupportedException();
    }
}
