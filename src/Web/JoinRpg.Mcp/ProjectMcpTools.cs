using System.ComponentModel;
using JoinRpg.DomainTypes;
using JoinRpg.Interfaces;
using JoinRpg.WebPortal.Managers.Projects;
using JoinRpg.XGameApi.Contract;
using ModelContextProtocol.Server;

namespace JoinRpg.Mcp;

[McpServerToolType]
public sealed class ProjectMcpTools(
    IProjectApiViewService projectApiViewService,
    ICurrentUserAccessor currentUserAccessor,
    McpAuthContext authContext)
{
    [McpServerTool(Name = "list_projects", ReadOnly = true, Destructive = false, OpenWorld = false), Description(
        "Проекты, где пользователь — мастер, из числа выбранных на экране согласия OAuth. " +
        "Всегда вызывай первым, чтобы получить id проектов для остальных инструментов.")]
    public async Task<IReadOnlyCollection<ProjectHeader>> ListProjects()
    {
        var projects = await projectApiViewService.ListMasterProjects(currentUserAccessor.UserIdentification);
        return [.. projects.Where(p => authContext.IsProjectGranted(p.ProjectId))];
    }

    [McpServerTool(Name = "get_project_overview", ReadOnly = true, Destructive = false, OpenWorld = false), Description(
        "Дерево групп персонажей (включая спецгруппы вариантов полей) и все поля/варианты проекта " +
        "одним вызовом. Вызывай первым для проекта, прежде чем list_characters/search_characters/get_characters — " +
        "id полей, вариантов значений и групп бери отсюда, не выдумывай.")]
    public async Task<ProjectOverview> GetProjectOverview(
        [Description("Id проекта")] int projectId)
    {
        authContext.EnsureProjectGranted(projectId);
        return await projectApiViewService.GetOverview(new ProjectIdentification(projectId));
    }

    [McpServerTool(Name = "get_masters", ReadOnly = true, Destructive = false, OpenWorld = false), Description(
        "Действующие мастера проекта: кто за что отвечает и что может делать на joinrpg.ru. " +
        "role — роль в проекте свободным текстом; description — подробнее, исходный markdown, null — не заполнено; " +
        "permissions — права на сайте, пустой список — только базовый мастерский доступ. " +
        "Отсюда бери id мастера для responsibleMasterUserId в search_claims и имя ответственного мастера по его id " +
        "(если id здесь нет, это бывший мастер). " +
        "В списке есть и мастера, скрытые от игроков, и отличить их нельзя: не называй состав мастеров в текстах " +
        "для игрока без подтверждения пользователя. Отдельных полей с контактами нет, но мастер мог написать их " +
        "в description: игроку без подтверждения пользователя их тоже не передавай.")]
    public async Task<IReadOnlyCollection<ProjectMaster>> GetMasters(
        [Description("Id проекта")] int projectId)
    {
        authContext.EnsureProjectGranted(projectId);
        return await projectApiViewService.GetMasters(new ProjectIdentification(projectId));
    }
}
