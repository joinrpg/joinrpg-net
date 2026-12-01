using Joinrpg.Web.Identity;
using JoinRpg.Data.Interfaces;
using JoinRpg.Interfaces;
using JoinRpg.Portal.Infrastructure.Authentication;
using JoinRpg.Services.Interfaces.Notification;
using JoinRpg.Web.Helpers;
using JoinRpg.Web.Models;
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
    IOptions<RecaptchaOptions> recaptchaOptions,
    IRecaptchaVerificator recaptchaVerificator,
    ExternalLoginFlowService externalLoginFlowService,
    ILogger<AccountController> logger
    ) : Common.JoinMvcControllerBase
{
    [AllowAnonymous]
    public async Task<ActionResult> Login(string returnUrl) => View(await CreateLoginPageViewModelAsync(returnUrl));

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
    [HttpPost]
    [AllowAnonymous]

    public async Task<ActionResult> Login(LoginViewModel model, string returnUrl)
    {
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
                logger.LogInformation("Пользователь {user} все еще не подтвердил почту, отошлем ему письмо повторно", user.UserName);
                await SendConfirmationEmail(user);
                return View("EmailUnconfirmed");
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
    // GET: /Account/Register
    [AllowAnonymous]
    public ActionResult Register()
    {
        var isRecaptchaConfigured = recaptchaVerificator.IsRecaptchaConfigured();
        return View
            (
                new RegisterViewModel()
                {
                    IsRecaptchaConfigured = isRecaptchaConfigured,
                    RecaptchaPublicKey = recaptchaOptions.Value.PublicKey,
                }
            );
    }

    //
    // POST: /Account/Register
    [HttpPost]
    [AllowAnonymous]
    public async Task<ActionResult> Register(RegisterViewModel model, [FromForm(Name = "g-recaptcha-response")] string recaptchaToken)
    {
        var isRecaptchaConfigured = recaptchaVerificator.IsRecaptchaConfigured();

        if (!ModelState.IsValid)
        {
            model.IsRecaptchaConfigured = isRecaptchaConfigured;
            model.RecaptchaPublicKey = recaptchaOptions.Value.PublicKey;
            return View(model);
        }

        //this can be null i.e. under proxy or from localhost.
        //TODO IISIntegration, etc
        var clientIp = HttpContext.Connection.RemoteIpAddress;

        if (isRecaptchaConfigured)
        {
            var isRecaptchaValid =
                !string.IsNullOrWhiteSpace(recaptchaToken) &&
                await recaptchaVerificator.ValidateToken(recaptchaToken, clientIp);

            if (!isRecaptchaValid)
            {
                ModelState.AddModelError("captcha", "Невозможно верифицировать ReCAPTCHA. Если эта ошибка повторяется, пожалуйста, обратитесь в техподдержку.");
                model.IsRecaptchaConfigured = isRecaptchaConfigured;
                model.RecaptchaPublicKey = recaptchaOptions.Value.PublicKey;
                return View(model);
            }
        }

        var currentUser = await userManager.FindByNameAsync(model.Email);

        if (currentUser != null)
        {
            ModelState.AddModelError("",
                "Вы уже зарегистрировались. Если пароль не подходит, нажмите «Забыли пароль?»");
            var loginModel = await CreateLoginPageViewModelAsync("");
            loginModel.Login.Email = model.Email;
            return View("Login", loginModel);
        }

        var user = new JoinIdentityUser { UserName = model.Email.Trim() };
        var result = await userManager.CreateAsync(user, model.Password);
        if (!result.Succeeded)
        {
            ModelState.AddErrors(result);
            model.IsRecaptchaConfigured = isRecaptchaConfigured;
            model.RecaptchaPublicKey = recaptchaOptions.Value.PublicKey;
            return View(model);
        }

        //We don't want to sign in user until he has email confirmed 
        //await SignInManager.SignInAsync(user, isPersistent:false, rememberBrowser:false);

        await SendConfirmationEmail(user);

        return View("RegisterSuccess");
    }

    private async Task SendConfirmationEmail(JoinIdentityUser user)
    {
        var code = await userManager.GenerateEmailConfirmationTokenAsync(user);
        var callbackUrl = Url.Action("ConfirmEmail",
            "Account",
            new { userId = user.Id, code },
            protocol: Request.Scheme) ?? throw new InvalidOperationException();

        await emailService.ConfirmEmail(user, callbackUrl);
    }

    //
    // GET: /Account/ConfirmEmail
    [AllowAnonymous]
    public async Task<ActionResult> ConfirmEmail(int? userId, string code)
    {
        if (userId == null || code == null)
        {
            return NotFound();
        }
        var user = await userManager.FindRequiredByIdAsync(new UserIdentification(userId.Value));
        var result = await userManager.ConfirmEmailAsync(user, code);
        if (result.Succeeded)
        {
            return View("ConfirmEmail");
        }
        else
        {
            foreach (var err in result.Errors)
            {
                logger.LogWarning("Ошибка при подтверждении email (Code={accountErrorCode}: {description}", err.Code, err.Description);
            }
            return View("ConfirmEmailFailed");
        }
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

        var user = await userManager.FindByNameAsync(model.Email);
        if (user == null)
        {
            ModelState.AddModelError("", "Email не найден");
            return View();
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

    //
    // POST: /Account/ExternalLogin
    [HttpPost]
    [AllowAnonymous]

    public ActionResult ExternalLogin(string provider, string returnUrl)
    {
        var redirectUrl = Url.Action(
            "ExternalLoginCallback",
            "Account",
            new { ReturnUrl = returnUrl },
            protocol: Request.Scheme //Ensure that it will request HTTPS if required
            );

        var authenticationProperties = signInManager.ConfigureExternalAuthenticationProperties(provider, redirectUrl);
        return Challenge(authenticationProperties, provider);
    }

    [AllowAnonymous]
    public async Task<ActionResult> ExternalLoginCallback(string returnUrl)
    {
        var auth = await HttpContext.AuthenticateAsync(IdentityConstants.ExternalScheme);

        if (auth.None)
        {
            logger.LogInformation("Неудачная попытка войти через ВК, дополнительная информация {authFailure}", auth.Failure);
            return RedirectToAction("Login");
        }

        var result = await externalLoginFlowService.HandleExternalLoginCallbackAsync(returnUrl, HttpContext.RequestAborted);
        return result switch
        {
            ExternalLoginFlowResult.Failed => RedirectToAction("Login"),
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
    [HttpPost]
    [AllowAnonymous]

    public async Task<ActionResult> ExternalLoginConfirmation(ExternalLoginConfirmationViewModel model)
    {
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

    [HttpPost]

    public async Task<ActionResult> LogOff(string returnUrl)
    {
        await signInManager.SignOutAsync();
        return RedirectToLocal(returnUrl);
    }

    //
    // GET: /Account/ExternalLoginFailure
    [AllowAnonymous]
    public ActionResult ExternalLoginFailure() => View();

    #region Helpers
    private ActionResult RedirectToLocal(string returnUrl)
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
