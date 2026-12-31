using JoinRpg.Common.WebInfrastructure;
using JoinRpg.IdPortal;
using JoinRpg.IdPortal.Components;
using JoinRpg.IdPortal.Components.Account;
using JoinRpg.IdPortal.Components.Account.Pages;
using JoinRpg.IdPortal.OAuthServer;
using JoinRpg.IdPortal.WebApi;
using JoinRpg.Web.Identity.SiteBanners;
using Microsoft.Extensions.Options;

var app = WebApplication.CreateBuilder(args).ConfigureServices().Build();

// Configure the HTTP request pipeline.
if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Error", createScopeForErrors: true);
}

// OAuth-клиентам нужен ответ протокола (JSON, WWW-Authenticate), а островам — код ответа, а не HTML-страница.
app.UseWhen(context => !OAuthServerRegistration.IsProtocolPath(context.Request.Path)
        && !WebApiRegistration.IsWebApiPath(context.Request.Path),
    branch => branch.UseStatusCodePagesWithReExecute("/Error/{0}", createScopeForStatusCodePages: true));

app.UseErrorPageReExecuteAsGet();

app.UseRouting();

app.UseJoinRequestLogging();

app.UseAuthentication().UseAuthorization();


app.UseAntiforgery();

// Мимо аутентификации: перевыпуск cookie читает пользователя из БД и ставит файлу no-store
app.MapStaticAssets().ShortCircuit();
app.MapRazorComponents<App>()
    .AddInteractiveServerRenderMode()
    .AddInteractiveWebAssemblyRenderMode()
    .AddAdditionalAssemblies(typeof(JoinRpg.IdPortal.Client._Imports).Assembly);

app.MapJoinHealthChecks();

// Add additional endpoints required by the Identity /Account Razor components.
app.MapAdditionalIdentityEndpoints();
app.MapJoinExternalLoginEndpoints("/Account/ExternalLogin", callbackAction: ExternalLogin.LoginCallbackAction);

app.Map("/user/{userId:int}", (int userId, IOptions<JoinRpgHostNamesOptions> options) => TypedResults.Redirect("https://" + options.Value.MainHost + "/user/" + userId));

app.MapJoinSiteBanner();

app.MapIdPortalWebApi();

app.MapJoinOAuthServer();

app.Run();

public partial class Program { }
