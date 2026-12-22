namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// <see cref="JoinErrorMessage"/> рендерит <see cref="JoinAlert"/> в вариации Danger с ролью alert —
/// после перевода алерта на собственные классы сообщение об ошибке не зависит от Bootstrap CSS.
/// </summary>
public class JoinErrorMessageTest
{
    [Fact]
    public void RendersDefaultErrorMessage()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinErrorMessage>();

        var alert = cut.Find("div.join-alert");
        alert.ClassList.ShouldContain("join-alert--danger");
        alert.TextContent.Trim().ShouldBe("Произошла ошибка…");
        alert.ClassList.ShouldAllBe(c => c != "alert" && !c.StartsWith("alert-"));
    }

    [Fact]
    public void RendersChildContent()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinErrorMessage>(p => p
            .AddChildContent("Сбой сохранения"));

        cut.Find("div.join-alert").TextContent.Trim().ShouldBe("Сбой сохранения");
    }

    [Fact]
    public void HasRoleAlert()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinErrorMessage>();

        cut.Find("div.join-alert").GetAttribute("role").ShouldBe("alert");
    }

    [Fact]
    public void AdditionalAttributes_ArePassedToAlert()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinErrorMessage>(p => p
            .AddUnmatched("id", "message")
            .AddUnmatched("class", "extra"));

        var alert = cut.Find("#message");
        alert.GetAttribute("class").ShouldBe("join-alert join-alert--danger extra");
        alert.GetAttribute("role").ShouldBe("alert");
    }

    [Fact]
    public void ExplicitRole_ReplacesOwn()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinErrorMessage>(p => p.AddUnmatched("role", "none"));

        cut.Find("div.join-alert").GetAttribute("role").ShouldBe("none");
    }
}
