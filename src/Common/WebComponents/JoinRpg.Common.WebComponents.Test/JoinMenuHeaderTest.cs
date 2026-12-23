namespace JoinRpg.Common.WebComponents.Test;

public class JoinMenuHeaderTest
{
    /// <summary>
    /// Заголовок — простой элемент списка со своим классом: без role, чтобы экранный диктор не принял его
    /// за пункт меню и не пытался на него перейти.
    /// </summary>
    [Fact]
    public void RendersLabelInOwnBlock_WithoutRole()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinMenuHeader>(p => p.Add(x => x.Label, "Заявка"));

        var header = cut.Find("li.join-menu-header");
        header.TextContent.ShouldBe("Заявка");
        header.HasAttribute("role").ShouldBeFalse();
    }

    [Fact]
    public void AdditionalAttributes_GoToItem_ClassIsAppended()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinMenuHeader>(p => p
            .Add(x => x.Label, "Заявка")
            .AddUnmatched("class", "extra")
            .AddUnmatched("data-test", "header"));

        var header = cut.Find("li");
        header.ClassList.ShouldBe(["join-menu-header", "extra"], ignoreOrder: true);
        header.GetAttribute("data-test").ShouldBe("header");
    }
}
