using System.Linq.Expressions;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Область имён полей формы: каскадируется формой (<see cref="JoinEditForm"/>) и определяет, какое имя
/// получает поле ввода без явного параметра <c>Name</c> (явный <c>Name</c> побеждает над областью).
/// <list type="bullet">
/// <item><see cref="Prefixed"/> — интерактивная форма: имя квалифицируется префиксом, чтобы браузерное
/// автодополнение не принимало служебные поля (название метода оплаты, расхода и т.п.) за персональные данные.</item>
/// <item><see cref="ExpressionPath"/> — статическая SSR-форма: имя — полный путь выражения привязки
/// (<c>Input.Email</c>), как у <c>InputBase</c>. Только по нему <c>[SupplyParameterFromForm]</c> свяжет поле
/// с моделью: голое имя свойства (<c>Email</c>) биндер не видит.</item>
/// </list>
/// </summary>
internal sealed class InputNameScope
{
    private readonly string? prefix;

    private InputNameScope(string? prefix) => this.prefix = prefix;

    /// <summary>Область интерактивной формы: имена полей получают префикс <paramref name="prefix"/>.</summary>
    public static InputNameScope Prefixed(string prefix) => new(prefix);

    /// <summary>Область статической SSR-формы: имена полей — полный путь выражения привязки.</summary>
    public static InputNameScope ExpressionPath { get; } = new(prefix: null);

    /// <summary>
    /// Эффективное имя поля ввода: явное <paramref name="explicitName"/> побеждает; иначе имя выводится
    /// из привязки по правилам области (без области — имя свойства как есть).
    /// </summary>
    public static string? Resolve(
        string? explicitName,
        InputNameScope? scope,
        in FieldIdentifier fieldIdentifier,
        LambdaExpression? valueExpression)
    {
        if (explicitName is not null)
        {
            return explicitName;
        }
        if (scope is null || fieldIdentifier.FieldName is null)
        {
            return fieldIdentifier.FieldName;
        }
        if (scope.prefix is not null)
        {
            return $"{scope.prefix}.{fieldIdentifier.FieldName}";
        }
        return valueExpression is null ? fieldIdentifier.FieldName : FormatPath(valueExpression);
    }

    /// <summary>
    /// Путь цепочки обращений к членам: <c>() =&gt; Input.Email</c> → <c>Input.Email</c>. Цепочка обрывается
    /// на константе — захваченном замыкании или самом компоненте, как в именах полей у <c>InputBase</c>.
    /// </summary>
    private static string FormatPath(LambdaExpression valueExpression)
    {
        var members = new Stack<string>();
        var node = valueExpression.Body;
        while (node is MemberExpression member)
        {
            members.Push(member.Member.Name);
            node = member.Expression;
        }
        if (node is not (null or ConstantExpression))
        {
            throw new ArgumentException(
                $"Имя поля статической формы выводится только из цепочки свойств, а не из «{valueExpression}». Задайте Name явно.",
                nameof(valueExpression));
        }
        return string.Join('.', members);
    }
}
