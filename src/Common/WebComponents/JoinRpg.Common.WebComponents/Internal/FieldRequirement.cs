using System.ComponentModel.DataAnnotations;
using System.Linq.Expressions;
using System.Reflection;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Обязательность поля ввода (стандарт 16): по параметру <c>Required</c> или по <c>[Required]</c> на свойстве
/// из <c>ValueExpression</c>. Общая для всех полей пакета, чтобы правило не копировалось по компонентам.
/// </summary>
/// <param name="IsRequired">Поле обязательно.</param>
/// <param name="Message">Сообщение для <c>data-val-required</c>; null, если поле необязательно.</param>
internal readonly record struct FieldRequirement(bool IsRequired, string? Message)
{
    /// <summary>
    /// Значение атрибута <c>aria-required</c>: его читает экранный диктор (<c>data-val-*</c> он не читает).
    /// Нативный <c>required</c> поля не ставят: браузерная валидация подменила бы русские сообщения.
    /// </summary>
    public string? AriaRequired => IsRequired ? "true" : null;

    /// <summary>Значение атрибута <c>data-val</c>: включает клиентскую валидацию jquery.validate.unobtrusive.</summary>
    public string? DataVal => IsRequired ? "true" : null;

    /// <param name="required">Параметр <c>Required</c> компонента: делает поле обязательным и без атрибута на свойстве.</param>
    /// <param name="requiredMessage">Сообщение по умолчанию, если у <c>[Required]</c> своего нет.</param>
    /// <param name="valueExpression">Выражение привязки; <c>[Required]</c> ищется на свойстве, к которому оно обращается.</param>
    public static FieldRequirement Resolve(bool required, string? requiredMessage, LambdaExpression? valueExpression)
    {
        var property = valueExpression?.AsPropertyAccess();
        var modelRequired = property?.GetCustomAttribute<RequiredAttribute>() is { } attribute && Counts(attribute, property)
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

    private static bool Counts(RequiredAttribute attribute, PropertyInfo property)
    {
        // AllowEmptyStrings: пустая строка проходит серверную валидацию — для текстового поля это не обязательность.
        if (attribute.AllowEmptyStrings)
        {
            return false;
        }

        // У галочки «обязательно» для диктора значит «надо отметить», а [Required] на bool этого не требует
        // (false — тоже значение): такую обязательность даёт только [BooleanRequired]. У списков [Required] на
        // ненуллимом значении тоже выполнен всегда, но «обязательно» там не вводит в заблуждение — выбор нужен.
        return property.PropertyType != typeof(bool) || attribute is BooleanRequiredAttribute;
    }
}
