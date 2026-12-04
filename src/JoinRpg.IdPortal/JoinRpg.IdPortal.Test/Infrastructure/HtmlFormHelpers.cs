using System.Net;
using HtmlAgilityPack;

namespace JoinRpg.IdPortal.Test.Infrastructure;

public static class HtmlFormHelpers
{
    /// <summary>
    /// Extracts input fields that the browser would post (including hidden Blazor SSR handler fields and antiforgery token).
    /// Optionally filters by form name attribute or first found form.
    /// Как браузер, пропускает disabled и неотмеченные checkbox/radio. Повторы имени, в отличие от браузера,
    /// схлопывает в первое значение — так биндит MVC (на этом держится <c>CheckboxInput</c>: checkbox перед hidden).
    /// Как маппер форм Blazor SSR обходится с повторами, хелпер не воспроизводит.
    /// </summary>
    public static Dictionary<string, string?> GetFormFields(this HtmlDocument doc, string? formSelector = null)
    {
        var form = formSelector is not null
            ? doc.DocumentNode.SelectSingleNode($"//form[contains(@action,'{formSelector}') or @data-form-name='{formSelector}']")
            : doc.DocumentNode.SelectSingleNode("//form");

        if (form is null)
        {
            return [];
        }

        var result = new Dictionary<string, string?>();
        foreach (var input in form.SelectNodes(".//input") ?? Enumerable.Empty<HtmlNode>())
        {
            var name = input.GetAttributeValue("name", string.Empty);
            if (string.IsNullOrEmpty(name) || input.Attributes.Contains("disabled"))
            {
                continue;
            }

            var isCheckable = input.GetAttributeValue("type", string.Empty).ToLowerInvariant() is "checkbox" or "radio";
            if (isCheckable && !input.Attributes.Contains("checked"))
            {
                continue;
            }

            // Отмеченный checkbox без value браузер постит как "on".
            var value = input.GetAttributeValue("value", isCheckable ? "on" : string.Empty);
            result.TryAdd(name, WebUtility.HtmlDecode(value));
        }
        return result;
    }

    /// <summary>
    /// Заполняет поле, как пользователь в браузере: только если форма его отрендерила. Простое присваивание
    /// по индексу молча добавило бы поле, которого на странице нет, и спрятало бы сломанное имя поля
    /// (так после #6340 тесты не заметили, что вход постит Email вместо Input.Email).
    /// </summary>
    public static void Fill(this Dictionary<string, string?> fields, string name, string? value)
    {
        if (!fields.ContainsKey(name))
        {
            throw new InvalidOperationException(
                $"В форме нет поля «{name}», есть: {string.Join(", ", fields.Keys)}");
        }
        fields[name] = value;
    }

    public static string? GetAntiForgeryToken(this HtmlDocument doc)
    {
        var node = doc.DocumentNode.SelectSingleNode("//input[@name='__RequestVerificationToken']");
        return node?.GetAttributeValue("value", string.Empty);
    }

    public static async Task<HtmlDocument> AsHtmlDocument(this HttpResponseMessage response)
    {
        var responseText = await response.Content.ReadAsStringAsync();
        var doc = new HtmlDocument();
        doc.LoadHtml(responseText);
        return doc;
    }

    /// <summary>
    /// Returns the form's action URL (used to post to the correct URL including query string, e.g. ReturnUrl).
    /// Falls back to the provided fallback URL if the form has no action attribute.
    /// </summary>
    public static string GetFormAction(this HtmlDocument doc, string fallback)
    {
        var form = doc.DocumentNode.SelectSingleNode("//form");
        var action = form?.GetAttributeValue("action", string.Empty);
        return string.IsNullOrEmpty(action) ? fallback : action;
    }

    public static string? GetTitle(this HtmlDocument doc)
    {
        var titleNode = doc.DocumentNode.SelectSingleNode("//head/title");
        return titleNode is not null ? WebUtility.HtmlDecode(titleNode.InnerText) : null;
    }
}
