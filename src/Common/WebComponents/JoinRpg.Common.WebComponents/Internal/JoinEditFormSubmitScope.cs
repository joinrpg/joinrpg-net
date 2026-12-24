using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Отправка интерактивной <see cref="JoinEditForm"/>: каскадируется формой и связывает кнопку
/// <see cref="JoinButton.Submit"/>, которая отправила форму, с обработчиком отправки. Кнопка регистрируется
/// по нажатию (оно приходит раньше события submit формы), форма забирает её перед обработчиком и, когда
/// обработчик завершился (успешно или с исключением), сообщает ей об этом — кнопка снимает прогресс,
/// если обработчик не попросил его оставить (<see cref="EditContextSubmitProgressExtensions.KeepSubmitProgress"/>).
/// </summary>
/// <remarks>
/// Пока обработчик выполняется, повторная отправка формы (нажатие на кнопку в прогрессе, Enter в поле)
/// игнорируется: кнопка в прогрессе не блокирует нативную отправку формы. После <c>KeepSubmitProgress</c>
/// форма остаётся заблокированной до ухода со страницы.
/// </remarks>
internal sealed class JoinEditFormSubmitScope
{
    /// <summary>Ключ пометки текущей отправки в <see cref="EditContext.Properties"/>.</summary>
    private static readonly object SubmissionKey = new();

    private JoinButton? pendingButton;

    /// <summary>Идёт обработчик отправки, или обработчик попросил оставить прогресс — новые отправки игнорируются.</summary>
    internal bool IsLocked { get; private set; }

    /// <summary>
    /// Кнопка <see cref="JoinButton.Submit"/> нажата и сейчас отправит форму. Если отправки от прошлой нажатой
    /// кнопки так и не было (её не пустила нативная проверка браузера), та кнопка выходит из прогресса.
    /// </summary>
    internal void RegisterSubmitButton(JoinButton button)
    {
        var previous = pendingButton;
        pendingButton = button;
        if (previous is not null && !ReferenceEquals(previous, button))
        {
            previous.CompleteSubmit(keepProgress: false);
        }
    }

    /// <summary>
    /// Кнопка нажата, но форма так и не отправилась, а поле уже изменили (например, браузер не пустил отправку
    /// нативной проверкой) — кнопка больше не ждёт отправки. <c>true</c>, если кнопка её ждала.
    /// </summary>
    internal bool CancelPendingSubmit(JoinButton button)
    {
        if (!ReferenceEquals(pendingButton, button))
        {
            return false;
        }
        pendingButton = null;
        return true;
    }

    /// <summary>Выполнить обработчик отправки и сообщить кнопке, отправившей форму, что он завершился.</summary>
    internal async Task RunAsync(EditContext editContext, Func<Task> handler)
    {
        var button = TakePendingButton();
        if (IsLocked)
        {
            // Предыдущая отправка ещё обрабатывается или страница уже уходит — эту не выполняем.
            button?.CompleteSubmit(keepProgress: false);
            return;
        }

        IsLocked = true;
        var submission = new Submission();
        editContext.Properties[SubmissionKey] = submission;
        var keepProgress = false;
        try
        {
            await handler();
            keepProgress = submission.KeepProgress;
        }
        finally
        {
            _ = editContext.Properties.Remove(SubmissionKey);
            IsLocked = keepProgress;
            button?.CompleteSubmit(keepProgress);
        }
    }

    /// <summary>Форма не прошла валидацию: обработчика не будет, кнопка снимает прогресс сразу.</summary>
    internal void RejectPendingSubmit() => TakePendingButton()?.CompleteSubmit(keepProgress: false);

    /// <summary>Пометить текущую отправку формы контекста <paramref name="editContext"/>: прогресс оставить.</summary>
    internal static void KeepProgress(EditContext editContext)
    {
        if (editContext.Properties.TryGetValue(SubmissionKey, out var value) && value is Submission submission)
        {
            submission.KeepProgress = true;
        }
    }

    private JoinButton? TakePendingButton()
    {
        var button = pendingButton;
        pendingButton = null;
        return button;
    }

    private sealed class Submission
    {
        public bool KeepProgress { get; set; }
    }
}
