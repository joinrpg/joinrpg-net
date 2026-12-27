using System.Runtime.CompilerServices;
using JoinRpg.Common.WebInfrastructure;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Interfaces;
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

    public bool IsProjectGranted(ProjectIdentification projectId) => GrantedProjectIds.Contains(projectId.Value);

    private void EnsureProjectGranted(ProjectIdentification projectId)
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
    /// Проект, к которому относится вызов: берётся из id и проверяется по согласию (ADR036 §5). Инструмент должен
    /// брать проект только отсюда — так проверку нельзя забыть.
    /// </summary>
    /// <param name="id">Обязательный id вызова.</param>
    /// <param name="requiredIds">Id из списков вызова (например, id полей): <c>null</c> среди них — ошибка.</param>
    /// <param name="optionalIds">Необязательные id вызова (например, курсор): <c>null</c> значит «не передан».</param>
    /// <param name="name">Имя параметра инструмента — для текста ошибки.</param>
    public ProjectIdentification GetGrantedProject(
        IProjectEntityId? id,
        IEnumerable<IProjectEntityId?>? requiredIds = null,
        IEnumerable<IProjectEntityId?>? optionalIds = null,
        [CallerArgumentExpression(nameof(id))] string name = "id")
    {
        if (id is null)
        {
            throw new McpException($"Не передан обязательный параметр {name}.");
        }

        return GetSingleGrantedProject([
            id,
            .. (requiredIds ?? []).Select(x => x ?? throw new McpException("В одном из списков вызова null вместо id.")),
            .. (optionalIds ?? []).OfType<IProjectEntityId>(),
        ]);
    }

    /// <summary>То же для списка id: он не может быть пустым, потому что проект больше взять неоткуда.</summary>
    public ProjectIdentification GetGrantedProjectOfAll<TId>(
        IReadOnlyCollection<TId?>? ids,
        [CallerArgumentExpression(nameof(ids))] string name = "ids")
        where TId : class, IProjectEntityId
    {
        if (ids is not { Count: > 0 })
        {
            throw new McpException($"Не передан {name} — нужен список хотя бы из одного id.");
        }

        if (ids.Any(id => id is null))
        {
            throw new McpException($"В списке {name} есть null вместо id.");
        }

        return GetSingleGrantedProject([.. ids.OfType<IProjectEntityId>()]);
    }

    private ProjectIdentification GetSingleGrantedProject(IReadOnlyCollection<IProjectEntityId> ids)
    {
        // Сначала согласие по каждому id: о проекте вне согласия отвечаем одинаково, что бы ещё ни передали.
        foreach (var id in ids)
        {
            EnsureProjectGranted(id.ProjectId);
        }

        ProjectIdentification[] projects = [.. ids.Select(id => id.ProjectId).Distinct()];
        return projects is [var project]
            ? project
            : throw new McpException(
                $"В одном вызове id из разных проектов: {string.Join(", ", projects.Select(p => p.ToString()))}. "
                + "Сделай отдельный вызов для каждого проекта.");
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
