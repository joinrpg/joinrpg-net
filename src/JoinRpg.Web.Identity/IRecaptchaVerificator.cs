using System.Net;

namespace JoinRpg.Web.Identity;

public interface IRecaptchaVerificator
{
    Task<bool> ValidateToken(string recaptchaToken, IPAddress? clientIp);
    bool IsRecaptchaConfigured();
}
