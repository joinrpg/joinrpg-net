namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// <see cref="JoinLoadingMessage"/> рендерит <see cref="JoinAlert"/> с ролью status — после перевода
/// алерта на собственные классы сообщение об ожидании не зависит от Bootstrap CSS.
/// </summary>
public class JoinLoadingMessageTest
{
    [Fact]
    public void RendersDefaultMessage()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinLoadingMessage>();

        var alert = cut.Find("div.join-alert");
        alert.TextContent.Trim().ShouldBe("Идет загрузка…");
        alert.ClassList.ShouldAllBe(c => c != "alert" && !c.StartsWith("alert-"));
    }

    [Fact]
    public void RendersCustomMessage()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinLoadingMessage>(p => p
            .Add(x => x.Message, "Подождите…"));

        cut.Find("div.join-alert").TextContent.Trim().ShouldBe("Подождите…");
    }

    [Fact]
    public void HasRoleStatus()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinLoadingMessage>();

        cut.Find("div.join-alert").GetAttribute("role").ShouldBe("status");
    }

    [Fact]
    public void AdditionalAttributes_ArePassedToAlert()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinLoadingMessage>(p => p
            .AddUnmatched("id", "message")
            .AddUnmatched("class", "extra"));

        var alert = cut.Find("#message");
        alert.GetAttribute("class").ShouldBe("join-alert extra");
        alert.GetAttribute("role").ShouldBe("status");
    }

    [Fact]
    public void ExplicitRole_ReplacesOwn()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinLoadingMessage>(p => p.AddUnmatched("role", "none"));

        cut.Find("div.join-alert").GetAttribute("role").ShouldBe("none");
    }
}
