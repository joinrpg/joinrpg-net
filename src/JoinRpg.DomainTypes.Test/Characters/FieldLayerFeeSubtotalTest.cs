using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims.Finances;
using JoinRpg.DomainTypes.ProjectMetadata;
using static JoinRpg.DomainTypes.Test.ProjectInfoFixture;

namespace JoinRpg.DomainTypes.Test.Characters;

/// <summary>Взнос по платным полям слоя: <see cref="FieldLayerContainer.GetFeeSubtotal"/>.</summary>
public class FieldLayerFeeSubtotalTest
{
    /// <summary>Неотмеченное платное поле в сумму не входит, но платным считается; бесплатные не считаются вовсе.</summary>
    [Fact]
    public void SumsPricedFieldsOfBothBounds()
    {
        var project = MakeProject(
            MakeField(1, ProjectFieldType.Checkbox) with { Price = 250 },
            MakeField(2, ProjectFieldType.Number, boundTo: FieldBoundTo.Claim) with { Price = 10 },
            MakeField(3, ProjectFieldType.Checkbox) with { Price = 30 },
            MakeField(4, ProjectFieldType.Checkbox),
            MakeField(5));
        var layer = new FieldLayerContainer(
            project,
            new Dictionary<int, string?> { [1] = "on", [2] = "3", [3] = "", [4] = "on", [5] = "текст" });

        layer.GetFeeSubtotal().ShouldBe(new FieldsFeeSubtotal(Fee: 250 + 30, FieldsWithFeeCount: 3));
    }

    [Fact]
    public void EmptyLayerHasNoFee()
        => FieldLayerContainer.Empty(MakeProject()).GetFeeSubtotal().ShouldBe(new FieldsFeeSubtotal(0, 0));
}
