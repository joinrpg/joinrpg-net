using System.Text.Json.Serialization;

namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>Идентификатор аватарки пользователя.</summary>
/// <param name="Value">Числовой id аватарки.</param>
[method: JsonConstructor]
[TypedEntityId]
public partial record AvatarIdentification(int Value)
{
}
