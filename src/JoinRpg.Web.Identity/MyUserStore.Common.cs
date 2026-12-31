using System.Data.Entity;
using System.Linq.Expressions;
using JoinRpg.Dal.Impl;
using JoinRpg.DataModel;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.Users;
using Microsoft.Extensions.Logging;
using DbUser = JoinRpg.DataModel.User;

namespace JoinRpg.Web.Identity;

internal partial class MyUserStore(MyDbContext ctx, ILogger<MyUserStore> logger)
{
    /// <inheritedoc />
    void IDisposable.Dispose() => ctx?.Dispose();

    private async Task CreateImpl(JoinIdentityUser user, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(user);

        var hasAnyUser = await ctx.Set<DbUser>().AnyAsync(ct);

        var dbUser = new DbUser()
        {
            UserName = user.UserName,
            Email = user.UserName,
            Auth = new UserAuthDetails()
            {
                RegisterDate = DateTime.UtcNow,
                AspNetSecurityStamp = "",
            },
            PasswordHash = user.PasswordHash,
            Extra = new UserExtra
            {
                SocialNetworksAccess = ContactsAccessType.Public,
            },
        };

        dbUser.SetPrefferedName(user.DisplayName?.DisplayName);

        if (!hasAnyUser)
        {
            dbUser.Auth.EmailConfirmed = true;
            dbUser.Auth.IsAdmin = true;
        }

        _ = ctx.UserSet.Add(dbUser);
        _ = await ctx.SaveChangesAsync(ct);
        user.Id = dbUser.UserId;

        // Аватарка по умолчанию есть у каждого пользователя с момента создания, так что на чтении её заводить
        // не нужно. Аватарка из соцсети, если она будет, сменит эту (см. UserAvatarExtensions.AddSocialAvatar).
        // Пользователь уже записан: если аватарка не сохранится, регистрация всё равно должна дойти до конца
        // (письмо, привязка соцсети, вход). Аватарку такому пользователю заведёт DefaultAvatarsBackfillJob.
        var avatar = dbUser.AddGravatar();
        try
        {
            _ = await ctx.SaveChangesAsync(CancellationToken.None);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Не удалось завести аватарку по умолчанию новому пользователю {userId}", dbUser.UserId);
            dbUser.SelectedAvatar = null;
            _ = dbUser.Avatars.Remove(avatar);
            ctx.Entry(avatar).State = EntityState.Detached;
        }
    }

    private async Task UpdateImpl(JoinIdentityUser user, CancellationToken ct = default)
    {
        var dbUser = await LoadUser(user, ct);
        dbUser.UserName = user.UserName;
        dbUser.Email = user.UserName;
        dbUser.Auth.EmailConfirmed = user.EmaiLConfirmed;
        dbUser.PasswordHash = user.PasswordHash;
        _ = await ctx.SaveChangesAsync(ct);
    }

    private async Task SetUserNameImpl(JoinIdentityUser user, string email, CancellationToken ct = default)
    {
        var dbUser = await LoadUser(user, ct);
        dbUser.Email = email;
        dbUser.UserName = email;
        _ = await ctx.SaveChangesAsync(ct);
    }

    private async Task<DbUser?> TryLoadUser(string userName, CancellationToken ct = default)
    {
        logger.LogDebug("LoadUser = {username}", userName);
        return await LoadUserImpl(user => user.Email == userName, ct);
    }

    private async Task<DbUser?> TryLoadUser(int userId, CancellationToken ct = default)
    {
        logger.LogDebug("LoadUser = {userId}", userId);
        return await LoadUserImpl(user => user.UserId == userId, ct);
    }

    private Task<DbUser> LoadUser(JoinIdentityUser joinIdentityUser, CancellationToken ct = default) => LoadUser(joinIdentityUser.Id, ct);

    private async Task<DbUser> LoadUser(int userId, CancellationToken ct = default)
    {
        logger.LogDebug("LoadUser = {userId}", userId);
        return (await LoadUserImpl(user => user.UserId == userId, ct)) ?? throw new InvalidOperationException("Пользователь не найден");
    }

    private async Task<DbUser?> TryLoadUser(JoinIdentityUser joinIdentityUser, CancellationToken ct = default)
    {
        logger.LogDebug("LoadUser = {userId}", joinIdentityUser.Id);
        return await LoadUserImpl(user => user.UserId == joinIdentityUser.Id, ct);
    }

    private async Task<DbUser?> LoadUserImpl(Expression<Func<DbUser, bool>> predicate, CancellationToken ct) =>
       await ctx
        .Set<DbUser>()
        .Include(u => u.Auth)
        .Include(u => u.ExternalLogins)
        .Include(u => u.ProjectAcls)
        .SingleOrDefaultAsync(predicate, ct);

    internal async Task UpdateLastLoginDateAsync(int userId, CancellationToken ct = default)
    {
        var dbUser = await LoadUser(userId, ct);
        dbUser.Auth.LastLoginDate = DateTimeOffset.UtcNow;
        _ = await ctx.SaveChangesAsync(ct);
    }
}
