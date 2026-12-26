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
    public async Task Enabled_WithoutRequiredSetting_FailsOnStart(string missingKey)
    {
        using var provider = BuildProvider(new(FullSettings) { [missingKey] = "" });

        var exception = await Should.ThrowAsync<OptionsValidationException>(
            () => provider.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(CancellationToken.None));

        exception.Message.ShouldContain(missingKey);
        exception.Message.ShouldNotContain("test-");
    }

    [Fact]
    public async Task Disabled_WithoutKeys_StartsNormally()
    {
        using var provider = BuildProvider(new() { ["Postbox:Enabled"] = "false" });

        await Should.NotThrowAsync(
            () => provider.GetRequiredService<IAsyncStartupValidator>().ValidateAsync(CancellationToken.None));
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
