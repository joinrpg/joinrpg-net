using System.Security.Claims;
using JoinRpg.Common.PrimitiveTypes;

namespace JoinRpg.Common.WebInfrastructure.Auth;

/// <summary>
/// Получение Id пользователя JoinRpg из claims.
/// </summary>
public static class ClaimsPrincipalExtensions
{
    /// <summary>
    /// Id пользователя из claim <c>NameIdentifier</c>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Claim отсутствует или не разбирается как Id.</exception>
    public static UserIdentification GetJoinrpgUserId(this ClaimsPrincipal user)
    {
        return user.TryGetJoinrpgUserId() ?? throw new InvalidOperationException("User has no valid JoinrpgUserId claim");
    }

    /// <summary>
    /// Id пользователя из claim <c>NameIdentifier</c> или <see langword="null"/>, если claim отсутствует или не разбирается.
    /// </summary>
    public static UserIdentification? TryGetJoinrpgUserId(this ClaimsPrincipal user)
    {
        var value = user.FindFirstValue(ClaimTypes.NameIdentifier);
        return UserIdentification.TryParse(value, provider: null, out var userId) ? userId : null;
    }
}
