using JoinRpg.Common.WebComponents;
using JoinRpg.IdPortal.Client.ApiClients;
using JoinRpg.IdPortal.Client.OAuth;
using JoinRpg.IdPortal.Client.OAuthAdmin;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddJoinRpgWebComponents();

builder.Services.AddHttpClient<IConnectedAppsClient, ConnectedAppsHttpClient>(ConfigureClient);
builder.Services.AddHttpClient<IOAuthClientsClient, OAuthClientsHttpClient>(ConfigureClient);

await builder.Build().RunAsync();

void ConfigureClient(HttpClient client) => client.BaseAddress = new Uri(builder.HostEnvironment.BaseAddress);
