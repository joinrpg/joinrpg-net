using JoinRpg.Web.Identity;
using Microsoft.AspNetCore.Identity;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JoinRpg.Portal.Test.Identity;

public class SessionRevocationIntervalTest
{
    /// <summary>
    /// Интервал задаёт общая регистрация, а не хост: иначе один из порталов остаётся с 30 минутами по умолчанию (#6380).
    /// </summary>
    [Fact]
    public void SharedIdentityRegistration_ChecksSessionEverySeconds()
    {
        using var provider = new ServiceCollection().AddJoinIdentity().BuildServiceProvider();

        provider.GetRequiredService<IOptions<SecurityStampValidatorOptions>>().Value.ValidationInterval
            .ShouldBe(TimeSpan.FromSeconds(3));
    }
}
