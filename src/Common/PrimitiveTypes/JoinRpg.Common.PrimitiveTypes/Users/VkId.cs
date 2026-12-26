namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>Идентификатор пользователя ВКонтакте.</summary>
/// <param name="Value">Строковое значение id ВКонтакте.</param>
[TypedStringValue]
public partial record VkId(string Value);
