using System.Text.Json;

namespace JoinRpg.IdPortal.Test.Infrastructure;

public static class WebApiHelpers
{
    private const string StateMarker = "<!--Blazor-WebAssembly-Component-State:";

    /// <summary>
    /// Antiforgery-токен, который страница передаёт островам WebAssembly. Берём его оттуда же, откуда Blazor:
    /// если страница перестанет его отдавать, все действия островов начнут получать 400.
    /// </summary>
    public static async Task<string> GetIslandAntiforgeryTokenAsync(this HttpClient client, string page)
    {
        var state = ParseIslandState(await client.GetStringAsync(page));
        state.ShouldNotBeEmpty($"На странице {page} нет состояния для WebAssembly");
        return state
            .Where(value => value.ValueKind == JsonValueKind.Object && value.TryGetProperty("formFieldName", out _))
            .Select(value => value.GetProperty("value").GetString())
            .ShouldHaveSingleItem().ShouldNotBeNull();
    }

    /// <summary>
    /// Состояние, которое страница передаёт островам WebAssembly, в том числе данные из <c>[PersistentState]</c>.
    /// В HTML оно в base64, поэтому поиском по странице его не найти. Без островов — пустой список.
    /// </summary>
    public static List<JsonElement> ParseIslandState(string html)
    {
        var start = html.IndexOf(StateMarker, StringComparison.Ordinal);
        if (start < 0)
        {
            return [];
        }
        start += StateMarker.Length;
        var end = html.IndexOf("-->", start, StringComparison.Ordinal);

        var state = JsonSerializer.Deserialize<Dictionary<string, byte[]>>(Convert.FromBase64String(html[start..end]))!;
        return [.. state.Values.Select(value => JsonSerializer.Deserialize<JsonElement>(value))];
    }

    /// <summary>Есть ли текст в данных, переданных островам: тогда остров не запрашивает их второй раз.</summary>
    public static bool IslandStateContains(string html, string text)
        => ParseIslandState(html).Any(value => value.GetRawText().Contains(text, StringComparison.Ordinal));

    public static async Task<HttpResponseMessage> PostWebApiAsync<TBody>(
        this HttpClient client, string uri, TBody body, string? antiforgeryToken)
    {
        using var request = new HttpRequestMessage(HttpMethod.Post, uri) { Content = JsonContent.Create(body) };
        if (antiforgeryToken is not null)
        {
            request.Headers.Add("RequestVerificationToken", antiforgeryToken);
        }
        return await client.SendAsync(request);
    }
}
