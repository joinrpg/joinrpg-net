using Amazon.Runtime;

namespace JoinRpg.Common.Postbox.Test;

public class PostboxClientFactoryTest
{
    /// <summary>
    /// С настройками AWS SDK по умолчанию Postbox запросы не принимает: контрольные суммы он не поддерживает
    /// (https://github.com/aws/aws-sdk-net/issues/3610).
    /// </summary>
    [Fact]
    public void Client_IsConfiguredForPostbox()
    {
        using var client = PostboxClientFactory.CreateClient(new PostboxOptions
        {
            Endpoint = "https://postbox.invalid",
            AccessKey = "test-access",
            SecretKey = "test-secret",
        });

        client.Config.ServiceURL.ShouldStartWith("https://postbox.invalid");
        client.Config.AuthenticationRegion.ShouldBe("ru-central1");
        client.Config.RequestChecksumCalculation.ShouldBe(RequestChecksumCalculation.WHEN_REQUIRED);
        client.Config.ResponseChecksumValidation.ShouldBe(ResponseChecksumValidation.WHEN_REQUIRED);
    }
}
