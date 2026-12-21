namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// <see cref="StyleModifiers"/> — общий для пакета перевод варианта и размера в BEM-модификаторы
/// (стандарт 11). Вид и размер по умолчанию модификатора не дают.
/// </summary>
public class StyleModifiersTest
{
    [Theory]
    [InlineData(null, null)]
    [InlineData(VariationStyleEnum.None, null)]
    [InlineData(VariationStyleEnum.Primary, "join-badge--primary")]
    [InlineData(VariationStyleEnum.Success, "join-badge--success")]
    [InlineData(VariationStyleEnum.Info, "join-badge--info")]
    [InlineData(VariationStyleEnum.Warning, "join-badge--warning")]
    [InlineData(VariationStyleEnum.Danger, "join-badge--danger")]
    public void Variation(VariationStyleEnum? variation, string? expected)
        => StyleModifiers.Variation("join-badge", variation).ShouldBe(expected);

    [Theory]
    [InlineData(null, null)]
    [InlineData(SizeStyleEnum.Medium, null)]
    [InlineData(SizeStyleEnum.Large, "join-badge--lg")]
    [InlineData(SizeStyleEnum.Small, "join-badge--sm")]
    [InlineData(SizeStyleEnum.ExtraSmall, "join-badge--xs")]
    public void Size(SizeStyleEnum? size, string? expected)
        => StyleModifiers.Size("join-badge", size).ShouldBe(expected);

    [Fact]
    public void EveryVariationIsMapped()
    {
        foreach (var variation in Enum.GetValues<VariationStyleEnum>())
        {
            Should.NotThrow(() => StyleModifiers.Variation("join-badge", variation));
        }
    }

    [Fact]
    public void EverySizeIsMapped()
    {
        foreach (var size in Enum.GetValues<SizeStyleEnum>())
        {
            Should.NotThrow(() => StyleModifiers.Size("join-badge", size));
        }
    }

    [Theory]
    [InlineData(null, null, null, "join-button")]
    [InlineData(VariationStyleEnum.Danger, null, null, "join-button join-button--danger")]
    [InlineData(VariationStyleEnum.Danger, SizeStyleEnum.Small, null, "join-button join-button--danger join-button--sm")]
    [InlineData(null, null, SizeStyleEnum.ExtraSmall, "join-button join-button--xs")]
    [InlineData(null, SizeStyleEnum.Large, SizeStyleEnum.ExtraSmall, "join-button join-button--lg")]
    [InlineData(null, SizeStyleEnum.Medium, SizeStyleEnum.ExtraSmall, "join-button")]
    public void Build_OwnSizeWinsOverGroupSize(VariationStyleEnum? variation, SizeStyleEnum? size, SizeStyleEnum? groupSize, string expected)
        => StyleModifiers.Build("join-button", variation, size, groupSize).ShouldBe(expected);
}
