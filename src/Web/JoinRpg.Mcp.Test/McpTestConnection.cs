using System.IO.Pipelines;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using ModelContextProtocol.Server;

namespace JoinRpg.Mcp.Test;

/// <summary>Сервер и клиент SDK, соединённые в памяти.</summary>
internal sealed class McpTestConnection : IAsyncDisposable
{
    private readonly ServiceProvider services;
    private readonly Pipe toServer;
    private readonly Task serverTask;

    private McpTestConnection(ServiceProvider services, Pipe toServer, Task serverTask, McpClient client)
    {
        this.services = services;
        this.toServer = toServer;
        this.serverTask = serverTask;
        Client = client;
    }

    public McpClient Client { get; }

    public static async Task<McpTestConnection> OpenAsync(
        Action<IMcpServerBuilder> configureServer, ILoggerProvider? loggerProvider = null)
    {
        Pipe toServer = new(), toClient = new();
        var services = new ServiceCollection();
        services.AddLogging(logging =>
        {
            if (loggerProvider is not null)
            {
                logging.AddProvider(loggerProvider);
            }
        });
        configureServer(services.AddMcpServer()
            .WithStreamServerTransport(toServer.Reader.AsStream(), toClient.Writer.AsStream()));

        var provider = services.BuildServiceProvider();
        var serverTask = provider.GetRequiredService<McpServer>().RunAsync();
        var client = await McpClient.CreateAsync(
            new StreamClientTransport(toServer.Writer.AsStream(), toClient.Reader.AsStream()));

        return new McpTestConnection(provider, toServer, serverTask, client);
    }

    public async ValueTask DisposeAsync()
    {
        await Client.DisposeAsync();

        // Клиент поток не закрывает, а сервер работает, пока тот не кончится.
        await toServer.Writer.CompleteAsync();
        await serverTask.WaitAsync(TimeSpan.FromSeconds(10));
        await services.DisposeAsync();
    }
}
