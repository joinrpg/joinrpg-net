using System.ComponentModel;
using System.Text.Json;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Matching;

namespace JoinRpg.Portal.Test.UriRouting;

/// <summary>
/// Тестовая политика роутинга: на запросах с заголовком <see cref="HeaderName"/> смотрит, какие
/// endpoint'ы настоящий матчер ASP.NET выбрал для URL, и подменяет победителя пробой, которая
/// отдаёт описание выбора в JSON. Сам action не выполняется — ни базы, ни авторизации не нужно.
/// </summary>
/// <remarks>
/// Работает последней (<see cref="Order"/>), поэтому видит кандидатов уже после всех штатных
/// политик: фильтра по HTTP-методу, ограничений роутов и подгрузки скомпилированных страниц.
/// </remarks>
internal sealed class RouteProbeMatcherPolicy : MatcherPolicy, IEndpointSelectorPolicy
{
    public const string HeaderName = "X-Route-Probe";

    public override int Order => int.MaxValue;

    public bool AppliesToEndpoints(IReadOnlyList<Endpoint> endpoints) => true;

    public Task ApplyAsync(HttpContext httpContext, CandidateSet candidates)
    {
        // На 404/405 портал перезапускает конвейер на страницу ошибки (UseStatusCodePagesWithReExecute) —
        // её сопоставление пробе не интересно, иначе опечатка в ссылке выглядела бы как «ведёт в /Error».
        if (!httpContext.Request.Headers.ContainsKey(HeaderName)
            || httpContext.Features.Get<IStatusCodeReExecuteFeature>() is not null)
        {
            return Task.CompletedTask;
        }

        var valid = Enumerable.Range(0, candidates.Count).Where(candidates.IsValidCandidate).ToList();
        if (valid.Count == 0)
        {
            return Task.CompletedTask;
        }

        // Меньший Score — выше приоритет; несколько лучших с равным Score штатный селектор
        // считает неоднозначностью, мы же отдаём их все, чтобы тест это увидел.
        var bestScore = valid.Min(i => candidates[i].Score);
        var best = valid.Where(i => candidates[i].Score == bestScore).ToList();
        var result = new RouteProbeResult([.. best.Select(i => Describe(httpContext, candidates[i]))]);

        foreach (var i in valid)
        {
            candidates.SetValidity(i, false);
        }
        candidates.ReplaceEndpoint(best[0], CreateProbeEndpoint(result), candidates[best[0]].Values);
        candidates.SetValidity(best[0], true);
        return Task.CompletedTask;
    }

    private static Endpoint CreateProbeEndpoint(RouteProbeResult result)
        => new(
            context =>
            {
                context.Response.Headers[HeaderName] = "1";
                return context.Response.WriteAsJsonAsync(result);
            },
            EndpointMetadataCollection.Empty,
            "Route probe");

    private static RouteProbeMatch Describe(HttpContext httpContext, CandidateState candidate)
    {
        // RequestPredicate у [BindProperty] без SupportsGet отсекает GET — спрашиваем его на этом же запросе.
        var actionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        var endpoint = candidate.Endpoint;
        var routeValues = (candidate.Values ?? [])
            .ToDictionary(kv => kv.Key, kv => Convert.ToString(kv.Value, System.Globalization.CultureInfo.InvariantCulture), StringComparer.OrdinalIgnoreCase);

        if (endpoint.Metadata.GetMetadata<ControllerActionDescriptor>() is { } action)
        {
            return new RouteProbeMatch(
                endpoint.DisplayName,
                Controller: action.ControllerTypeInfo.FullName,
                Action: action.ActionName,
                Page: null,
                routeValues,
                BindableKeysFor(actionContext, action.Parameters.Select(p => (p.Name, p.ParameterType, p.BindingInfo))));
        }

        if (endpoint.Metadata.GetMetadata<CompiledPageActionDescriptor>() is { } page)
        {
            // Только обработчики этого метода: параметры OnPost на GET не связываются.
            var handlerParameters = page.HandlerMethods
                .Where(h => string.Equals(h.HttpMethod, httpContext.Request.Method, StringComparison.OrdinalIgnoreCase))
                .SelectMany(h => h.Parameters)
                .Select(p => (p.Name, p.ParameterType, p.BindingInfo));
            var boundProperties = page.BoundProperties
                .Select(p => (p.Name, p.ParameterType, p.BindingInfo));
            return new RouteProbeMatch(
                endpoint.DisplayName,
                Controller: null,
                Action: null,
                Page: page.ViewEnginePath,
                routeValues,
                BindableKeysFor(actionContext, handlerParameters.Concat(boundProperties)));
        }

        return new RouteProbeMatch(endpoint.DisplayName, null, null, null, routeValues, []);
    }

    /// <summary>
    /// Какие ключи пути и query этот endpoint способен связать на этом запросе. Приблизительно:
    /// параметр простого типа (или с конвертером из строки) связывается по своему имени, сложного —
    /// по именам свойств на один уровень вглубь.
    /// </summary>
    private static string[] BindableKeysFor(
        ActionContext actionContext,
        IEnumerable<(string Name, Type Type, BindingInfo? BindingInfo)> parameters)
    {
        // projectId читают DiscoverProjectMiddleware и ProjectEntityIdModelBinder (он склеивает его с
        // голым id сущности) — отдельного параметра с таким именем у action может и не быть.
        var keys = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "projectId" };
        foreach (var (name, type, bindingInfo) in parameters)
        {
            if (bindingInfo?.RequestPredicate?.Invoke(actionContext) == false)
            {
                continue; // например, [BindProperty] без SupportsGet на GET-запросе
            }

            if (bindingInfo?.BindingSource is { } source
                && source != BindingSource.Query
                && source != BindingSource.ModelBinding
                && source != BindingSource.Path)
            {
                continue; // тело, заголовки, сервисы — не из query
            }

            if (IsSimple(type))
            {
                _ = keys.Add(bindingInfo?.BinderModelName ?? name);
            }
            else
            {
                foreach (var property in type.GetProperties())
                {
                    _ = keys.Add(property.Name);
                }
            }
        }
        return [.. keys];
    }

    private static bool IsSimple(Type type)
    {
        type = Nullable.GetUnderlyingType(type) ?? type;
        return type.IsPrimitive || type.IsEnum || type == typeof(string) || type == typeof(decimal)
            || type.GetInterfaces().Any(i => i.IsGenericType && i.GetGenericTypeDefinition() == typeof(IParsable<>))
            || TypeDescriptor.GetConverter(type).CanConvertFrom(typeof(string));
    }
}

internal sealed record RouteProbeResult(RouteProbeMatch[] Matches)
{
    public static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
}

internal sealed record RouteProbeMatch(
    string? DisplayName,
    string? Controller,
    string? Action,
    string? Page,
    Dictionary<string, string?> RouteValues,
    string[] BindableKeys);
