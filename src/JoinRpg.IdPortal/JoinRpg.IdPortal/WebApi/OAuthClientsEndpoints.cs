using JoinRpg.IdPortal.Client.OAuthAdmin;
using Microsoft.AspNetCore.Http.HttpResults;

namespace JoinRpg.IdPortal.WebApi;

internal static class OAuthClientsEndpoints
{
    public static void MapOAuthClients(this RouteGroupBuilder api)
    {
        var clients = api.MapGroup("admin/oauth-clients")
            .RequireAuthorization(policy => policy.RequireRole(Security.AdminRoleName))
            .AddEndpointFilter(HandleRefusalAsync);

        clients.MapGet("", async (IOAuthClientsClient client) => TypedResults.Ok(await client.GetClientsAsync()));
        clients.MapGet("details", async (string clientId, IOAuthClientsClient client)
            => TypedResults.Ok(await client.GetClientAsync(clientId)));

        clients.MapPost("create", async (OAuthClientModel model, IOAuthClientsClient client)
            => Secret(await client.CreateAsync(model)));
        clients.MapPost("update", async (OAuthClientModel model, IOAuthClientsClient client)
            => Secret(await client.UpdateAsync(model)));
        clients.MapPost("delete", async (OAuthClientRequest request, IOAuthClientsClient client) =>
        {
            await client.DeleteAsync(request.ClientId);
            return TypedResults.NoContent();
        });
        clients.MapPost("regenerate-secret", async (OAuthClientRequest request, IOAuthClientsClient client)
            => Secret(await client.RegenerateSecretAsync(request.ClientId)));
        clients.MapPost("create-resource-server", async (OAuthResourceServerModel model, IOAuthClientsClient client)
            => Secret(await client.CreateResourceServerAsync(model)));
    }

    private static Ok<OAuthClientSecretResponse> Secret(string? secret) => TypedResults.Ok(new OAuthClientSecretResponse(secret));

    private static async ValueTask<object?> HandleRefusalAsync(
        EndpointFilterInvocationContext context, EndpointFilterDelegate next)
    {
        // В ответах бывают секреты клиентов: их нельзя оставлять в кеше.
        context.HttpContext.Response.Headers.CacheControl = "no-store";
        try
        {
            return await next(context);
        }
        catch (OAuthClientRefusedException exception)
        {
            return TypedResults.Problem(title: exception.Message, statusCode: exception.StatusCode);
        }
    }
}
