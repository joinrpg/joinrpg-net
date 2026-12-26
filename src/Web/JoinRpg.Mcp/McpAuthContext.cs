using JoinRpg.Common.WebInfrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;
using ModelContextProtocol;
using OpenIddict.Abstractions;

namespace JoinRpg.Mcp;

/// <summary>
/// Проекты, выбранные пользователем на экране согласия OAuth (ADR012 §4), читаются из токена
/// по claim <c>projects</c>. Managers-слой сам проверяет <c>HasMasterAccess</c> — этот класс
/// добавляет MCP-специфичные проверки поверх: доступ только к тем проектам, которые явно выбраны
/// в согласии, даже если пользователь мастер и в других, и scope на запись.
/// </summary>
public class McpAuthContext(IHttpContextAccessor httpContextAccessor, IOptions<JoinRpgHostNamesOptions> hostNames)
{
    // Должно совпадать с OAuthConsent.ProjectsClaimType в JoinRpg.IdPortal.OAuthServer —
    // общего кода между Portal и IdPortal здесь нет, это контракт токена.
    private const string ProjectsClaimType = "projects";

    private IReadOnlySet<int> GrantedProjectIds => field ??= Parse(
        httpContextAccessor.HttpContext?.User.FindFirst(ProjectsClaimType)?.Value);

    public bool IsProjectGranted(int projectId) => GrantedProjectIds.Contains(projectId);

    public void EnsureProjectGranted(int projectId)
    {
        if (!IsProjectGranted(projectId))
        {
            // Просто переподключиться мало: пока согласие действует, экран выбора проектов не показывается.
            throw new McpException(
                $"Доступ к проекту {projectId} не предоставлен: он не был выбран при подключении. "
                + $"Отзовите доступ этого приложения на https://{hostNames.Value.IdHost}/oauth/applications "
                + "и подключитесь заново, отметив проект в списке.");
        }
    }

    /// <summary>
    /// Запасной рубеж: обычно вызов без нужного scope отклоняет ещё <see cref="McpScopeChallenge"/>, с HTTP 403.
    /// </summary>
    /// <remarks>
    /// Интроспекция возвращает scope одной строкой через пробел (claim <c>scope</c>), а OpenIddict раскладывает
    /// её по одному в claim'ы <c>oi_scp</c> — их и читает <c>HasScope</c>.
    /// </remarks>
    public void EnsureScopeGranted(string scope)
    {
        if (httpContextAccessor.HttpContext?.User.HasScope(scope) != true)
        {
            throw new McpException(McpScopes.GetMissingScopeMessage(scope));
        }
    }

    private static HashSet<int> Parse(string? raw) =>
        string.IsNullOrEmpty(raw)
            ? new HashSet<int>()
            : raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(int.Parse)
                .ToHashSet();
}
