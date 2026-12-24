using JoinRpg.Common.WebInfrastructure.Auth;
using JoinRpg.Common.WebInfrastructure.DataProtection;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using OpenIddict.Client;
using Shouldly;
using Xunit;

namespace JoinRpg.Common.WebInfrastructure.Test.Auth;

public class AuthRegistrationTests
{
    /// <summary>
    /// Набор scope — контракт с id.joinrpg.ru: каждый должен быть разрешён клиенту,
    /// а от <c>email</c> зависит, придёт ли почта в <see cref="IJoinUserLoginHandler"/>.
    /// </summary>
    [Fact]
    public void AddJoinRpgAuthentication_RequestsOpenIdProfileAndEmail()
    {
        var configuration = new ConfigurationBuilder()
            .AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["JoinRpgOidc:ClientId"] = "test-client",
            })
            .Build();
        var services = new ServiceCollection();
        services.AddJoinRpgAuthentication<DataProtectionDbContext>(configuration);
        using var provider = services.BuildServiceProvider();

        var options = provider.GetRequiredService<IOptions<OpenIddictClientOptions>>().Value;

        options.Registrations.ShouldHaveSingleItem()
            .Scopes.ShouldBe(["openid", "profile", "email"], ignoreOrder: true);
    }
}
