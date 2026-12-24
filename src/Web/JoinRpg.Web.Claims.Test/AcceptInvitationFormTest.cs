using JoinRpg.Common.WebComponents;
using JoinRpg.DomainTypes;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Web.Claims.Test;

/// <summary>
/// Остров «Принятие приглашения»: причину отказа сервера показывает,
/// а сырой текст неожиданной ошибки — нет (#5735).
/// </summary>
public class AcceptInvitationFormTest : BunitContext
{
    private static readonly ClaimIdentification ClaimId = new(new ProjectIdentification(123), 45);

    private readonly FakeClaimOperationClient client = new();

    public AcceptInvitationFormTest()
    {
        Services.AddSingleton<IClaimOperationClient>(client);
        Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    // Остров пререндерится (WebAssemblyPrerendered): до загрузки WebAssembly форма видна, но заблокирована, а не заменена заглушкой.
    [Fact]
    public void PrerenderedFormIsVisibleButDisabled()
    {
        SetRendererInfo(new RendererInfo("Static", isInteractive: false));

        var cut = Render<AcceptInvitationForm>(parameters => parameters
            .Add(c => c.ClaimId, ClaimId)
            .Add(c => c.RequestedSensitiveData, new RequestedSensitiveDataView(false, false, false)));

        cut.Find("form fieldset[disabled] button[type=submit]").TextContent.ShouldContain("Принять приглашение");
    }

    private async Task<IRenderedComponent<AcceptInvitationForm>> Submit()
    {
        var cut = Render<AcceptInvitationForm>(parameters => parameters
            .Add(c => c.ClaimId, ClaimId)
            .Add(c => c.RequestedSensitiveData, new RequestedSensitiveDataView(false, false, false)));
        await cut.Find("form").SubmitAsync();
        return cut;
    }

    // #5706: игрок видит, к каким именно данным просят доступ.
    [Fact]
    public void ConsentNamesRequestedData()
    {
        var cut = Render<AcceptInvitationForm>(parameters => parameters
            .Add(c => c.ClaimId, ClaimId)
            .Add(c => c.RequestedSensitiveData, new RequestedSensitiveDataView(Passport: true, RegistrationAddress: false, BirthDate: true)));

        cut.Markup.ShouldContain("Мастера игры просят доступ к паспортным данным и дате рождения из вашего профиля.");
        // #6325: пояснение оформляется через JoinDescription, а не Bootstrap-класс help-block.
        cut.FindAll(".join-description").Any(e => e.TextContent.Contains("паспортным данным")).ShouldBeTrue();
        cut.FindAll(".help-block").ShouldBeEmpty();
    }

    [Fact]
    public void NoConsentCheckboxWhenNothingRequested()
    {
        var cut = Render<AcceptInvitationForm>(parameters => parameters
            .Add(c => c.ClaimId, ClaimId)
            .Add(c => c.RequestedSensitiveData, new RequestedSensitiveDataView(false, false, false)));

        cut.Markup.ShouldNotContain("Предоставить доступ к защищённым данным");
    }

    /// <summary>
    /// Пока приглашение принимается, кнопка в прогрессе; после успеха страница перезагружается, и прогресс
    /// остаётся до перезагрузки (#6696).
    /// </summary>
    [Fact]
    public async Task ButtonKeepsProgress_WhileAcceptingAndAfterSuccess()
    {
        var gate = new TaskCompletionSource();
        client.Gate = gate.Task;
        var cut = Render<AcceptInvitationForm>(parameters => parameters
            .Add(c => c.ClaimId, ClaimId)
            .Add(c => c.RequestedSensitiveData, new RequestedSensitiveDataView(false, false, false)));

        // bUnit, как и браузер, после нажатия на кнопку отправки отправляет форму.
        var submit = cut.Find("button[type=submit]").ClickAsync(new MouseEventArgs());
        cut.Find("button[type=submit]").TextContent.ShouldContain("Принимаем...");

        gate.SetResult();
        await submit;

        cut.Find("button[type=submit]").TextContent.ShouldContain("Принимаем...");
    }

    [Fact]
    public async Task ButtonExitsProgress_AfterRefusal()
    {
        client.Failure = new ServerProblemException("Проект заблокирован");
        var cut = Render<AcceptInvitationForm>(parameters => parameters
            .Add(c => c.ClaimId, ClaimId)
            .Add(c => c.RequestedSensitiveData, new RequestedSensitiveDataView(false, false, false)));

        await cut.Find("button[type=submit]").ClickAsync(new MouseEventArgs());

        cut.Markup.ShouldContain("Проект заблокирован");
        cut.Find("button[type=submit]").TextContent.ShouldContain("Принять приглашение");
        cut.Find("button[type=submit]").TextContent.ShouldNotContain("Принимаем...");
    }

    [Fact]
    public async Task RefusalReasonIsShown()
    {
        client.Failure = new ServerProblemException("Проект заблокирован на время восстановления данных, изменения в нём сейчас невозможны");

        var cut = await Submit();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain(
            "Проект заблокирован на время восстановления данных, изменения в нём сейчас невозможны"));
    }

    [Fact]
    public async Task UnexpectedFailureShowsGenericText()
    {
        client.Failure = new HttpRequestException("Response status code does not indicate success: 502 (Bad Gateway).");

        var cut = await Submit();

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось принять приглашение"));
        cut.Markup.ShouldNotContain("Bad Gateway");
    }
}
