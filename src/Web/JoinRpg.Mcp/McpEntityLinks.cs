namespace JoinRpg.Mcp;

/// <summary>Ссылки на объект в ответе <c>get_links</c> (ADR036 §7). Все абсолютные.</summary>
public sealed class McpEntityLinks
{
    /// <summary>Id ровно в том виде, в котором он пришёл; строка, потому что типы в списке разные.</summary>
    public required string Id { get; init; }

    public required string Url { get; init; }

    /// <summary>Заполнено, только если страница правки отдельная от <see cref="Url"/>.</summary>
    public string? EditUrl { get; init; }

    /// <summary>Заполнено у любого поля: есть ли у него варианты, по id не узнать.</summary>
    public string? CreateVariantUrl { get; init; }
}
