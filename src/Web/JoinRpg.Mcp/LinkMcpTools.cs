using System.ComponentModel;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters.Claims.Accommodation;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Web.Accommodation;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectCommon.Projects;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace JoinRpg.Mcp;

[McpServerToolType]
public sealed class LinkMcpTools(
    IUriLocator<IProjectEntityId> entityLocator,
    IUriLocator<UserIdentification> userLocator,
    ICharacterUriLocator characterLocator,
    IProjectUriLocator projectLocator,
    IAccommodationUriLocator accommodationLocator,
    McpAuthContext authContext)
{
    private const int MaxIds = 50;

    [McpHumanDescription("Даёт ссылки на страницы сайта: персонажей, заявок, полей, сюжетов и других")]
    [McpServerTool(Name = "get_links", ReadOnly = true, Destructive = false, OpenWorld = false), Description(
        "Ссылки на страницы joinrpg.ru по id любых типов из ответов других инструментов: персонажей, групп, заявок, " +
        "полей и их вариантов, сюжетов, вводных, обсуждений, комментариев, пользователей, проектов. " +
        "Вызывай, когда пользователю нужна ссылка: адреса сайта сам не составляй и не угадывай. " +
        "url — основная страница. editUrl — страница правки, если она отдельная; если её нет, используй url. " +
        "Инструмент не проверяет, что объект существует и что у пользователя есть право на страницу: это сделает сайт.")]
    public IReadOnlyCollection<McpEntityLinks> GetLinks(
        [Description("Список id, от 1 до 50, можно разных типов сразу и из разных проектов. Каждый — строкой, целиком, " +
            "как пришёл в ответе: например, CharacterId(1-2), ProjectFieldId(1-2), UserId(1)")]
        List<string> ids)
    {
        if (ids is not { Count: > 0 and <= MaxIds })
        {
            throw new McpException($"В ids нужно от 1 до {MaxIds} id, а передано {ids?.Count ?? 0}.");
        }

        // Сначала все проверки, потом ссылки: одна неверная строка отклоняет весь вызов.
        return [.. ids.Select(Parse).ToList().Select(GetLinks)];
    }

    /// <returns><see cref="UserIdentification"/> или id из проекта, на который дано согласие.</returns>
    private object Parse(string? value)
    {
        // У пользователя проекта нет, поэтому общий парсер его не знает.
        if (UserIdentification.TryParseExact(value, out var userId))
        {
            return userId;
        }

        if (!ProjectEntityIdParser.TryParseId(value, out var id, strict: true))
        {
            throw new McpException(
                $"Не удалось понять id {McpEntityIdFormat.Shorten(value is null ? "null" : $"«{value}»")}. "
                + "Нужна строка вида CharacterId(1-2) или UserId(1). "
                + "Id бери из ответов других инструментов, целиком и без изменений.");
        }

        _ = authContext.GetGrantedProject(id);
        return id;
    }

    private McpEntityLinks GetLinks(object id) => new()
    {
        Id = id.ToString()!,
        Url = (id is UserIdentification userId ? userLocator.GetUri(userId) : entityLocator.GetUri((IProjectEntityId)id)).AbsoluteUri,
        // Группы здесь нет намеренно: у корневой и спецгрупп страницы правки не бывает, а по id их не отличить.
        EditUrl = (id switch
        {
            CharacterIdentification characterId => characterLocator.GetEditUri(characterId),
            ProjectRolesListIdentification rolesListId => projectLocator.GetRoleGridEditUri(rolesListId),
            AccommodationTypeIdentification roomTypeId => accommodationLocator.GetEditRoomTypeUri(roomTypeId),
            _ => null,
        })?.AbsoluteUri,
    };
}
