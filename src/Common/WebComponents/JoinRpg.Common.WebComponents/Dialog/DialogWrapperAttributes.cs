using System.Reflection;
using Microsoft.AspNetCore.Components;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Прочие атрибуты обёрток над <see cref="JoinDialog"/> (<see cref="JoinMessageDialog"/>, <c>JoinFormDialog</c>):
/// уходят на <c>&lt;dialog&gt;</c> через <see cref="JoinDialog.AdditionalAttributes"/>, <c>class</c> дописывается
/// к собственному классу обёртки.
/// </summary>
internal static class DialogWrapperAttributes
{
    // Словарь передаётся в компонент JoinDialog, а не в элемент: Razor сопоставил бы ключ с параметром
    // JoinDialog (без учёта регистра) — и Buttons или FooterContent молча заменили бы кнопки обёртки
    // (у JoinFormDialog — вместе с проверкой формы при отправке). Такие ключи не пропускаем.
    private static readonly HashSet<string> JoinDialogParameters =
        new(typeof(JoinDialog)
            .GetProperties(BindingFlags.Public | BindingFlags.Instance)
            .Where(property => property.GetCustomAttribute<ParameterAttribute>() is { CaptureUnmatchedValues: false })
            .Select(property => property.Name),
            StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// Атрибуты для <see cref="JoinDialog"/>: всё, кроме <c>class</c>, как есть, <c>class</c> — после
    /// <paramref name="ownClass"/>.
    /// </summary>
    /// <exception cref="InvalidOperationException">Ключ совпадает с параметром <see cref="JoinDialog"/>.</exception>
    public static Dictionary<string, object> Build(IReadOnlyDictionary<string, object>? additionalAttributes, string ownClass, string wrapperName)
    {
        var result = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        string? extraClass = null;
        foreach (var (name, value) in additionalAttributes ?? new Dictionary<string, object>())
        {
            if (JoinDialogParameters.Contains(name))
            {
                throw new InvalidOperationException(
                    $"{wrapperName} не передаёт параметр {name} в JoinDialog: он задаётся самой обёрткой или не поддерживается ею");
            }
            if (string.Equals(name, "class", StringComparison.OrdinalIgnoreCase))
            {
                extraClass = value?.ToString();
            }
            else
            {
                result[name] = value;
            }
        }
        result["class"] = string.IsNullOrWhiteSpace(extraClass) ? ownClass : ownClass + " " + extraClass;
        return result;
    }
}
