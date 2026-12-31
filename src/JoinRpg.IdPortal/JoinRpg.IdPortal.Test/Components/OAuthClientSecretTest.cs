using Bunit;
using JoinRpg.IdPortal.Client.OAuth;
using JoinRpg.IdPortal.Client.OAuthAdmin;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Web;

namespace JoinRpg.IdPortal.Test.Components;

public class OAuthClientSecretTest : BunitContext
{
    private const string FirstSecret = "первый-секрет";

    private readonly FakeClient client = new();

    public OAuthClientSecretTest()
    {
        _ = Services.AddSingleton<IOAuthClientsClient>(client);
        JSInterop.Mode = JSRuntimeMode.Loose;
        SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
    }

    /// <summary>
    /// Сервер мог сменить секрет, а ответ не дойти: прежний, уже нерабочий, нельзя оставлять с просьбой сохранить.
    /// </summary>
    [Fact]
    public async Task SecondRegenerateFailed_HidesPreviousSecret()
    {
        var cut = Render<OAuthClientEditForm>(p => p.Add(c => c.ClientId, "client"));
        await RegenerateAsync(cut);
        cut.WaitForAssertion(() => cut.Markup.ShouldContain(FirstSecret));

        client.Failure = new HttpRequestException("обрыв");
        await RegenerateAsync(cut);

        cut.WaitForAssertion(() => cut.Markup.ShouldContain("Не удалось выполнить действие"));
        cut.Markup.ShouldNotContain(FirstSecret);
    }

    private static async Task RegenerateAsync(IRenderedComponent<OAuthClientEditForm> cut)
    {
        const string label = "Перегенерировать секрет";
        var click = cut.FindAll("button").First(b => b.TextContent.Trim() == label && b.Closest("dialog") is null)
            .ClickAsync(new MouseEventArgs());
        await cut.FindAll("dialog button").Single(b => b.TextContent.Trim() == label).ClickAsync(new MouseEventArgs());
        // В браузере событие close шлёт сам <dialog>.
        await cut.Find("dialog").TriggerEventAsync("onclose", EventArgs.Empty);
        await click;
    }

    private sealed class FakeClient : IOAuthClientsClient
    {
        public Exception? Failure { get; set; }

        public Task<OAuthClientDetails> GetClientAsync(string clientId)
            => Task.FromResult(new OAuthClientDetails(IsCimd: false, new OAuthClientModel
            {
                ClientId = clientId,
                RedirectUris = "https://example.com/callback",
                Scopes = new OAuthScopeSet { OpenId = true },
            }));

        public Task<string> RegenerateSecretAsync(string clientId)
            => Failure is null ? Task.FromResult(FirstSecret) : Task.FromException<string>(Failure);

        public Task<IReadOnlyList<OAuthClientListItem>> GetClientsAsync() => throw new NotSupportedException();
        public Task<string?> CreateAsync(OAuthClientModel client) => throw new NotSupportedException();
        public Task<string?> UpdateAsync(OAuthClientModel client) => throw new NotSupportedException();
        public Task DeleteAsync(string clientId) => throw new NotSupportedException();
        public Task<string> CreateResourceServerAsync(OAuthResourceServerModel resourceServer) => throw new NotSupportedException();
    }
}
