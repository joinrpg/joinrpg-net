namespace JoinRpg.Markdown;

/// <summary>
/// Директива в тексте: <paramref name="Match"/> — вместе с <c>%</c> (как его получает
/// <see cref="ILinkRenderer.Render"/>), <paramref name="Index"/> — номер сущности.
/// </summary>
public record EntityLink(string Match, int Index);
