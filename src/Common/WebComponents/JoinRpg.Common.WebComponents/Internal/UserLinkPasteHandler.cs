using Microsoft.JSInterop;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Приёмник вызовов из <c>handleListPaste</c> (<c>component-interop.js</c>) для <see cref="JoinUserLinkEditor"/>.
/// Отдельный тип, а не методы компонента: <see cref="JSInvokableAttribute"/> требует публичных методов,
/// и они попали бы в публичный API пакета.
/// </summary>
internal sealed class UserLinkPasteHandler(Func<int, IReadOnlyList<string>, Task> pasteRows, Func<Task> rejectPaste)
{
    /// <summary>Вставлен список: <paramref name="userLinks"/> встают на место строки <paramref name="row"/>.</summary>
    [JSInvokable]
    public Task PasteRows(int row, string[] userLinks) => pasteRows(row, userLinks);

    /// <summary>Вставка длиннее предела и отменена.</summary>
    [JSInvokable]
    public Task RejectPaste() => rejectPaste();
}
