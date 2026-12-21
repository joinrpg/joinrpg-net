using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Data.Interfaces;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Interfaces;
using JoinRpg.Portal.Infrastructure.DiscoverFilters;
using JoinRpg.Portal.Infrastructure.IslandState;
using JoinRpg.Web.ProjectCommon.CurrentUser;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Portal.Test.Infrastructure.IslandState;

public class CurrentProjectAccessResultFilterTest
{
    private readonly MockedProject mock = new();

    private ProjectIdentification ProjectId => new(mock.Project.ProjectId);

    public static TheoryData<Permission> AllPermissions() => [.. Enum.GetValues<Permission>()];

    [Theory]
    [MemberData(nameof(AllPermissions))]
    public async Task MasterGetsSameAccessAsOnServer(Permission permission)
    {
        var masterWithoutMoney = mock.CreateMaster("Безденежный");
        mock.Project.ProjectAcls.Single(acl => acl.UserId == masterWithoutMoney.UserId).CanManageMoney = false;
        mock.ReInitProjectInfo();

        foreach (var userId in new[] { mock.Master.UserId, masterWithoutMoney.UserId })
        {
            var state = await RunFilter(new ViewResult(), new FakeCurrentUserAccessor(userId));

            state.HasMasterAccess(ProjectId, permission)
                .ShouldBe(mock.ProjectInfo.HasMasterAccess(new UserIdentification(userId), permission));
        }
    }

    [Fact]
    public async Task MasterOnRazorPageIsMaster()
    {
        var state = await RunFilter(new PageResult(), new FakeCurrentUserAccessor(mock.Master.UserId));

        state.HasMasterAccess(ProjectId).ShouldBeTrue();
    }

    [Fact]
    public async Task PlayerHasNoMasterAccess()
    {
        var state = await RunFilter(new ViewResult(), new FakeCurrentUserAccessor(mock.Player.UserId));

        state.Access.ShouldNotBeNull().Permissions.ShouldBeEmpty();
        state.HasMasterAccess(ProjectId).ShouldBeFalse();
    }

    [Fact]
    public async Task AnonymousHasNoMasterAccess()
    {
        var state = await RunFilter(new ViewResult(), new AnonymousCurrentUserAccessor());

        state.Access.ShouldNotBeNull().Permissions.ShouldBeEmpty();
    }

    [Fact]
    public async Task AccessOfPageProjectDoesNotApplyToOtherProject()
    {
        var state = await RunFilter(new ViewResult(), new FakeCurrentUserAccessor(mock.Master.UserId));

        state.HasMasterAccess(new ProjectIdentification(ProjectId.Value + 1)).ShouldBeFalse();
    }

    [Fact]
    public async Task NotFoundProjectLeavesNoAccess()
    {
        var state = await RunFilter(new ViewResult(), new FakeCurrentUserAccessor(mock.Master.UserId), new NotFoundProjectMetadataRepository());

        state.Access.ShouldBeNull();
    }

    [Fact]
    public async Task PageWithoutProjectLeavesNoAccess()
    {
        var state = await RunFilter(new ViewResult(), new FakeCurrentUserAccessor(mock.Master.UserId), projectId: null);

        state.Access.ShouldBeNull();
    }

    [Fact]
    public async Task WebApiResultDoesNotLoadProject()
    {
        // webapi-ответу метаданные проекта ради островов грузить незачем
        var repository = new FailingProjectMetadataRepository();

        var state = await RunFilter(new JsonResult(new { }), new FakeCurrentUserAccessor(mock.Master.UserId), repository);

        repository.Calls.ShouldBe(0);
        state.Access.ShouldBeNull();
    }

    [Fact]
    public async Task ExceptionErrorPageDoesNotLoadProject()
    {
        // Страница ошибки не трогает БД (#6232): при сбое БД повторная загрузка уронила бы и её
        var repository = new FailingProjectMetadataRepository();

        var state = await RunFilter(new PageResult(), new FakeCurrentUserAccessor(mock.Master.UserId), repository,
            httpContext => httpContext.Features.Set<IExceptionHandlerFeature>(new ExceptionHandlerFeature { Error = new InvalidOperationException() }));

        repository.Calls.ShouldBe(0);
        state.Access.ShouldBeNull();
    }

    [Fact]
    public async Task StatusCodeErrorPageDoesNotLoadProject()
    {
        // Например, перезапуск /error/429 при перегрузке
        var repository = new FailingProjectMetadataRepository();

        var state = await RunFilter(new PageResult(), new FakeCurrentUserAccessor(mock.Master.UserId), repository,
            httpContext => httpContext.Features.Set<IStatusCodeReExecuteFeature>(new StatusCodeReExecuteFeature()));

        repository.Calls.ShouldBe(0);
        state.Access.ShouldBeNull();
    }

    [Fact]
    public async Task LoadFailureDoesNotBreakPage()
    {
        var repository = new FailingProjectMetadataRepository();

        var state = await RunFilter(new ViewResult(), new FakeCurrentUserAccessor(mock.Master.UserId), repository);

        repository.Calls.ShouldBe(1);
        state.Access.ShouldBeNull();
    }

    private Task<CurrentProjectAccessState> RunFilter(IActionResult result, ICurrentUserAccessor user)
        => RunFilter(result, user, new FakeProjectMetadataRepository(mock), ProjectId.Value);

    private Task<CurrentProjectAccessState> RunFilter(
        IActionResult result,
        ICurrentUserAccessor user,
        IProjectMetadataRepository repository,
        Action<HttpContext>? configure = null)
        => RunFilter(result, user, repository, ProjectId.Value, configure);

    private Task<CurrentProjectAccessState> RunFilter(IActionResult result, ICurrentUserAccessor user, int? projectId)
        => RunFilter(result, user, new FakeProjectMetadataRepository(mock), projectId);

    private static async Task<CurrentProjectAccessState> RunFilter(
        IActionResult result,
        ICurrentUserAccessor user,
        IProjectMetadataRepository repository,
        int? projectId,
        Action<HttpContext>? configure = null)
    {
        var httpContext = new DefaultHttpContext();
        if (projectId is not null)
        {
            httpContext.Items[Constants.ProjectIdName] = projectId.Value;
        }
        configure?.Invoke(httpContext);
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var state = new CurrentProjectAccessState();
        var filter = new CurrentProjectAccessResultFilter(state, repository, user, NullLogger<CurrentProjectAccessResultFilter>.Instance);
        var nextCalled = false;

        await filter.OnResultExecutionAsync(
            new ResultExecutingContext(actionContext, [], result, controller: new object()),
            () =>
            {
                nextCalled = true;
                return Task.FromResult(new ResultExecutedContext(actionContext, [], result, controller: new object()));
            });

        nextCalled.ShouldBeTrue();
        return state;
    }

    private sealed class AnonymousCurrentUserAccessor : ICurrentUserAccessor
    {
        public int? UserIdOrDefault => null;
        public UserDisplayName DisplayName => throw new NotSupportedException();
        public bool IsAdmin => false;
        public AvatarIdentification? Avatar => null;
    }

    private sealed class NotFoundProjectMetadataRepository : IProjectMetadataRepository
    {
        public Task<ProjectInfo> GetProjectMetadata(ProjectIdentification projectId, bool ignoreCache = false)
            => throw new ProjectNotFoundException(projectId);

        public Task<ProjectDetails> GetProjectDetails(ProjectInfo projectInfo) => throw new NotSupportedException();

        public void PrimeCache(ProjectInfo projectInfo) { }
    }

    /// <summary>Сбой БД при загрузке метаданных; считает обращения.</summary>
    private sealed class FailingProjectMetadataRepository : IProjectMetadataRepository
    {
        public int Calls { get; private set; }

        public Task<ProjectInfo> GetProjectMetadata(ProjectIdentification projectId, bool ignoreCache = false)
        {
            Calls++;
            throw new InvalidOperationException("Сбой БД");
        }

        public Task<ProjectDetails> GetProjectDetails(ProjectInfo projectInfo) => throw new NotSupportedException();

        public void PrimeCache(ProjectInfo projectInfo) { }
    }
}
