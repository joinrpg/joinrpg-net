namespace Joinrpg.Web.Identity;

public class RecaptchaOptions
{
    public required string PublicKey { get; set; }
    public required string PrivateKey { get; set; }
}
