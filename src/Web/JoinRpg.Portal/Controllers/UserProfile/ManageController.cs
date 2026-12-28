using JoinRpg.Data.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.DomainTypes.Notifications;
using JoinRpg.DomainTypes.Users;
using JoinRpg.Interfaces;
using JoinRpg.Interfaces.Notifications;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Helpers;
using JoinRpg.Web.Identity;
using JoinRpg.Web.Identity.Telegram;
using JoinRpg.Web.Models;
using JoinRpg.Web.Models.UserProfile;
using JoinRpg.Web.UserProfile;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace JoinRpg.Portal.Controllers;

[Authorize]
public class ManageController(
    JoinUserManager userManager,
    JoinSignInManager signInManager,
    IUserRepository userRepository,
    IUserService userService,
    ICurrentUserAccessor currentUserAccessor,
    ExternalLoginProfileExtractor externalLoginProfileExtractor,
    ILogger<ManageController> logger,
    IAvatarUriResolver avatarUriResolver
        ) : Common.JoinMvcControllerBase
{
    public IUserRepository UserRepository { get; } = userRepository;

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> RemoveLogin(string loginProvider)
    {
        var user = await userManager.FindRequiredByIdAsync(currentUserAccessor.UserIdentification);
        ManageMessageId? message;
        var result = await externalLoginProfileExtractor.RemoveLogin(user, loginProvider);
        if (result.Succeeded)
        {
            await signInManager.SignInAsync(user, isPersistent: true);
            message = ManageMessageId.RemoveLoginSuccess;
        }
        else
        {
            message = ManageMessageId.Error;
        }
        return RedirectToAction("SetupProfile", new { Message = message });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> RemoveVerification()
    {
        await userService.RemoveOwnVerification();
        return RedirectToAction("SetupProfile", new { Message = ManageMessageId.RemoveVerificationSuccess });
    }

    //
    // GET: /Manage/ChangePassword
    public ActionResult ChangePassword() => View();

    [HttpGet("/.well-known/change-password")]
    public ActionResult ChangePasswordWellKnown() => RedirectToAction("ChangePassword");

    //
    // POST: /Manage/ChangePassword
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> ChangePassword(ChangePasswordViewModel model)
    {
        // Пустые пароли уже отклонены [Required], проверка на null — для компилятора.
        if (!ModelState.IsValid || model.OldPassword is null || model.NewPassword is null)
        {
            return View(model);
        }
        var user = await userManager.FindRequiredByIdAsync(currentUserAccessor.UserIdentification);
        var result = await userManager.ChangePasswordAsync(user, model.OldPassword, model.NewPassword);
        if (result.Succeeded)
        {
            await signInManager.SignInAsync(user, isPersistent: false);
            return RedirectToAction("SetupProfile", new { Message = ManageMessageId.ChangePasswordSuccess });
        }
        ModelState.AddErrors(result);
        return View(model);
    }

    //
    // GET: /Manage/SetPassword
    public ActionResult SetPassword() => View();

    //
    // POST: /Manage/SetPassword
    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> SetPassword(SetPasswordViewModel model)
    {
        if (ModelState.IsValid && model.NewPassword is not null)
        {
            var user = await userManager.FindRequiredByIdAsync(currentUserAccessor.UserIdentification);
            var result = await userManager.AddPasswordAsync(user, model.NewPassword);
            if (result.Succeeded)
            {
                await signInManager.SignInAsync(user, isPersistent: false);
                return RedirectToAction("SetupProfile", new { Message = ManageMessageId.SetPasswordSuccess });
            }
            ModelState.AddErrors(result);
        }

        // If we got this far, something failed, redisplay form
        return View(model);
    }

    //
    // POST: /Manage/LinkLogin
    [HttpPost]
    [ValidateAntiForgeryToken]
    public ActionResult LinkLogin(string provider)
    {
        var redirectUrl = Url.Action("LinkLoginCallback", "Manage");

        var authenticationProperties =
            signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl, currentUserAccessor.UserId.ToString());
        return Challenge(authenticationProperties, provider);
    }

    //
    // GET: /Manage/LinkLoginCallback
    public async Task<ActionResult> LinkLoginCallback()
    {
        var loginInfo = await signInManager.GetExternalLoginInfoAsync();
        if (loginInfo == null)
        {
            return RedirectToAction("SetupProfile", new { Message = ManageMessageId.Error });
        }

        var userId = currentUserAccessor.UserIdentification;
        var user = await userManager.FindRequiredByIdAsync(userId);

        var result = await userManager.AddLoginAsync(user, loginInfo);
        if (!result.Succeeded)
        {
            if (result.Errors.Any(i => i.Code == "LoginAlreadyAssociated"))
            {
                var existingOwner = await userManager.FindByLoginAsync(loginInfo.LoginProvider, loginInfo.ProviderKey);

                // ASP.NET Core Identity считает LoginAlreadyAssociated ошибкой даже когда
                // привязка уже принадлежит этому же пользователю (не проверяет existingOwner
                // на совпадение с user). Для нас это не ошибка, а способ добить профиль данными
                // из соцсети — например, дозаполнить Extra.Vk/VkVerified для привязок, сделанных
                // до перехода на текущий стек авторизации.
                if (existingOwner?.Id == user.Id)
                {
                    logger.LogInformation("Пользователь {userId} повторно привязал уже свой {loginProvider} / {loginProviderKey} — дозаполняем профиль",
                        userId, loginInfo.LoginProvider, loginInfo.ProviderKey);
                    await externalLoginProfileExtractor.TryExtractProfile(user, loginInfo, HttpContext.RequestAborted);
                    return RedirectToAction("SetupProfile");
                }

                logger.LogInformation("Пользователь {userId} пытался привязать {loginProvider} / {loginProviderKey}, но этот внешний логин уже привязан к аккаунту {existingOwnerId}",
                    userId, loginInfo.LoginProvider, loginInfo.ProviderKey, existingOwner?.Id);
                return RedirectToAction("SetupProfile", new { Message = ManageMessageId.SocialLoginAlreadyLinked, ConflictUserId = existingOwner?.Id });
            }
            logger.LogError("Unexpected error during linking user to another account: {loginError}", result.Errors.First().Code);
            return RedirectToAction("SetupProfile", new { Message = ManageMessageId.Error });
        }

        await externalLoginProfileExtractor.TryExtractProfile(user, loginInfo, HttpContext.RequestAborted);
        return RedirectToAction("SetupProfile");
    }

    public async Task<ActionResult> LinkTelegramLoginCallback([FromServices] ICustomLoginStore loginStore, [FromServices] TelegramLoginValidator loginValidator, [FromServices] INotificationService notificationService, [FromServices] IVirtualUsersService virtualUsersService)
    {

        var dictionary = Request.Query.Select(x => x).ToDictionary(x => x.Key, x => x.Value.First() ?? "");
        var value = loginValidator.CheckAuthorization(dictionary);

        if (value != TelegramAuthorizationResult.Valid)
        {
            logger.LogWarning("Ошибка при проверке логина через телеграмм {telegramValidateResult}", value);
            return RedirectToAction("SetupProfile", new { Message = ManageMessageId.Error });
        }
        var user = await userManager.FindRequiredByIdAsync(currentUserAccessor.UserIdentification);


        var telegramUserId = dictionary["id"];

        var u = await loginStore.FindByLoginAsync("telegram", telegramUserId, CancellationToken.None);

        if (u is not null)
        {
            logger.LogWarning("Телеграмм аккаунт {telegramUserId} уже был привязан к пользователю {userName}", telegramUserId, u.UserName);
            return RedirectToAction("SetupProfile", new { Message = ManageMessageId.SocialLoginAlreadyLinked, ConflictUserId = u.Id });
        }


        await loginStore.AddCustomLoginAsync(user, telegramUserId, "telegram", CancellationToken.None);
        logger.LogInformation("Привязали телеграмм аккаунт {telegramUserId}", telegramUserId);

        await externalLoginProfileExtractor.TryExtractTelegramProfile(user, dictionary, HttpContext.RequestAborted);

        // Ставим сообщение в общую очередь уведомлений (ADR003): отправка Telegram пройдёт
        // асинхронно, с ретраями, а неудача доставки не сломает привязку. Адрес Telegram
        // берётся из профиля, который только что записал TryExtractTelegramProfile.
        // Привязка уже состоялась, поэтому неудачу постановки в очередь только логируем.
        try
        {
            var userInfo = await UserRepository.GetUserInfoExtended(currentUserAccessor.UserIdentification)
                ?? throw new InvalidOperationException();
            await notificationService.QueueDirectNotification(
                new NotificationEvent(
                    NotificationClass.UserAccount,
                    EntityReference: null,
                    "Telegram привязан к аккаунту",
                    new NotificationEventTemplate("Привет! Твой аккаунт привязан успешно. Теперь я буду присылать тебе сообщения, если на сайте JoinRpg что-то произойдет"),
                    [NotificationRecepient.Direct(userInfo.UserId, userInfo.DisplayName.DisplayName)],
                    virtualUsersService.RobotUserId),
                NotificationChannel.Telegram);
        }
        catch (Exception exception)
        {
            logger.LogWarning(exception, "Не удалось поставить в очередь приветственное сообщение о привязке телеграма {telegramUserId}", telegramUserId);
        }
        return RedirectToAction("SetupProfile");
    }

    [HttpGet]
    public async Task<ActionResult> SetupProfile([FromServices] IOptions<TelegramLoginWidgetOptions> options, bool checkContactsMessage = false, ManageMessageId? message = null, int? conflictUserId = null)
    {
        var user = await UserRepository.WithProfile(currentUserAccessor.UserId);
        var userInfo = await UserRepository.GetUserInfoExtended(currentUserAccessor.UserIdentification) ?? throw new InvalidOperationException();
        var lastClaim = checkContactsMessage ? user.Claims.OrderByDescending(c => c.CreateDate).FirstOrDefault() : null;
        var claimBeforeThat = checkContactsMessage ? user.Claims.OrderByDescending(c => c.CreateDate).Skip(1).FirstOrDefault() : null;
        if (claimBeforeThat != null && claimBeforeThat.CreateDate.AddMonths(3) > DateTime.Now && lastClaim != null)
        {
            return RedirectToAction("Edit", "Claim",
                new { lastClaim.ClaimId, lastClaim.ProjectId });
        }

        var model = BuildProfileViewModel(user, userInfo, options.Value);
        model.LastClaimId = lastClaim?.ClaimId;
        model.LastClaimProjectId = lastClaim?.ProjectId;
        model.Message = message;
        model.ConflictingAccountUrl = conflictUserId is null ? null : Url.Action("Details", "User", new { userId = conflictUserId });

        return base.View(model);
    }

    private EditUserProfileViewModel BuildProfileViewModel(User user, UserInfoExtended userInfo, TelegramLoginWidgetOptions telegramOptions)
        => new()
        {
            SurName = user.SurName ?? "",
            UserId = user.UserId,
            FatherName = user.FatherName ?? "",
            BornName = user.BornName ?? "",
            PrefferedName = user.PrefferedName,
            //Gender = user.Extra.Gender,
            // Из userInfo, а не из user: после неудачного сохранения сущность в контексте уже изменена,
            // а здесь нужно то, что действительно лежит в базе.
            BirthDate = userInfo.BirthDate,
            IsBirthDateSet = userInfo.BirthDate is not null,
            AgeMarker = UserProfileDetailsViewModel.FormatAgeMarker(userInfo, DateOnly.FromDateTime(DateTime.UtcNow)),
            PhoneNumber = user.Extra?.PhoneNumber ?? "",
            Nicknames = user.Extra?.Nicknames ?? "",
            GroupNames = user.Extra?.GroupNames ?? "",
            Livejournal = user.Extra?.Livejournal ?? "",
            IsVerifiedFlag = user.VerifiedProfileFlag,
            SocialNetworkAccess = (ContactsAccessTypeView)(user.Extra?.SocialNetworksAccess ?? ContactsAccessType.Public),
            SocialLoginStatus = userInfo.GetSocialLogins().ToList(),
            Email = user.Email,
            HasPassword = user.PasswordHash != null,
            Avatars = new UserAvatarListViewModel(user.Avatars, AvatarIdentification.FromOptional(user.SelectedAvatarId), user.Email, avatarUriResolver),
            TelegramBotName = telegramOptions.BotName,
            PassportData = user.Extra?.PassportData ?? "",
            RegistrationAddress = user.Extra?.RegistrationAddress ?? "",
        };

    /// <summary>
    /// Показывает форму снова после ошибки: всё, чего нет в POST, — как в GET, введённое пользователем — сохраняется.
    /// </summary>
    private async Task<ActionResult> RedisplayProfileForm(EditUserProfileViewModel posted, TelegramLoginWidgetOptions telegramOptions)
    {
        var user = await UserRepository.WithProfile(currentUserAccessor.UserId);
        var userInfo = await UserRepository.GetRequiredUserInfoExtended(currentUserAccessor.UserIdentification);
        var model = BuildProfileViewModel(user, userInfo, telegramOptions);

        // Присланный UserId намеренно остаётся в ModelState (и в скрытом поле): если форму открыли под другим
        // пользователем, повторная отправка не должна записать его данные в профиль текущего.

        model.LastClaimId = posted.LastClaimId;
        model.LastClaimProjectId = posted.LastClaimProjectId;
        model.PrefferedName = posted.PrefferedName;
        model.SocialNetworkAccess = posted.SocialNetworkAccess;
        model.Nicknames = posted.Nicknames;
        model.GroupNames = posted.GroupNames;
        model.Livejournal = posted.Livejournal;

        // У подтверждённого профиля эти поля отключены и в POST не приходят.
        if (!model.IsVerifiedFlag)
        {
            model.BornName = posted.BornName;
            model.FatherName = posted.FatherName;
            model.SurName = posted.SurName;
            model.PhoneNumber = posted.PhoneNumber;
            model.PassportData = posted.PassportData;
            model.RegistrationAddress = posted.RegistrationAddress;
        }

        if (!model.IsBirthDateSet)
        {
            model.BirthDate = posted.BirthDate;
        }

        return View(model);
    }

    [HttpPost]
    public async Task<ActionResult> SetupProfile(EditUserProfileViewModel viewModel, [FromServices] IOptions<TelegramLoginWidgetOptions> options)
    {
        if (!ModelState.IsValid)
        {
            return await RedisplayProfileForm(viewModel, options.Value);
        }

        try
        {
            await
              userService.UpdateProfile(viewModel.UserId,
                new UserFullName(
                    PrefferedName.FromOptional(viewModel.PrefferedName),
                    BornName.FromOptional(viewModel.BornName),
                    SurName.FromOptional(viewModel.SurName),
                    FatherName.FromOptional(viewModel.FatherName)),
                viewModel.Gender, viewModel.PhoneNumber, viewModel.Nicknames,
                viewModel.GroupNames, viewModel.Livejournal, (ContactsAccessType)viewModel.SocialNetworkAccess,
                viewModel.PassportData, viewModel.RegistrationAddress, viewModel.BirthDate);
            var user = await userManager.FindRequiredByIdAsync(currentUserAccessor.UserIdentification);
            await signInManager.RefreshSignInAsync(user);
            if (viewModel.LastClaimId == null || viewModel.LastClaimProjectId == null)
            {
                return RedirectToAction("SetupProfile");
            }
            else
            {
                return RedirectToAction("Edit", "Claim",
                  new { ClaimId = viewModel.LastClaimId, ProjectId = viewModel.LastClaimProjectId });
            }
        }
        catch (Exception exception)
        {
            AddModelException(exception);
            return await RedisplayProfileForm(viewModel, options.Value);
        }
    }
}

