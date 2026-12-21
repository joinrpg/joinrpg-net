using System.ComponentModel.DataAnnotations;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Обязательная галочка: свойство типа <see cref="bool"/> валидно, только если оно <c>true</c>
/// (например, согласие с правилами в <see cref="JoinCheckbox"/>).
/// </summary>
/// <remarks>
/// Наследует <see cref="RequiredAttribute"/>, поэтому ставить оба атрибута на одно свойство незачем.
/// </remarks>
[AttributeUsage(AttributeTargets.Property)]
public class BooleanRequiredAttribute : RequiredAttribute
{
    /// <inheritdoc />
    public override bool IsValid(object? value)
    {
        if (value is null)
        {
            return false;
        }

        if (value.GetType() != typeof(bool))
        {
            throw new InvalidOperationException("Can only be used on boolean properties.");
        }

        return (bool)value;
    }
}
