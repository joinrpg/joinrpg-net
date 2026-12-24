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
    private bool locked;

    /// <summary>Кнопка <see cref="JoinButton.Submit"/> нажата и сейчас отправит форму.</summary>
    internal void RegisterSubmitButton(JoinButton button) => pendingButton = button;

    /// <summary>Выполнить обработчик отправки и сообщить кнопке, отправившей форму, что он завершился.</summary>
    internal async Task RunAsync(EditContext editContext, Func<Task> handler)
    {
        var button = TakePendingButton();
        if (locked)
        {
            // Предыдущая отправка ещё обрабатывается или страница уже уходит — эту не выполняем.
            button?.CompleteSubmit(keepProgress: false);
            return;
        }

        locked = true;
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
            locked = keepProgress;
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
