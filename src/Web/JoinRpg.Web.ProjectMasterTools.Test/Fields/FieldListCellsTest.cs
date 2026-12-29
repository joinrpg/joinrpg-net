using Bunit;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Web.ProjectCommon.Fields;
using JoinRpg.Web.ProjectMasterTools.Fields;
using Shouldly;
using Xunit;

namespace JoinRpg.Web.ProjectMasterTools.Test.Fields;

/// <summary>Ячейки таблицы полей проекта.</summary>
public class FieldListCellsTest : BunitContext
{
    [Fact]
    public void PublicField_IconIsInsideBadge()
        => Render<FieldVisibilityBadge>(p => p.Add(c => c.IsPublic, true).Add(c => c.CanPlayerView, true))
            .FindAll(".join-badge .join-icon").Count.ShouldBe(1);

    [Fact]
    public void Description_WithoutTexts_RendersNothing()
        => Render<FieldDescriptionText>(p => p.Add(c => c.Item, Field(ProjectFieldViewType.String)))
            .Markup.Trim().ShouldBeEmpty();

    [Fact]
    public void ShowPrice_NoPricedFields_False()
        => List(Field(ProjectFieldViewType.String), Field(ProjectFieldViewType.Number)).ShowPrice.ShouldBeFalse();

    [Fact]
    public void ShowPrice_OnePricedField_True()
        => List(Field(ProjectFieldViewType.String), Field(ProjectFieldViewType.Number, price: 100)).ShowPrice.ShouldBeTrue();

    /// <summary>У поля со списком цена задаётся у значений: цена самого поля не действует и не показывается.</summary>
    [Fact]
    public void ShowPrice_PriceOnFieldWithoutPricing_False()
        => List(Field(ProjectFieldViewType.Dropdown, price: 100)).ShowPrice.ShouldBeFalse();

    private static GameFieldListViewModel List(params GameFieldListItemViewModel[] items) => new(null!, items);

    private static GameFieldListItemViewModel Field(ProjectFieldViewType type, int price = 0) => new()
    {
        Id = new ProjectFieldIdentification(new ProjectIdentification(1), 1),
        Name = "Поле",
        DescriptionHtml = "", // пустое описание в БД — пустая строка, а не null
        GroupNames = [],
        Variants = [],
        FieldViewType = type,
        Price = price,
    };
}
