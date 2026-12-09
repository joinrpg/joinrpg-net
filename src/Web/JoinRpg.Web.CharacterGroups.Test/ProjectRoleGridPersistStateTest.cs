using Bunit.TestDoubles;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Web.CharacterGroups.ProjectRoleGrid;
using JoinRpg.Web.ProjectCommon;
using JoinRpg.Web.ProjectCommon.Projects;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Web.CharacterGroups.Test;

/// <summary>
/// Сетка ролей пререндерится на сервере. Загруженные при этом данные едут в состояние страницы, иначе
/// WebAssembly грузит сетку второй раз, а пока грузит — показывает «Идет загрузка...» вместо таблицы.
/// </summary>
public class ProjectRoleGridPersistStateTest
{
    private static readonly ProjectIdentification ProjectId = new(1);
    private static readonly ProjectRolesListIdentification RolesListId = new(ProjectId, 2);
    private static readonly CharacterGroupIdentification RootGroupId = new(ProjectId, 3);
    private static readonly CharacterIdentification CharacterId = new(ProjectId, 7);

    private static readonly UserLinkViewModel PlayerLink = new(new UserIdentification(42), "Игрок", ViewMode.Show);
    private static readonly UserLinkViewModel FieldUser = new(new UserIdentification(43), "Мастер", ViewMode.Show);

    private sealed class CountingClient : IProjectRoleGridClient
    {
        public int Calls { get; private set; }

        public Task<ProjectRoleGridViewResult> GetRoleGrid(ProjectRolesListIdentification id)
        {
            Calls++;
            return Task.FromResult(new ProjectRoleGridViewResult(HasAccess: true, CreateGrid(id), NoAccess: null));
        }

        public Task<ProjectRoleGridViewResult> GetRoleGridForPlot(PlotElementIdentification plotElementId)
            => throw new NotSupportedException();

        public Task<ProjectRoleGridViewResult> GetClassicRoleGrid(ProjectIdentification projectId, CharacterGroupIdentification? groupId, bool hotOnly = false)
            => throw new NotSupportedException();
    }

    private static ProjectRoleGridViewModel CreateGrid(ProjectRolesListIdentification id)
    {
        var header = new ProjectRoleGridGroupHeaderRowViewModel(
            new CharacterGroupLinkSlimViewModel(RootGroupId, "Все роли", IsPublic: true, IsActive: true),
            DescriptionHtml: "<p>Описание группы</p>",
            CharacterGroupType.Regular);

        var charRow = new ProjectRoleGridCharacterRowViewModel(
            new CharacterLinkWithEditViewModel(
                new CharacterLinkSlimViewModel(CharacterId, "Персонаж", IsActive: true, ViewMode.Show),
                CanEdit: false,
                ClaimId: null),
            new PlayerCellViewModel(
                new CharacterApplyViewModel(CharacterId, CharacterBusyStatusView.HasPlayer, SlotCount: null, IsHot: false, IsAvailable: false),
                Contacts: null,
                PlayerLink),
            new GroupsCellViewModel([new CharacterGroupLinkSlimViewModel(RootGroupId, "Все роли", IsPublic: true, IsActive: true)]),
            FieldValues: [new ProjectRoleGridFieldValueViewModel("<b>значение</b>"), new ProjectRoleGridFieldValueViewModel("", [FieldUser])],
            RootGroupId);

        return new ProjectRoleGridViewModel(
            id,
            Name: "Сетка " + id.ProjectRolesListId,
            CanEditGroups: false,
            CanEditRoles: false,
            HasMasterAccess: false,
            HasPlayerColumn: true,
            HasGroupsColumn: true,
            FieldColumnNames: ["Поле", "Ответственный"],
            Rows: [header, charRow],
            RolesGridGroupsViewMode.Sections,
            RootGroupId,
            CharacterGroupType.Root,
            SuppressFieldLabels: false,
            DefaultClaimProjectStatus: null);
    }

    private static (BunitContext Context, BunitPersistentComponentState State, CountingClient Client) CreateContext()
    {
        var ctx = new BunitContext();
        var client = new CountingClient();
        ctx.Services.AddSingleton<IProjectRoleGridClient>(client);
        ctx.Services.AddSingleton<IProjectUriLocator>(new ProjectRoleGridLoadFailureTest.StubProjectUriLocator());
        var state = ctx.AddBunitPersistentComponentState();
        ctx.ComponentFactories.AddStub<GroupEditMenu.GroupEditMenu>();
        ctx.ComponentFactories.AddStub<CharacterGroupLink>();
        ctx.ComponentFactories.AddStub<CharacterLinkWithEdit>();
        ctx.ComponentFactories.AddStub<ProjectRoleGridPlayerCell>();
        ctx.ComponentFactories.AddStub<ProjectRoleGridFieldValue>();
        return (ctx, state, client);
    }

    private static IRenderedComponent<ProjectRoleGrid.ProjectRoleGrid> RenderGrid(BunitContext ctx, ProjectRolesListIdentification id)
        => ctx.Render<ProjectRoleGrid.ProjectRoleGrid>(p => p
            .Add(x => x.RolesListId, id)
            .Add(x => x.ShowHeader, false));

    [Fact]
    public void PrerenderedGridIsRestoredWithoutSecondLoad()
    {
        var (ctx, state, client) = CreateContext();
        using var context = ctx;

        _ = RenderGrid(ctx, RolesListId);
        state.TriggerOnPersisting();

        // Второй рендер — как WebAssembly после пререндера: данные берёт из состояния страницы.
        var cut = RenderGrid(ctx, RolesListId);

        client.Calls.ShouldBe(1);
        cut.Markup.ShouldContain("<p>Описание группы</p>");
        cut.FindComponent<Stub<ProjectRoleGridPlayerCell>>().Instance.Parameters
            .Get(x => x.Player).Link.ShouldBe(PlayerLink);
        var fieldValues = cut.FindComponents<Stub<ProjectRoleGridFieldValue>>()
            .Select(f => f.Instance.Parameters.Get(x => x.Model)).ToList();
        fieldValues[0].Markup.Value.ShouldBe("<b>значение</b>");
        fieldValues[1].UserLinks.ShouldNotBeNull().ShouldBe([FieldUser]);
    }

    /// <summary>На странице бывает несколько сеток (вводные «сетка ролей», ADR029) — каждая получает свои данные.</summary>
    [Fact]
    public void DifferentGridsDoNotShareState()
    {
        var (ctx, state, client) = CreateContext();
        using var context = ctx;

        _ = RenderGrid(ctx, RolesListId);
        state.TriggerOnPersisting();

        _ = RenderGrid(ctx, new ProjectRolesListIdentification(ProjectId, 5));

        client.Calls.ShouldBe(2);
    }
}
