using System.ComponentModel.DataAnnotations;
using JoinRpg.Common.PrimitiveTypes;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Email, который примет почтовый сервис: строже <see cref="EmailAddressAttribute"/>,
/// проверяет адрес по <see cref="Email.IsWellFormed"/> (например, отвергает <c>user.@example.com</c>).
/// Ставить там, где адрес сохраняется (регистрация, смена email), а не на вход: в базе есть
/// старые адреса, которые проверку не пройдут, а их владельцы должны входить по-прежнему.
/// </summary>
/// <remarks>
/// Пустое значение считается валидным — обязательность задаёт <see cref="RequiredAttribute"/>.
/// Пробелы по краям не считаются ошибкой: сервер обрезает их сам.
/// </remarks>
[AttributeUsage(AttributeTargets.Property | AttributeTargets.Field | AttributeTargets.Parameter)]
public class WellFormedEmailAttribute : ValidationAttribute
{
    /// <summary>
    /// Создаёт атрибут с текстом ошибки по умолчанию.
    /// </summary>
    public WellFormedEmailAttribute() : base("Некорректный email") { }

    /// <inheritdoc />
    public override bool IsValid(object? value)
        => value switch
        {
            null => true,
            string s when string.IsNullOrWhiteSpace(s) => true,
            string s => Email.IsWellFormed(s.Trim()),
            _ => false,
        };
}
