using JoinRpg.Blazor.Client.ApiClients;
using JoinRpg.Web.ProjectCommon.CurrentUser;
using JoinRpg.Web.UriLocators;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

namespace JoinRpg.Blazor.Client;

public class Program
{
    public static async Task Main(string[] args)
    {
        var builder = WebAssemblyHostBuilder.CreateDefault(args);

        builder.AddHttpClients();

        builder.Services.AddTransient<CsrfTokenProvider>();

        builder.Services.AddSingleton<IBaseUriProvider, NavigationManagerBaseUriProvider>();
        builder.Services.AddUriLocator();

        _ = builder.Services.AddJoinRpgWebComponents();
        _ = builder.Services.AddCurrentUserStateClient();

        await builder.Build().RunAsync();
    }


}
