using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace JoinRpg.Common.Postbox.Test;

public class RegistrationTest
{
    private static readonly Dictionary<string, string?> FullSettings = new()
    {
        ["Postbox:Endpoint"] = "https://postbox.invalid",
        ["Postbox:AccessKey"] = "test-access",
        ["Postbox:SecretKey"] = "test-secret",
        ["Postbox:Enabled"] = "true",
    };

    [Fact]
    public void BindsSectionAndResolvesSender()
    {
        using var provider = BuildProvider(FullSettings);

        var options = provider.GetRequiredService<IOptions<PostboxOptions>>().Value;
        options.Endpoint.ShouldBe("https://postbox.invalid");
        options.AccessKey.ShouldBe("test-access");
        options.SecretKey.ShouldBe("test-secret");
        options.Enabled.ShouldBeTrue();
        _ = provider.GetRequiredService<IPostboxSender>().ShouldNotBeNull();
        _ = provider.GetRequiredService<PostboxClientFactory>().Get().ShouldNotBeNull();
    }

    [Theory]
    [InlineData("Postbox:Endpoint")]
    [InlineData("Postbox:AccessKey")]
    [InlineData("Postbox:SecretKey")]
    public void Enabled_WithoutRequiredSetting_FailsOnStart(string missingKey)
    {
        using var provider = BuildProvider(new(FullSettings) { [missingKey] = "" });

        var exception = Should.Throw<OptionsValidationException>(
            () => provider.GetRequiredService<IStartupValidator>().Validate());

        exception.Message.ShouldContain(missingKey);
        exception.Message.ShouldNotContain("test-");
    }

    [Fact]
    public void Disabled_WithoutKeys_StartsNormally()
    {
        using var provider = BuildProvider(new() { ["Postbox:Enabled"] = "false" });

        Should.NotThrow(() => provider.GetRequiredService<IStartupValidator>().Validate());
    }

    private static ServiceProvider BuildProvider(Dictionary<string, string?> settings)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(settings).Build();
        return new ServiceCollection()
            .AddLogging()
            .AddJoinRpgPostbox(configuration)
            .BuildServiceProvider();
    }
}
