using JoinRpg.Data.Interfaces;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Interfaces;
using JoinRpg.Portal.Infrastructure;
using JoinRpg.Portal.Infrastructure.DiscoverFilters;
using JoinRpg.Web.ProjectCommon;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;

namespace JoinRpg.Portal.Test.Infrastructure;

public class CaptureNoAccessExceptionFilterTest
{
    private static DefaultHttpContext CreateHttpContext(ProjectInfo projectInfo, ICurrentUserAccessor? currentUser = null)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Items[Constants.ProjectIdName] = projectInfo.ProjectId.Value;
        httpContext.RequestServices = new TestServiceProvider()
            .WithService<IProjectMetadataRepository>(new FakeProjectMetadataRepository(projectInfo))
            .WithService<ICurrentUserAccessor>(currentUser ?? new FakeCurrentUserAccessor());
        return httpContext;
    }

    [Fact]
    public async Task OnExceptionAsync_NoAccessToProjectException_ShouldSetProjectIdInViewData()
    {
        var mock = new MockedProject();
        var httpContext = CreateHttpContext(mock.ProjectInfo);
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var context = new ExceptionContext(actionContext, new List<IFilterMetadata>())
        {
            Exception = new NoAccessToProjectException(mock.ProjectInfo),
        };

        var filter = new CaptureNoAccessExceptionFilter();

        await filter.OnExceptionAsync(context);

        var viewResult = context.Result.ShouldBeOfType<ViewResult>();
        viewResult.ViewName.ShouldBe("ErrorNoAccessToProject");
        viewResult.ViewData.ShouldNotBeNull();
        viewResult.ViewData[Constants.ProjectIdName].ShouldBe(mock.ProjectInfo.ProjectId.Value);
        viewResult.Model.ShouldBeOfType<NoAccessToProjectViewModel>();
    }

    /// <summary>Непубличных мастеров видят только мастера проекта (ADR019, §3), и решает это смотрящий.</summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task OnExceptionAsync_NoAccessToProjectException_HiddenMasterIsShownOnlyToMaster(bool viewerIsMaster)
    {
        var mock = new MockedProject();
        var hiddenMaster = mock.CreateMaster();
        mock.Project.ProjectAcls.Single(acl => acl.UserId == hiddenMaster.UserId).IsPublic = false;
        mock.ReInitProjectInfo();

        var viewer = new FakeCurrentUserAccessor(viewerIsMaster ? mock.Master.UserId : mock.Player.UserId);
        var context = CreateExceptionContext(mock.ProjectInfo, new NoAccessToProjectException(mock.ProjectInfo), viewer);

        await new CaptureNoAccessExceptionFilter().OnExceptionAsync(context);

        var model = context.Result.ShouldBeOfType<ViewResult>().Model.ShouldBeOfType<NoAccessToProjectViewModel>();
        var shownMasters = model.CanGrantAccess.Select(master => master.UserId?.Value).ToList();
        shownMasters.ShouldContain(mock.Master.UserId);
        shownMasters.Contains(hiddenMaster.UserId).ShouldBe(viewerIsMaster);
    }

    [Fact]
    public async Task OnExceptionAsync_ProjectDeactivatedException_ShouldSetProjectIdInViewData()
    {
        var mock = new MockedProject();
        var httpContext = CreateHttpContext(mock.ProjectInfo);
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var context = new ExceptionContext(actionContext, new List<IFilterMetadata>())
        {
            Exception = new ProjectDeactivatedException(mock.ProjectInfo.ProjectId),
        };

        var filter = new CaptureNoAccessExceptionFilter();

        await filter.OnExceptionAsync(context);

        var viewResult = context.Result.ShouldBeOfType<ViewResult>();
        viewResult.ViewName.ShouldBe("ErrorNotActiveProject");
        viewResult.ViewData.ShouldNotBeNull();
        viewResult.ViewData[Constants.ProjectIdName].ShouldBe(mock.ProjectInfo.ProjectId.Value);
    }

    [Fact]
    public async Task OnExceptionAsync_ProjectBlockedException_ReturnsBlockedView()
    {
        var mock = new MockedProject();
        var context = CreateExceptionContext(mock.ProjectInfo, new ProjectBlockedException(mock.ProjectInfo.ProjectId));

        await new CaptureNoAccessExceptionFilter().OnExceptionAsync(context);

        var viewResult = context.Result.ShouldBeOfType<ViewResult>();
        viewResult.ViewName.ShouldBe("ErrorNotActiveProject");
        viewResult.ViewData["ProjectBlocked"].ShouldBe(true);
    }

    [Fact]
    public async Task OnExceptionAsync_OtherException_NotHandled()
    {
        var mock = new MockedProject();
        var context = CreateExceptionContext(mock.ProjectInfo, new InvalidOperationException("boom"));

        await new CaptureNoAccessExceptionFilter().OnExceptionAsync(context);

        context.Result.ShouldBeNull();
        context.ExceptionHandled.ShouldBeFalse();
    }

    private static ExceptionContext CreateExceptionContext(
        ProjectInfo projectInfo, Exception exception, ICurrentUserAccessor? currentUser = null)
        => new(new ActionContext(CreateHttpContext(projectInfo, currentUser), new RouteData(), new ActionDescriptor()), [])
        {
            Exception = exception,
        };

    private class TestServiceProvider : IServiceProvider
    {
        private readonly Dictionary<Type, object> services = new();

        public TestServiceProvider WithService<T>(T service)
        {
            services[typeof(T)] = service!;
            return this;
        }

        public object? GetService(Type serviceType) => services.TryGetValue(serviceType, out var service) ? service : null;
    }
}
