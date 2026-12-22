namespace JoinRpg.Common.WebComponents.Test;

public class JoinDescriptionTest
{
    /// <summary>
    /// Пояснение рендерится со своим классом (оформление — scoped CSS компонента),
    /// а не классом <c>help-block</c> из Bootstrap 3.
    /// </summary>
    [Fact]
    public void RendersChildContentWithOwnCssClass()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinDescription>(p => p
            .AddChildContent("Пояснение"));

        var description = cut.Find(".join-description");
        description.TextContent.ShouldBe("Пояснение");
        cut.FindAll(".help-block").ShouldBeEmpty();
    }

    /// <summary>
    /// Прочие атрибуты попадают на корень: <c>id</c> нужен, чтобы поле сослалось на пояснение
    /// через <c>aria-describedby</c>; переданный <c>class</c> дописывается к собственному.
    /// </summary>
    [Fact]
    public void AdditionalAttributesReachRootAndClassIsAppended()
    {
        using var ctx = new BunitContext();

        var cut = ctx.Render<JoinDescription>(p => p
            .AddChildContent("Пояснение")
            .AddUnmatched("id", "name-help")
            .AddUnmatched("class", "extra"));

        var root = cut.Find("#name-help");
        root.ClassList.ShouldContain("join-description");
        root.ClassList.ShouldContain("extra");
        root.TextContent.ShouldBe("Пояснение");
    }
}
