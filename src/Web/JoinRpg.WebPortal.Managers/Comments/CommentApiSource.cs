namespace JoinRpg.WebPortal.Managers.Comments;

/// <summary>Откуда отправлен комментарий. От этого зависит пометка, которую сервер допишет к тексту.</summary>
public enum CommentApiSource
{
    /// <summary>Инструмент MCP: текст отправила модель. Пометка — <see cref="CommentApiMarks.Mcp"/>.</summary>
    Mcp,

    /// <summary>Внешняя система через x-game-api. Пометка — <see cref="CommentApiMarks.XGameApi"/>.</summary>
    XGameApi,
}

/// <summary>
/// Пометки, по которым читатель видит, что комментарий не набран мастером на сайте (ADR012 §6).
/// Константы — чтобы описания инструментов не разошлись с тем, что дописывается на самом деле.
/// </summary>
public static class CommentApiMarks
{
    public const string Mcp = "Написано с помощью ИИ";

    public const string XGameApi = "Отправлено через API";
}
