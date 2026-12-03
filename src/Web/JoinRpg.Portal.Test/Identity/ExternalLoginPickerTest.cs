using Bunit;
using Joinrpg.Web.Identity;
using JoinRpg.DataModel;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Portal.Test.Identity;

public class ExternalLoginPickerTest
{
    private static BunitContext CreateContext()
    {
        var ctx = new BunitContext();
        ctx.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        ctx.Services.AddSingleton<AntiforgeryStateProvider, FakeAntiforgeryStateProvider>();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        return ctx;
    }

    [Fact]
    public void Form_RendersAntiforgeryTokenHiddenInput()
    {
        using var ctx = CreateContext();

        var cut = ctx.Render<ExternalLoginPicker>(p => p
            .Add(x => x.Providers, [new ExternalLoginScheme(UserExternalLogin.VkProvider, "ВКонтакте")]));

        // Без скрытого поля с токеном POST /Account/PerformExternalLogin отбивается antiforgery-валидацией.
        var token = cut.Find("form input[name=__RequestVerificationToken]");
        token.GetAttribute("type").ShouldBe("hidden");
        token.GetAttribute("value").ShouldBe("test-token");
    }

    [Fact]
    public void EmptyProviders_RendersDisabledMessage_AndNoForm()
    {
        using var ctx = CreateContext();

        var cut = ctx.Render<ExternalLoginPicker>(p => p.Add(x => x.Providers, []));

        cut.Markup.ShouldContain("К сожалению, логин через социальные сети выключен.");
        cut.FindAll("form").ShouldBeEmpty();
    }

    [Fact]
    public void VkProvider_RendersVkontaktePresetButton_WithProviderNameValue()
    {
        using var ctx = CreateContext();

        var cut = ctx.Render<ExternalLoginPicker>(p => p
            .Add(x => x.Providers, [new ExternalLoginScheme(UserExternalLogin.VkProvider, "ВКонтакте")])
            .Add(x => x.ReturnUrl, "/home"));

        var form = cut.Find("form");
        form.GetAttribute("action").ShouldBe("/Account/PerformExternalLogin");
        form.GetAttribute("method").ShouldBe("post");

        var returnUrl = cut.Find("input[name=ReturnUrl]");
        returnUrl.GetAttribute("type").ShouldBe("hidden");
        returnUrl.GetAttribute("value").ShouldBe("/home");

        var button = cut.Find("button[name=provider]");
        button.TextContent.ShouldContain("ВКонтакте");
        button.GetAttribute("value").ShouldBe(UserExternalLogin.VkProvider);
        button.GetAttribute("type").ShouldBe("submit");
    }

    [Fact]
    public void OtherProvider_RendersDisplayNameLabel()
    {
        using var ctx = CreateContext();

        var cut = ctx.Render<ExternalLoginPicker>(p => p
            .Add(x => x.Providers, [new ExternalLoginScheme("GitHub", "Аккаунт GitHub")]));

        var button = cut.Find("button[name=provider]");
        button.TextContent.ShouldContain("Аккаунт GitHub");
        button.GetAttribute("value").ShouldBe("GitHub");
    }

    [Fact]
    public void RendersH4SocialNetworksHeading()
    {
        using var ctx = CreateContext();

        var cut = ctx.Render<ExternalLoginPicker>(p => p.Add(x => x.Providers, []));

        cut.Find("h4").TextContent.Trim().ShouldBe("Социальные сети");
    }

    /// <summary>Токен, как его выдал бы сервер: без него AntiforgeryToken ничего не рисует.</summary>
    private sealed class FakeAntiforgeryStateProvider : AntiforgeryStateProvider
    {
        public override AntiforgeryRequestToken? GetAntiforgeryToken() => new("test-token", "__RequestVerificationToken");
    }
}
