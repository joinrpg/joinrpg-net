using System.Diagnostics.CodeAnalysis;
using JoinRpg.Common.WebInfrastructure;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Options;

namespace JoinRpg.IdPortal.Components.Account;

internal sealed class IdentityRedirectManager(NavigationManager navigationManager, IOptions<JoinRpgHostNamesOptions> hostNames)
{
    public const string StatusCookieName = "Identity.StatusMessage";

    private static readonly CookieBuilder StatusCookieBuilder = new()
    {
        SameSite = SameSiteMode.Strict,
        HttpOnly = true,
        IsEssential = true,
        MaxAge = TimeSpan.FromSeconds(5),
    };

    [DoesNotReturn]
    public void RedirectTo(string? uri)
    {
        uri ??= "";

        // Prevent open redirects.
        if (!Uri.IsWellFormedUriString(uri, UriKind.Relative))
        {
            uri = navigationManager.ToBaseRelativePath(uri);
        }

        Navigate(uri);
    }

    /// <summary>
    /// Редирект после успешного входа. С returnUrl на MainHost отправляем на вход в Portal, а он вернёт на нужную
    /// страницу (#6380): сразу на неё нельзя, сессии Portal ещё нет. Чужой returnUrl отбрасывается — тогда на главную.
    /// </summary>
    [DoesNotReturn]
    public void RedirectToReturnUrl(string? returnUrl)
        => Navigate(GetLocalReturnUrl(returnUrl)
            ?? (IsOnMainHost(returnUrl) ? ReturnUrlValidator.BuildLoginLink(returnUrl, hostNames.Value) : ""));

    /// <summary>
    /// returnUrl, который можно передавать дальше по страницам входа: локальный путь IdPortal или адрес на MainHost.
    /// Чужой адрес — null.
    /// </summary>
    public string? GetSafeReturnUrl(string? returnUrl)
        => GetLocalReturnUrl(returnUrl) ?? (IsOnMainHost(returnUrl) ? returnUrl : null);

    private bool IsOnMainHost(string? returnUrl)
        => ReturnUrlValidator.GetMainHostPathAndQuery(returnUrl, hostNames.Value) is not null;

    /// <summary>
    /// returnUrl как локальный путь IdPortal или null, если он ведёт не сюда.
    /// </summary>
    private string? GetLocalReturnUrl(string? returnUrl)
    {
        // connect/authorize присылает абсолютный адрес того хоста, на который пришёл запрос. Это не всегда IdHost:
        // есть ещё служебный домен (manifests/*/service-domain-ingress.yaml). Остаток пути проверит валидатор.
        if (returnUrl?.StartsWith(navigationManager.BaseUri, StringComparison.OrdinalIgnoreCase) == true)
        {
            returnUrl = "/" + returnUrl[navigationManager.BaseUri.Length..];
        }

        return ReturnUrlValidator.GetIdPortalLocalReturnUrl(returnUrl, hostNames.Value);
    }

    [DoesNotReturn]
    private void Navigate(string uri)
    {
        // During static rendering, NavigateTo throws a NavigationException which is handled by the framework as a redirect.
        // So as long as this is called from a statically rendered Identity component, the InvalidOperationException is never thrown.
        navigationManager.NavigateTo(uri);
        throw new InvalidOperationException($"{nameof(IdentityRedirectManager)} can only be used during static rendering.");
    }

    [DoesNotReturn]
    public void RedirectTo(string uri, Dictionary<string, object?> queryParameters)
    {
        var uriWithoutQuery = navigationManager.ToAbsoluteUri(uri).GetLeftPart(UriPartial.Path);
        var newUri = navigationManager.GetUriWithQueryParameters(uriWithoutQuery, queryParameters);
        RedirectTo(newUri);
    }

    [DoesNotReturn]
    public void RedirectToWithStatus(string uri, string message, HttpContext context)
    {
        context.Response.Cookies.Append(StatusCookieName, message, StatusCookieBuilder.Build(context));
        RedirectTo(uri);
    }

    private string CurrentPath => navigationManager.ToAbsoluteUri(navigationManager.Uri).GetLeftPart(UriPartial.Path);

    [DoesNotReturn]
    public void RedirectToCurrentPage() => RedirectTo(CurrentPath);

    [DoesNotReturn]
    public void RedirectToCurrentPageWithStatus(string message, HttpContext context)
        => RedirectToWithStatus(CurrentPath, message, context);
}
