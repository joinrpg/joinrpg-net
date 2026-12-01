namespace Joinrpg.Web.Identity;

/// <summary>
/// Внешняя схема логина (социальная сеть), доступная для входа/регистрации.
/// </summary>
public sealed record ExternalLoginScheme(string Name, string? DisplayName);
