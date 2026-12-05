using Joinrpg.Web.Identity;
using JoinRpg.Services.Interfaces.Notification;

namespace JoinRpg.IdPortal.Test.Infrastructure;

public class CaptureEmailService : IAccountEmailService<JoinIdentityUser>
{
    public string? LastResetPasswordUrl { get; private set; }
    public string? LastConfirmEmailUrl { get; private set; }
    public List<string> PasswordChangedEmails { get; } = [];

    public Task ResetPasswordEmail(JoinIdentityUser user, string callbackUrl)
    {
        LastResetPasswordUrl = callbackUrl;
        return Task.CompletedTask;
    }

    /// <summary>Ссылки подтверждения email по адресатам — последняя на каждого.</summary>
    private readonly Dictionary<string, string> confirmEmailUrls = new(StringComparer.OrdinalIgnoreCase);

    public Task ConfirmEmail(JoinIdentityUser user, string callbackUrl)
    {
        LastConfirmEmailUrl = callbackUrl;
        lock (confirmEmailUrls)
        {
            confirmEmailUrls[user.UserName] = callbackUrl;
        }
        return Task.CompletedTask;
    }

    public string? GetConfirmEmailUrl(string email)
    {
        lock (confirmEmailUrls)
        {
            return confirmEmailUrls.GetValueOrDefault(email);
        }
    }

    public Task PasswordChangedEmail(JoinIdentityUser user)
    {
        lock (PasswordChangedEmails)
        {
            PasswordChangedEmails.Add(user.UserName);
        }
        return Task.CompletedTask;
    }
}
