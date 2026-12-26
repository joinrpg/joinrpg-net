using System.Text.Json.Serialization;

namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>Идентификатор пользователя.</summary>
/// <param name="Value">Числовой id пользователя.</param>
[method: JsonConstructor]
[TypedEntityId]
public partial record class UserIdentification(int Value)
{
}
