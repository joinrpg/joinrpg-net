using System.Collections.Immutable;
using System.Text.Json;
using Microsoft.AspNetCore.Http;

namespace JoinRpg.IdPortal.OAuthServer;

/// <summary>
/// Контракт между <c>connect/authorize</c> и страницей согласия (ADR012 §4).
/// <para>
/// Само согласие <c>connect/authorize</c> из запроса не принимает: выдать его может только
/// страница согласия, POST-ом с antiforgery-токеном (см. <see cref="IOAuthConsentService"/>).
/// Иначе достаточно было бы заманить залогиненного пользователя по ссылке, чтобы открыть
/// доступ к его проектам без его ведома — клиенты в CIMD регистрируются самозаписью,
/// так что «свой» client_id доступен кому угодно.
/// </para>
/// <para>
/// Через query приходит только отказ: подделать его никому не выгодно — в худшем случае
/// одна попытка авторизации закончится <c>access_denied</c>.
/// </para>
/// </summary>
public static class OAuthConsent
{
    /// <summary>Отказ, который страница согласия передаёт в <c>connect/authorize</c> через query.</summary>
    public const string ConsentParameter = "consent";
    public const string Denied = "denied";

    /// <summary>
    /// Имя галочки проекта. Id — в имени, а не порядковый номер: список проектов мог измениться между
    /// показом страницы и отправкой, и номер указал бы на другой проект.
    /// </summary>
    public static string GetProjectFieldName(int projectId) => $"project-{projectId}";

    /// <summary>
    /// Отмечен ли проект. Галочка (JoinCheckbox) постит пару true + скрытое false, снятая — только false.
    /// </summary>
    public static bool IsProjectSelected(IFormCollection form, int projectId)
        => form[GetProjectFieldName(projectId)].Contains("true");

    /// <summary>Имя поля формы с решением пользователя и его значение «разрешить».</summary>
    public const string DecisionField = "decision";
    public const string Granted = "granted";

    /// <summary>
    /// Claim type carrying the project ids the user granted access to. Access-token-only.
    /// </summary>
    public const string ProjectsClaimType = "projects";

    public static string FormatProjectIds(IEnumerable<int> projectIds) => string.Join(",", projectIds);

    internal static void StoreGrantedProjects(Dictionary<string, JsonElement> properties, IReadOnlyCollection<int> projectIds)
    {
        if (projectIds.Count > 0)
        {
            properties[ProjectsClaimType] = JsonSerializer.SerializeToElement(projectIds);
        }
    }

    internal static int[] ReadGrantedProjects(ImmutableDictionary<string, JsonElement> properties)
        => properties.TryGetValue(ProjectsClaimType, out var element)
            ? element.Deserialize<int[]>() ?? []
            : [];
}
