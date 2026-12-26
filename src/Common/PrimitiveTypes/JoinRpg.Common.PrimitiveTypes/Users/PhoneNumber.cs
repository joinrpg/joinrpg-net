namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>Номер телефона пользователя. Формат типом не проверяется.</summary>
/// <param name="Value">Номер телефона в строковом виде.</param>
[TypedStringValue]
public partial record PhoneNumber(string Value);
