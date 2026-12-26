using System.Text.Json.Serialization;

namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>Идентификатор игры на КогдаИгре (kogda-igra.ru).</summary>
/// <param name="Value">Числовой id игры на КогдаИгре.</param>
[method: JsonConstructor]
[TypedEntityId(ShortName = "KogdaIgra")]
public partial record KogdaIgraIdentification(int Value);
