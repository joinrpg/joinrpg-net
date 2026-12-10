using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using System.Reflection;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Обязательность строкового поля ввода (<see cref="JoinTextInput"/>, <see cref="JoinPasswordInput"/>):
/// по параметру <c>Required</c> или по <c>[Required]</c> на свойстве из <c>ValueExpression</c>.
/// </summary>
/// <param name="IsRequired">Поле обязательно.</param>
/// <param name="Message">Сообщение для <c>data-val-required</c>; null, если поле необязательно.</param>
internal readonly record struct TextFieldRequirement(bool IsRequired, string? Message)
{
    public static TextFieldRequirement Resolve(bool required, string requiredMessage, Expression<Func<string>>? valueExpression)
    {
        var property = valueExpression?.AsPropertyAccess();
        // AllowEmptyStrings: пустая строка проходит серверную валидацию — для текстового поля это не обязательность.
        var modelRequired = property?.GetCustomAttribute<RequiredAttribute>() is { AllowEmptyStrings: false } attribute
            ? attribute
            : null;

        if (!required && modelRequired is null)
        {
            return new(IsRequired: false, Message: null);
        }

        var modelMessage = modelRequired is { ErrorMessage: not null } or { ErrorMessageResourceType: not null }
            ? modelRequired.FormatErrorMessage(property!.GetDisplayName())
            : null;
        return new(IsRequired: true, Message: modelMessage ?? requiredMessage);
    }
}
