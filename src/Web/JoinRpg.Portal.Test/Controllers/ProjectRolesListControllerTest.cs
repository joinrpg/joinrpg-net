using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Portal.Controllers.WebApi;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectMasterTools.ProjectRolesLists;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Test.Controllers;

/// <summary>
/// Без <c>[ApiController]</c> невалидная сетка ролей не отсекается сама — проверяет контроллер
/// и отвечает текстом, который форма покажет мастеру (#6438).
/// </summary>
public class ProjectRolesListControllerTest
{
    private static readonly ProjectIdentification ProjectId = new(1611);

    [Fact]
    public async Task Create_InvalidModelIsRejectedBeforeService()
    {
        var client = new FakeClient();
        var controller = new ProjectRolesListController(client, client);
        controller.ModelState.AddModelError(nameof(AddProjectRolesListViewModel.Name), "Укажите название сетки ролей");

        var result = await controller.Create(ProjectId, new AddProjectRolesListViewModel());

        result.Result.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBe("Укажите название сетки ролей");
        client.Called.ShouldBeFalse();
    }

    [Fact]
    public async Task Create_NoBodyIsBadRequest()
    {
        var client = new FakeClient();

        var result = await new ProjectRolesListController(client, client).Create(ProjectId, null);

        _ = result.Result.ShouldBeOfType<BadRequestObjectResult>();
        client.Called.ShouldBeFalse();
    }

    [Fact]
    public async Task Create_ValidModelIsCreated()
    {
        var client = new FakeClient();

        var result = await new ProjectRolesListController(client, client)
            .Create(ProjectId, new AddProjectRolesListViewModel { Name = "Сетка" });

        _ = result.Result.ShouldBeOfType<OkObjectResult>();
        client.Called.ShouldBeTrue();
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Update_EmptyNameIsRejectedBeforeService(string name)
    {
        var client = new FakeClient();

        var result = await new ProjectRolesListController(client, client).Update(ProjectId, RolesList(name));

        result.Result.ShouldBeOfType<BadRequestObjectResult>().Value.ShouldBe("Укажите название сетки ролей");
        client.Called.ShouldBeFalse();
    }

    [Fact]
    public async Task Update_NamedListIsUpdated()
    {
        var client = new FakeClient();

        var result = await new ProjectRolesListController(client, client).Update(ProjectId, RolesList("Сетка"));

        _ = result.Result.ShouldBeOfType<OkObjectResult>();
        client.Called.ShouldBeTrue();
    }

    private static ProjectRolesList RolesList(string name)
        => new AddProjectRolesListViewModel { Name = name }.ToDomain(ProjectId, 5);

    private sealed class FakeClient : IProjectRolesListClient, IRolesListSelectorClient
    {
        public bool Called { get; private set; }

        private static readonly ProjectRolesListViewModel EmptyList = new([], HasEditAccess: true);

        public Task<ProjectRolesListViewModel> Create(ProjectIdentification projectId, AddProjectRolesListViewModel model)
        {
            Called = true;
            return Task.FromResult(EmptyList);
        }

        public Task<ProjectRolesListViewModel> Update(ProjectRolesList model)
        {
            Called = true;
            return Task.FromResult(EmptyList);
        }

        public Task<ProjectRolesListViewModel> GetList(ProjectIdentification projectId) => throw new NotSupportedException();
        public Task<ProjectRolesList> GetById(ProjectRolesListIdentification id) => throw new NotSupportedException();
        public Task Remove(ProjectRolesListIdentification id) => throw new NotSupportedException();
        public Task<ProjectRolesListViewModel> SetDefault(ProjectRolesListIdentification id) => throw new NotSupportedException();
        public Task<ProjectRolesListDto[]> GetRolesListsList(ProjectIdentification projectId) => throw new NotSupportedException();
    }
}
