using Microsoft.AspNetCore.WebUtilities;

namespace JoinRpg.Portal.Test.UriRouting;

/// <summary>Куда должна вести ссылка: action контроллера или Razor-страница.</summary>
internal sealed record ExpectedEndpoint(string? Controller, string? Action, string? Page)
{
    public static ExpectedEndpoint ActionOf<TController>(string action) => new(typeof(TController).FullName, action, null);

    public static ExpectedEndpoint PageAt(string page) => new(null, null, page);

    public bool IsMatchedBy(RouteProbeMatch match)
        => Page is not null
            ? string.Equals(match.Page, Page, StringComparison.OrdinalIgnoreCase)
            : match.Controller == Controller && string.Equals(match.Action, Action, StringComparison.OrdinalIgnoreCase);

    public override string ToString() => Page is not null ? $"страница {Page}" : $"{Controller}.{Action}";
}

internal static class RouteProbeAssertions
{
    /// <summary>
    /// Ссылка однозначно ведёт в <paramref name="expected"/>, все ключи query этот endpoint умеет
    /// связать, а значения (из пути и query вместе, после декодирования) совпадают с <paramref name="values"/>.
    /// </summary>
    public static void ShouldResolveTo(this RouteProbeOutcome outcome, ExpectedEndpoint expected, object? values = null)
    {
        if (outcome.Result is not { } result)
        {
            throw new ShouldAssertException(
                $"{outcome}: ни один endpoint не подошёл (HTTP {outcome.StatusCode}), ожидался {expected}");
        }

        if (result.Matches.Length != 1)
        {
            throw new ShouldAssertException(
                $"{outcome}: неоднозначно, подходят {string.Join(", ", result.Matches.Select(Describe))}");
        }

        var match = result.Matches[0];
        if (!expected.IsMatchedBy(match))
        {
            throw new ShouldAssertException($"{outcome}: ведёт в {Describe(match)}, ожидался {expected}");
        }

        var query = QueryHelpers.ParseQuery(new Uri(new Uri("https://localhost"), outcome.PathAndQuery).Query);
        var unbindable = query.Keys
            .Where(key => !match.BindableKeys.Contains(key, StringComparer.OrdinalIgnoreCase))
            .ToList();
        if (unbindable.Count > 0)
        {
            throw new ShouldAssertException(
                $"{outcome}: {Describe(match)} не связывает параметры query {string.Join(", ", unbindable)}");
        }

        if (values is null)
        {
            return;
        }

        // При связывании значение из пути побеждает query — одно имя в обоих местах прятало бы
        // ошибку: тест видел бы значение из query, а action получил бы из пути.
        var actual = new Dictionary<string, string?>(match.RouteValues, StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in query)
        {
            if (!actual.TryAdd(key, value.ToString()))
            {
                throw new ShouldAssertException($"{outcome}: {key} задан и в пути, и в query");
            }
        }

        foreach (var property in values.GetType().GetProperties())
        {
            var expectedRaw = property.GetValue(values);
            // Значение в пути ещё не значит, что его кто-то связывает: параметр action могли переименовать.
            if (expectedRaw is not null && !match.BindableKeys.Contains(property.Name, StringComparer.OrdinalIgnoreCase))
            {
                throw new ShouldAssertException($"{outcome}: {Describe(match)} не связывает {property.Name}");
            }
            _ = actual.TryGetValue(property.Name, out var actualValue);
            if (expectedRaw is null)
            {
                if (!string.IsNullOrEmpty(actualValue))
                {
                    throw new ShouldAssertException(
                        $"{outcome}: {property.Name} = {actualValue}, значения быть не должно");
                }
                continue;
            }

            var expectedValue = Convert.ToString(expectedRaw, System.Globalization.CultureInfo.InvariantCulture);
            if (actualValue is null)
            {
                throw new ShouldAssertException($"{outcome}: нет значения {property.Name}, ожидалось {expectedValue}");
            }

            // bool биндится без учёта регистра: true и True — одно значение.
            var equal = expectedRaw is bool expectedBool
                ? bool.TryParse(actualValue, out var actualBool) && actualBool == expectedBool
                : actualValue == expectedValue;
            if (!equal)
            {
                throw new ShouldAssertException(
                    $"{outcome}: {property.Name} = {actualValue}, ожидалось {expectedValue}");
            }
        }
    }

    /// <summary>
    /// Фрагмент ссылки (вместе с <c>#</c>, пустой — если его нет) совпадает с <paramref name="expected"/>.
    /// Роутинг фрагмент не видит, поэтому сверяется отдельно.
    /// </summary>
    public static void ShouldHaveFragment(this Uri uri, string expected)
    {
        var actual = FragmentOf(uri);
        if (actual != expected)
        {
            throw new ShouldAssertException(
                $"{uri}: фрагмент «{actual}», ожидался «{expected}»");
        }
    }

    // У относительного Uri свойство Fragment бросает исключение — разбираем строку.
    private static string FragmentOf(Uri uri)
    {
        if (uri.IsAbsoluteUri)
        {
            return uri.Fragment;
        }
        var index = uri.OriginalString.IndexOf('#');
        return index < 0 ? "" : uri.OriginalString[index..];
    }

    private static string Describe(RouteProbeMatch match)
        => match.Page is not null ? $"страница {match.Page}"
            : match.Controller is not null ? $"{match.Controller}.{match.Action}"
            : match.DisplayName ?? "<без имени>";
}
