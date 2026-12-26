namespace JoinRpg.IdPortal.Components.Account;

internal sealed class IdentityUserAccessor(JoinUserManager userManager, IdentityRedirectManager redirectManager)
{
    public async Task<JoinIdentityUser> GetRequiredUserAsync(HttpContext context)
    {
        var user = await userManager.GetUserAsync(context.User);

        if (user is null)
        {
            redirectManager.RedirectToWithStatus("Account/InvalidUser", $"Ошибка: не удалось загрузить пользователя с ID «{userManager.GetUserId(context.User)}».", context);
        }

        return user;
    }
}
