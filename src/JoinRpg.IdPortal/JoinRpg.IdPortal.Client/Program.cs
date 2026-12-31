using JoinRpg.Common.WebComponents;
using JoinRpg.IdPortal.Client.ApiClients;
using JoinRpg.IdPortal.Client.OAuth;
using Microsoft.AspNetCore.Components.WebAssembly.Hosting;

var builder = WebAssemblyHostBuilder.CreateDefault(args);

builder.Services.AddAuthorizationCore();
builder.Services.AddCascadingAuthenticationState();
builder.Services.AddAuthenticationStateDeserialization();

builder.Services.AddJoinRpgWebComponents();

builder.Services.AddHttpClient<IConnectedAppsClient, ConnectedAppsHttpClient>(
    client => client.BaseAddress = new Uri(builder.HostEnvironment.BaseAddress));

await builder.Build().RunAsync();
