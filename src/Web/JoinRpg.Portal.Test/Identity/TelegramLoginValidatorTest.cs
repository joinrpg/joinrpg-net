using System.Security.Cryptography;
using System.Text;
using Joinrpg.Web.Identity.Telegram;
using Microsoft.Extensions.Options;

namespace JoinRpg.Portal.Test.Identity;

public class TelegramLoginValidatorTest
{
    [Fact]
    public void CheckAuthorization_ValidFields_ReturnsValid()
    {
        var timestamp = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var fields = new Dictionary<string, string>
        {
            ["id"] = "42",
            ["auth_date"] = timestamp.ToString(),
        };
        fields["hash"] = ComputeHash(fields, "123:secret");
        var validator = CreateValidator();

        var result = validator.CheckAuthorization(fields);

        result.ShouldBe(TelegramAuthorizationResult.Valid);
    }

    [Fact]
    public void CheckAuthorization_MissingFields_ReturnsMissingFields()
    {
        var validator = CreateValidator();

        var result = validator.CheckAuthorization(new Dictionary<string, string>());

        result.ShouldBe(TelegramAuthorizationResult.MissingFields);
    }

    [Fact]
    public void CheckAuthorization_TooOld_ReturnsTooOld()
    {
        var validator = CreateValidator();
        var fields = new Dictionary<string, string>
        {
            ["id"] = "42",
            ["auth_date"] = "0",
            ["hash"] = new string('0', 64),
        };

        var result = validator.CheckAuthorization(fields);

        result.ShouldBe(TelegramAuthorizationResult.TooOld);
    }

    private static TelegramLoginValidator CreateValidator()
        => new(Options.Create(new TelegramLoginWidgetOptions
        {
            BotName = "testbot",
            BotId = 123,
            BotSecret = "secret",
            AllowedTimeOffset = TimeSpan.FromMinutes(1),
        }));

    private static string ComputeHash(Dictionary<string, string> fields, string token)
    {
        var data = string.Join('\n', fields
            .OrderBy(field => field.Key, StringComparer.Ordinal)
            .Select(field => $"{field.Key}={field.Value}"));
        using var hmac = new HMACSHA256(SHA256.HashData(Encoding.ASCII.GetBytes(token)));
        return Convert.ToHexString(hmac.ComputeHash(Encoding.UTF8.GetBytes(data))).ToLowerInvariant();
    }
}
