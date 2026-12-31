using JoinRpg.Common.WebInfrastructure;
using JoinRpg.Data.Interfaces;
using JoinRpg.Interfaces;
using JoinRpg.Portal.Infrastructure.Authentication;
using JoinRpg.Services.Interfaces.Notification;
using JoinRpg.Web.Helpers;
using JoinRpg.Web.Identity;
using JoinRpg.Web.Models;
using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace JoinRpg.Portal.Controllers;

[Authorize]
public class AccountController(
    JoinUserManager userManager,
    JoinSignInManager signInManager,
    IAccountEmailService<JoinIdentityUser> emailService,
    ExternalLoginFlowService externalLoginFlowService,
    AccountRegistrationService registrationService,
    IOptions<JoinRpgHostNamesOptions> hostNames,
    IOptions<IdPortalLoginOptions> idPortalLogin,
    ILogger<AccountController> logger
    ) : Common.JoinMvcControllerBase
{
    /// <summary>Вход через IdPortal (#6380). Тогда старая форма и вход через соцсеть в Portal закрыты.</summary>
    private bool IsIdPortalLoginEnabled => idPortalLogin.Value.IsEnabled;

    [AllowAnonymous]
    public async Task<ActionResult> Login(
        string returnUrl,
        [FromQuery(Name = ExternalLoginRemoteFailure.FailedParameter)] string? externalLoginFailed)
    {
        if (IsIdPortalLoginEnabled)
        {
            // С признаком сбоя сюда попадает только привязка соцсети в профиле, если её state не прочитался
            return externalLoginFailed is null
                ? await LoginThroughIdPortalAsync(returnUrl)
                : View("LoginFailed", new LoginFailedViewModel(LoginFailureReason.ExternalLoginFailed, returnUrl));
        }

        var viewModel = await CreateLoginPageViewModelAsync(returnUrl);
        viewModel.ExternalLoginFailed = externalLoginFailed is not null;
        return View(viewModel);
    }

    private async Task<ActionResult> LoginThroughIdPortalAsync(string? returnUrl)
    {
        await HttpContext.ChallengeIdPortalAsync(returnUrl);
        return new EmptyResult();
    }

    //
    // GET: /Account/LoginFailed — сюда приводит неудачный вход через IdPortal
    [AllowAnonymous]
    public ActionResult LoginFailed(LoginFailureReason reason, string? returnUrl) => View(new LoginFailedViewModel(reason, returnUrl));

    private async Task<LoginPageViewModel> CreateLoginPageViewModelAsync(string returnUrl)
    {
        return new LoginPageViewModel()
        {
            External = new ExternalLoginListViewModel
            {
                ReturnUrl = returnUrl,
                ExternalLogins = (await signInManager.GetExternalAuthenticationSchemesAsync())
                    .Select(exLogin => new AuthenticationDescriptionViewModel
                    {
                        AuthenticationType = exLogin.Name,
                        Caption = exLogin.DisplayName,
                    }).ToList(),
            },
            Login = new LoginViewModel
            {
                ReturnUrl = returnUrl,
            }
        };
    }

    //
    // POST: /Account/Login
    // Antiforgery-токен проверяем сами: при входе через IdPortal форма из старой вкладки только начинает вход
    [HttpPost]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<ActionResult> Login(LoginViewModel model, string returnUrl, [FromServices] IAntiforgery antiforgery)
    {
        if (IsIdPortalLoginEnabled)
        {
            // Форму отправили из давно открытой вкладки
            return await LoginThroughIdPortalAsync(returnUrl);
        }

        if (!await antiforgery.IsRequestValidAsync(HttpContext))
        {
            return new AntiforgeryValidationFailedResult();
        }

        if (!ModelState.IsValid)
        {
            var vm1 = await CreateLoginPageViewModelAsync(returnUrl);
            vm1.Login.Email = model.Email;
            vm1.Login.ReturnUrl = returnUrl;
            return View(vm1);
        }

        model.Email = model.Email.Trim();

        // Require the user to have a confirmed email before they can log on.
        var user = await userManager.FindByNameAsync(model.Email);

        if (user != null)
        {
            if (!await userManager.IsEmailConfirmedAsync(user))
            {
                // Письмо отсюда не шлём: код проверяет только то приложение, которое его выпустило,
                // а подтверждение email живёт в IdPortal
                logger.LogInformation("Пользователь {user} все еще не подтвердил почту, отправляем его в IdPortal за новым письмом", user.UserName);
                return View("EmailUnconfirmed", model: returnUrl);
            }
        }

        // This doesn't count login failures towards account lockout
        // To enable password failures to trigger account lockout, change to shouldLockout: true
        var result =
            await signInManager.PasswordSignInAsync(model.Email,
                model.Password,
                isPersistent: true,
                lockoutOnFailure: false);

        if (result.Succeeded)
        {
            return RedirectToLocal(returnUrl);
        }

        if (result.IsLockedOut)
        {
            return View("Lockout");
        }

        ModelState.AddModelError("", "Не найден логин или пароль");
        var vm = await CreateLoginPageViewModelAsync(returnUrl);
        vm.Login.Email = model.Email;
        return View(vm);
    }

    //
    // GET/POST: /Account/Register — регистрация живёт в IdPortal; старые ссылки и закладки ведут туда
    [AllowAnonymous]
    [AcceptVerbs("GET", "POST")]
    // Только редирект, состояние не меняется; старая форма из давно открытой вкладки иначе получила бы 400
    [IgnoreAntiforgeryToken]
    public ActionResult Register(string? returnUrl)
        => Redirect(IdPortalLinks.BuildRegisterLinkFromMainHost(returnUrl, hostNames.Value));

    //
    // GET: /Account/ConfirmEmail — ссылки из писем, отправленных до переезда регистрации в IdPortal.
    // Редиректить в IdPortal нельзя: имена приложений Data Protection разные, код из Portal он не расшифрует.
    // Временно: удалить не раньше чем через сутки после выкатки (срок жизни кода) вместе с вью
    // и AddJoinAccountRegistration в Portal (#6378).
    [AllowAnonymous]
    public async Task<ActionResult> ConfirmEmail(int? userId, string? code)
    {
        if (userId == null || code == null)
        {
            return NotFound();
        }

        return await registrationService.ConfirmEmailAsync(new UserIdentification(userId.Value), code)
            ? View("ConfirmEmail")
            : View("ConfirmEmailFailed");
    }

    //
    // GET: /Account/ForgotPassword
    [AllowAnonymous]
    public ActionResult ForgotPassword() => View(new ForgotPasswordViewModel());

    //
    // POST: /Account/ForgotPassword
    [HttpPost]
    [AllowAnonymous]

    public async Task<ActionResult> ForgotPassword(ForgotPasswordViewModel model)
    {
        if (ModelState.IsValid)
        {
            model.Email = model.Email.Trim();
            var user = await userManager.FindByNameAsync(model.Email);
            if (user == null /*|| !(await UserManager.IsEmailConfirmedAsync(user.Id))*/)
            {
                // Don't reveal that the user does not exist or is not confirmed
                return View("ForgotPasswordConfirmation");
            }

            // Send an email with this link
            var code = await userManager.GeneratePasswordResetTokenAsync(user);
            var callbackUrl = Url.Action("ResetPassword",
                "Account",
                new { userId = user.Id, code },
                protocol: Request.Scheme) ?? throw new InvalidOperationException();


            await emailService.ResetPasswordEmail(user, callbackUrl);

            return RedirectToAction("ForgotPasswordConfirmation", "Account");
        }

        // If we got this far, something failed, redisplay form
        return View(model);
    }

    //
    // GET: /Account/ForgotPasswordConfirmation
    [AllowAnonymous]
    public ActionResult ForgotPasswordConfirmation() => View();

    //
    // GET: /Account/ResetPassword
    [AllowAnonymous]
    public ActionResult ResetPassword(int userId, string code)
    {
        if (userId == 0 || code is null)
        {
            return NotFound();
        }

        return View(new ResetPasswordViewModel() { Code = code, Email = "" });
    }

    //
    // POST: /Account/ResetPassword
    [HttpPost]
    [AllowAnonymous]

    public async Task<ActionResult> ResetPassword(ResetPasswordViewModel model)
    {
        if (!ModelState.IsValid)
        {
            return View(model);
        }

        model.Email = model.Email.Trim();
        var user = await userManager.FindByNameAsync(model.Email);
        if (user == null)
        {
            ModelState.AddModelError("", "Email не найден");
            return View(model);
        }

        var result =
            await userManager.ResetPasswordAsync(user, model.Code, model.Password);
        if (result.Succeeded)
        {
            return RedirectToAction("ResetPasswordConfirmation", "Account");
        }

        ModelState.AddModelError("",
            "Что-то пошло не так, скорее всего ссылка истекла. Попробуйте запросить ее снова, если не удастся — напишите в техподдержку");
        ModelState.AddErrors(result);
        return View(model);
    }

    //
    // GET: /Account/ResetPasswordConfirmation
    [AllowAnonymous]
    public ActionResult ResetPasswordConfirmation() => View();

    [AllowAnonymous]
    public async Task<ActionResult> ExternalLoginCallback(
        string returnUrl,
        [FromQuery(Name = ExternalLoginRemoteFailure.FailedParameter)] string? externalLoginFailed)
    {
        if (IsIdPortalLoginEnabled)
        {
            // Иначе сюда можно было бы прийти с cookie, которую оставила привязка ВК в профиле, и войти мимо IdPortal
            return await LoginThroughIdPortalAsync(returnUrl);
        }

        var auth = await HttpContext.AuthenticateAsync(IdentityConstants.ExternalScheme);

        if (auth.None)
        {
            logger.LogInformation("Неудачная попытка войти через ВК, дополнительная информация {authFailure}", auth.Failure);
            return RedirectToAction("Login", new { returnUrl, externalLoginFailed });
        }

        var result = await externalLoginFlowService.HandleExternalLoginCallbackAsync(returnUrl, HttpContext.RequestAborted);
        return result switch
        {
            ExternalLoginFlowResult.Failed => RedirectToAction("Login", new { returnUrl, externalLoginFailed = true }),
            ExternalLoginFlowResult.UnexpectedError or ExternalLoginFlowResult.LockedOut => View("Lockout"),
            ExternalLoginFlowResult.AccountConflict conflict => View("AccountConflict", new AccountConflictViewModel
            {
                LoginProviderDisplayName = conflict.LoginProviderDisplayName,
                Email = conflict.Email,
            }),
            ExternalLoginFlowResult.ConfirmationRequired confirmation => View("ExternalLoginConfirmation",
                new ExternalLoginConfirmationViewModel()
                {
                    ReturnUrl = confirmation.ReturnUrl ?? "",
                    LoginProviderName = confirmation.LoginProviderName,
                    RulesApproved = false,
                }),
            ExternalLoginFlowResult.SignedIn => RedirectToLocal(returnUrl),
            _ => throw new InvalidOperationException($"Неожиданный результат внешнего логина: {result.GetType().Name}"),
        };
    }

    [AllowAnonymous]
    public ActionResult GoogleDeprecated() => View();

    //
    // POST: /Account/ExternalLoginConfirmation
    // Antiforgery-токен проверяем сами, как в Login
    [HttpPost]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<ActionResult> ExternalLoginConfirmation(
        ExternalLoginConfirmationViewModel model, [FromServices] IAntiforgery antiforgery)
    {
        if (IsIdPortalLoginEnabled)
        {
            return await LoginThroughIdPortalAsync(model.ReturnUrl);
        }

        if (!await antiforgery.IsRequestValidAsync(HttpContext))
        {
            return new AntiforgeryValidationFailedResult();
        }

        if (User.Identity?.IsAuthenticated == true)
        {
            return RedirectToAction("Index", "Manage");
        }

        if (ModelState.IsValid)
        {
            var result = await externalLoginFlowService.ConfirmExternalLoginAsync(model.ReturnUrl, HttpContext.RequestAborted);
            switch (result)
            {
                case ExternalLoginConfirmationResult.SignedIn:
                    return RedirectToLocal(model.ReturnUrl);
                case ExternalLoginConfirmationResult.ExternalLoginMissing:
                    return View("ExternalLoginFailure");
                case ExternalLoginConfirmationResult.EmailMissing:
                    ModelState.AddModelError("", "Невозможно создать аккаунт, если в соцсети не указан ваш email. Создайте аккаунт обычным способом, а потом привяжите к нему соцсеть");
                    break;
                case ExternalLoginConfirmationResult.IdentityFailed identityFailed:
                    ModelState.AddErrors(identityFailed.Result);
                    break;
            }
        }

        return View(model);
    }

    // Доступ и antiforgery-токен проверяем сами: «Выйти» должно работать и после того, как сессия Portal истекла.
    // Токен в форме привязан к пользователю, и глобальный фильтр такой запрос отклонил бы, а сессия IdPortal осталась бы жива.
    [HttpPost]
    [AllowAnonymous]
    [IgnoreAntiforgeryToken]
    public async Task<ActionResult> LogOff(string? returnUrl, [FromServices] IAntiforgery antiforgery)
    {
        var isTokenValid = await antiforgery.IsRequestValidAsync(HttpContext);

        if (IsIdPortalLoginEnabled)
        {
            // Чужая форма никого не разлогинит. Но и на страницу выхода IdPortal с живой сессией не отправляем:
            // там написано «Вы вышли с сайта». Скорее всего, это устаревшая вкладка, поэтому просим нажать ещё раз.
            if (!isTokenValid && User.Identity?.IsAuthenticated == true)
            {
                return View("ConfirmLogOff", returnUrl);
            }
            if (isTokenValid)
            {
                await signInManager.SignOutAsync();
            }
            await HttpContext.SignOutIdPortalAsync(returnUrl);
            return new EmptyResult();
        }

        if (User.Identity?.IsAuthenticated != true)
        {
            return Challenge();
        }
        if (!isTokenValid)
        {
            return new AntiforgeryValidationFailedResult();
        }

        await signInManager.SignOutAsync();
        return RedirectToLocal(returnUrl);
    }

    //
    // GET: /Account/ExternalLoginFailure
    [AllowAnonymous]
    public ActionResult ExternalLoginFailure() => View();

    #region Helpers
    private ActionResult RedirectToLocal(string? returnUrl)
    {
        if (Url.IsLocalUrl(returnUrl))
        {
            return Redirect(returnUrl);
        }

        return RedirectToAction("Index", "Home");
    }

    #endregion

    [AllowAnonymous]
    public async Task<ActionResult> AccessDenied(string returnUrl, int? projectId,
        [FromServices] IProjectMetadataRepository projectMetadataRepository,
        [FromServices] ICurrentUserAccessor currentUserAccessor)
    {
        if (projectId is int projectIdValue)
        {
            ViewBag.ProjectId = projectIdValue;
            var projectInfo = await projectMetadataRepository.GetProjectMetadata(new(projectIdValue));
            return View("ErrorNoAccessToProject", NoAccessToProjectViewModelBuilder.Build(projectInfo, currentUserAccessor.UserIdentificationOrDefault));
        }
        return View("AccessDenied", returnUrl);
    }
}
