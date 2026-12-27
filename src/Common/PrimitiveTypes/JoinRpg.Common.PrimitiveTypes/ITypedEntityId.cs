using System.Diagnostics.CodeAnalysis;

namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>
/// Реализуется всеми типами, сгенерированными через <see cref="TypedEntityIdAttribute"/>, в том числе составными.
/// Нужен там, где id приходит извне и его тип обязан быть указан явно.
/// </summary>
public interface ITypedEntityId<TSelf> : ISpanParsable<TSelf>
    where TSelf : class, ITypedEntityId<TSelf>
{
    /// <summary>
    /// Регулярное выражение для строк, которые принимает <see cref="TryParseExact"/>, — например, для JSON-схемы.
    /// Необходимое условие, но не достаточное: номер с ведущими нулями или слишком большой под него подходит.
    /// </summary>
    static abstract string ExactPattern { get; }

    /// <summary>
    /// Строгий разбор: принимает только строку, которую даёт <see cref="object.ToString"/>, — с префиксом типа и без
    /// лишних пробелов. Обычный <c>TryParse</c> мягче: он примет и «1-2» без префикса, и другие варианты записи.
    /// </summary>
    static abstract bool TryParseExact(ReadOnlySpan<char> value, [MaybeNullWhen(false)] out TSelf result);
}
