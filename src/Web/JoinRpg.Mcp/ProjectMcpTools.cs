using System.ComponentModel;
using JoinRpg.DomainTypes;
using JoinRpg.Interfaces;
using JoinRpg.WebPortal.Managers.Projects;
using ModelContextProtocol;
using ModelContextProtocol.Server;

namespace JoinRpg.Mcp;

[McpServerToolType]
public sealed class ProjectMcpTools(
    IProjectApiViewService projectApiViewService,
    ICurrentUserAccessor currentUserAccessor,
    McpAuthContext authContext)
{
    internal const int MaxFieldsPerCall = 50;

    [McpHumanDescription("Показывает проекты, к которым вы дали доступ")]
    [McpServerTool(Name = "list_projects", ReadOnly = true, Destructive = false, OpenWorld = false), Description(
        "Активные проекты, где пользователь — мастер, из числа выбранных на экране согласия OAuth; архивных здесь нет. " +
        "Всегда вызывай первым, чтобы получить id проектов для остальных инструментов.")]
    public async Task<IReadOnlyCollection<McpProjectHeader>> ListProjects()
    {
        var projects = await projectApiViewService.ListMasterProjects(currentUserAccessor.UserIdentification);
        return [.. projects
            .Select(project => new McpProjectHeader
            {
                ProjectId = new ProjectIdentification(project.ProjectId),
                ProjectName = project.ProjectName,
            })
            .Where(project => authContext.IsProjectGranted(project.ProjectId))];
    }

    [McpHumanDescription("Показывает поля проекта и названия вариантов их значений")]
    [McpServerTool(Name = "get_project_overview", ReadOnly = true, Destructive = false, OpenWorld = false), Description(
        "Все активные поля проекта: id, название, тип, обязательность и названия вариантов (variants есть только у " +
        "полей с вариантами). showForGroups — поле есть только у персонажей из этих групп, «Раса: Эльф» — у тех, у кого в " +
        "поле «Раса» выбран вариант «Эльф», «Раса: любой вариант» — у тех, у кого «Раса» заполнена; нет в ответе — поле есть у всех. " +
        "Вызывай один раз на проект, когда дело касается полей: понять поля из get_characters и get_claims (там нет названий " +
        "полей), найти персонажей, заявки или сюжеты по значению поля, создать или изменить персонажа. Для поиска по имени, " +
        "чтения обсуждений, сюжетов и списка мастеров не нужен. " +
        "Id вариантов, спецгрупп и описания вариантов здесь нет: выбери нужные поля и запроси их в get_project_fields. " +
        "Группы персонажей — в get_project_groups. isNameField = true — поле с именем персонажа, у остальных его нет в ответе.")]
    public async Task<McpProjectOverview> GetProjectOverview(
        [Description("Id проекта")] ProjectIdentification projectId)
    {
        var project = authContext.GetGrantedProject(projectId);
        return McpProjectOverview.From(project, await projectApiViewService.GetOverview(project));
    }

    // fieldIds — именно List: почему не массив и не интерфейс — см. CharacterMcpTools.GetCharacters.
    [McpHumanDescription(
        "Загружает подробности выбранных полей: описания вариантов, связанные с ними группы, видимость, права игрока")]
    [McpServerTool(Name = "get_project_fields", ReadOnly = true, Destructive = false, OpenWorld = false), Description(
        "Подробности нескольких полей по их id одним вызовом: варианты с id и описаниями в HTML (valueList), спецгруппы, " +
        "видимость, кто может менять значение (editAccess: MasterOnly — только мастер, PlayerAfterApproval — ещё и игрок " +
        "после принятия заявки, Player — игрок и до принятия), для каких групп поле доступно (showForGroupIds; пусто — для всех). masterDescription варианта — " +
        "описание для мастеров: не пересказывай его в текстах для игрока. " +
        "Вызывай, когда нужны id варианта, спецгруппа, видимость поля или кто его меняет, — только для нужных полей, а не для всех подряд; id полей бери из " +
        "get_project_overview. specialGroupId — спецгруппа поля, characterGroupId варианта — спецгруппа варианта: их " +
        "принимают list_characters, search_claims и get_plots_for_target. " +
        "Удалённые поля и варианты (isActive = false) тоже отдаются: у персонажей могли остаться их значения. " +
        "Заполнить удалённое поле или добавить удалённый вариант нельзя, но у MultiSelect при правке передавай и " +
        "те удалённые варианты, которые у персонажа уже выбраны, если мастер не просил их убрать: иначе они пропадут.")]
    public async Task<IReadOnlyCollection<McpProjectField>> GetProjectFields(
        [Description("Id полей одного проекта, не больше 50")] List<ProjectFieldIdentification> fieldIds)
    {
        var project = authContext.GetGrantedProjectOfAll(fieldIds);

        if (fieldIds.Count > MaxFieldsPerCall)
        {
            throw new McpException(
                $"Передано {fieldIds.Count} id полей, а за один вызов можно не больше {MaxFieldsPerCall}. "
                + "Раздели список на несколько вызовов.");
        }

        var requested = fieldIds.Select(id => id.ProjectFieldId).ToHashSet();
        var fields = (await projectApiViewService.GetFieldsMetadata(project)).Fields
            .Where(field => requested.Contains(field.ProjectFieldId))
            .Select(field => McpProjectField.From(project, field))
            .ToArray();

        var notFound = fieldIds.Except(fields.Select(field => field.ProjectFieldId)).ToArray();
        return notFound.Length == 0
            ? fields
            : throw new McpException(
                $"Не найдены поля: {string.Join<ProjectFieldIdentification>(", ", notFound)}. "
                + "Проверь id через get_project_overview и повтори вызов без них.");
    }

    [McpHumanDescription("Показывает дерево групп персонажей")]
    [McpServerTool(Name = "get_project_groups", ReadOnly = true, Destructive = false, OpenWorld = false), Description(
        "Дерево обычных групп персонажей проекта; directParentGroupIds — непосредственные родители, их может быть " +
        "несколько, у корневой группы их нет. Спецгрупп полей и вариантов здесь нет: они в get_project_fields.")]
    public async Task<IReadOnlyCollection<McpProjectGroup>> GetProjectGroups(
        [Description("Id проекта")] ProjectIdentification projectId)
    {
        var project = authContext.GetGrantedProject(projectId);
        return [.. (await projectApiViewService.GetOverview(project)).Groups
            .Where(group => !group.IsSpecial)
            .Select(group => McpProjectGroup.From(project, group))];
    }

    [McpHumanDescription(
        "Показывает мастеров проекта, в том числе скрытых от игроков: имя, роль, описание и права на сайте. " +
        "Контакты из профиля ассистент не видит")]
    [McpServerTool(Name = "get_masters", ReadOnly = true, Destructive = false, OpenWorld = false), Description(
        "Действующие мастера проекта: кто за что отвечает и что может делать на joinrpg.ru. " +
        "role — роль в проекте свободным текстом; description — подробнее, исходный markdown, нет в ответе — не заполнено; " +
        "permissions — права на сайте, пустой список — только базовый мастерский доступ. " +
        "Отсюда бери id мастера для responsibleMasterUserId в search_claims и имя ответственного мастера по его id " +
        "(если id здесь нет, это бывший мастер). " +
        "В списке есть и мастера, скрытые от игроков, и отличить их нельзя: не называй состав мастеров в текстах " +
        "для игрока без подтверждения пользователя. Отдельных полей с контактами нет, но мастер мог написать их " +
        "в description: игроку без подтверждения пользователя их тоже не передавай.")]
    public async Task<IReadOnlyCollection<McpProjectMaster>> GetMasters(
        [Description("Id проекта")] ProjectIdentification projectId)
    {
        var masters = await projectApiViewService.GetMasters(authContext.GetGrantedProject(projectId));
        return [.. masters.Select(McpProjectMaster.From)];
    }
}
