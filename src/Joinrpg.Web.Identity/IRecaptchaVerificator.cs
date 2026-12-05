using System.Net;

namespace Joinrpg.Web.Identity;

public interface IRecaptchaVerificator
{
    Task<bool> ValidateToken(string recaptchaToken, IPAddress? clientIp);
    bool IsRecaptchaConfigured();
}
