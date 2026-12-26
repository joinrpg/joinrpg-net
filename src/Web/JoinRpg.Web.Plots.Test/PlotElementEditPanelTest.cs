using Bunit.TestDoubles;
using JoinRpg.DomainTypes;
using JoinRpg.Web.Plots.Elements;
using JoinRpg.Web.Plots.Folders;
using JoinRpg.Web.ProjectCommon;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Web.Plots.Test;

public class PlotElementEditPanelTest
{
    private static readonly ProjectIdentification ProjectId = new(1);

    private static BunitContext CreateContext()
    {
        var ctx = new BunitContext();
        ctx.Services.AddLogging();
        ctx.ComponentFactories.AddStub<PlotFolderSelector>();
        ctx.ComponentFactories.AddStub<RolesListSelector>();
        ctx.ComponentFactories.AddStub<CharacterSelector>();
        ctx.ComponentFactories.AddStub<CharacterGroupSelector>();
        return ctx;
    }

    // Панель живёт внутри PlotElementEditForm: сообщениям об ошибках нужен контекст формы.
    private static IRenderedComponent<PlotElementEditPanel> RenderPanel(BunitContext ctx, PlotElementViewModelBase model)
        => ctx.Render<PlotElementEditPanel>(p => p
            .Add(x => x.Model, model)
            .AddCascadingValue(new EditContext(model)));

    [Fact]
    public void SwitchToHandout_ShouldShowHandoutContent()
    {
        using var ctx = CreateContext();
        var model = new PlotElementCreateViewModel
        {
            ProjectId = ProjectId,
            ElementType = PlotElementTypeView.RegularPlot,
            HasPlotEditAccess = true,
            Content = PlotElementCreateViewModel.GetDefaultContent(),
        };

        var cut = RenderPanel(ctx, model);

        cut.Markup.ShouldContain("Текст вводной");
        cut.Markup.ShouldNotContain("Что выдать");

        cut.Find($"input[type=radio][value='{PlotElementTypeView.Handout}']")
           .Change(PlotElementTypeView.Handout.ToString());

        cut.Markup.ShouldContain("Что выдать");
        cut.Markup.ShouldNotContain("Текст вводной");
    }

    [Fact]
    public void SwitchBackToRegularPlot_ShouldShowTextareaContent()
    {
        using var ctx = CreateContext();
        var model = new PlotElementCreateViewModel
        {
            ProjectId = ProjectId,
            ElementType = PlotElementTypeView.Handout,
            HasPlotEditAccess = true,
            Content = "test",
        };

        var cut = RenderPanel(ctx, model);

        cut.Markup.ShouldContain("Что выдать");

        cut.Find($"input[type=radio][value='{PlotElementTypeView.RegularPlot}']")
           .Change(PlotElementTypeView.RegularPlot.ToString());

        cut.Markup.ShouldContain("Текст вводной");
        cut.Markup.ShouldNotContain("Что выдать");
    }

    [Fact]
    public void MasterOnly_CheckboxVisible_WhenRegularPlot()
    {
        using var ctx = CreateContext();
        var model = new PlotElementCreateViewModel
        {
            ProjectId = ProjectId,
            ElementType = PlotElementTypeView.RegularPlot,
            HasPlotEditAccess = true,
            Content = PlotElementCreateViewModel.GetDefaultContent(),
        };

        var cut = RenderPanel(ctx, model);

        cut.Markup.ShouldContain("Мастерский текст");
    }

    [Fact]
    public void MasterOnly_CheckboxHidden_WhenHandout()
    {
        using var ctx = CreateContext();
        var model = new PlotElementCreateViewModel
        {
            ProjectId = ProjectId,
            ElementType = PlotElementTypeView.Handout,
            HasPlotEditAccess = true,
            Content = "test",
        };

        var cut = RenderPanel(ctx, model);

        cut.Markup.ShouldNotContain("Мастерский текст");
    }

    [Fact]
    public void MasterOnly_HidesSelectors_WhenChecked()
    {
        using var ctx = CreateContext();
        var model = new PlotElementCreateViewModel
        {
            ProjectId = ProjectId,
            ElementType = PlotElementTypeView.RegularPlot,
            HasPlotEditAccess = true,
            IsMasterOnly = true,
            Content = PlotElementCreateViewModel.GetDefaultContent(),
        };

        var cut = RenderPanel(ctx, model);

        cut.Markup.ShouldNotContain("Привязка к персонажам");
        cut.Markup.ShouldNotContain("Привязка к группам");
    }

    [Fact]
    public void MasterOnly_ShowsSelectors_WhenUnchecked()
    {
        using var ctx = CreateContext();
        var model = new PlotElementCreateViewModel
        {
            ProjectId = ProjectId,
            ElementType = PlotElementTypeView.RegularPlot,
            HasPlotEditAccess = true,
            IsMasterOnly = false,
            Content = PlotElementCreateViewModel.GetDefaultContent(),
        };

        var cut = RenderPanel(ctx, model);

        cut.Markup.ShouldContain("Привязка к персонажам");
        cut.Markup.ShouldContain("Привязка к группам");
    }

    [Fact]
    public void SwitchToRoleGrid_ShouldShowRolesListSelector_InsteadOfText()
    {
        using var ctx = CreateContext();
        var model = new PlotElementCreateViewModel
        {
            ProjectId = ProjectId,
            ElementType = PlotElementTypeView.RegularPlot,
            HasPlotEditAccess = true,
            Content = PlotElementCreateViewModel.GetDefaultContent(),
        };

        var cut = RenderPanel(ctx, model);

        // Радио создания снова показывает все три типа (фильтр PR 1 снят).
        cut.Find($"input[type=radio][value='{PlotElementTypeView.RoleGrid}']")
           .Change(PlotElementTypeView.RoleGrid.ToString());

        cut.Markup.ShouldContain("Сетка ролей");
        cut.Markup.ShouldNotContain("Текст вводной");
        cut.Markup.ShouldNotContain("Что выдать");
        // У вводной-сетки нет мастерского текста — как у раздатки.
        cut.Markup.ShouldNotContain("Мастерский текст");
        // Публиковать вводную-сетку можно сразу, как обычную.
        cut.Markup.ShouldContain("Сразу опубликовать");
    }

    [Fact]
    public void RoleGrid_ShouldShowRolesListSelector_WhenEditing()
    {
        using var ctx = CreateContext();
        var model = new PlotElementEditViewModel
        {
            ProjectId = ProjectId,
            ElementId = new(ProjectId, 2, 3),
            ElementType = PlotElementTypeView.RoleGrid,
            Content = "",
        };

        var cut = RenderPanel(ctx, model);

        cut.Markup.ShouldContain("Сетка ролей");
        cut.Markup.ShouldNotContain("Текст вводной");
    }

    /// <summary>Без права редактора сюжетов у опубликованной вводной меняется только текст, у неопубликованной — всё.</summary>
    [Theory]
    [InlineData(false, false, true)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    public void EditableFields_DependOnPublicationAndRights(bool published, bool hasManageAccess, bool canEditAll)
    {
        using var ctx = CreateContext();
        var model = new PlotElementEditViewModel
        {
            ProjectId = ProjectId,
            ElementId = new(ProjectId, 2, 3),
            ElementType = PlotElementTypeView.RegularPlot,
            Content = "Текст",
            HasPublishedVersion = published,
            HasManageAccess = hasManageAccess,
            Target = new([], []),
        };

        var cut = RenderPanel(ctx, model);

        cut.Markup.ShouldContain("Текст вводной");
        cut.FindAll("input[type=checkbox]").Count.ShouldBe(canEditAll ? 1 : 0);
        cut.HasComponent<Stub<CharacterSelector>>().ShouldBe(canEditAll);
        cut.HasComponent<Stub<CharacterGroupSelector>>().ShouldBe(canEditAll);

        model.ElementType = PlotElementTypeView.RoleGrid;
        model.ProjectRolesListName = "Двор короля";
        cut = RenderPanel(ctx, model);

        cut.HasComponent<Stub<RolesListSelector>>().ShouldBe(canEditAll);
        cut.Markup.Contains("Двор короля").ShouldBe(!canEditAll);
    }
}
