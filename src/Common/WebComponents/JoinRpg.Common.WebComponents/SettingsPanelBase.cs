using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Основа простой формы изменения настроек: загрузка модели, валидация и сохранение с показом серверной ошибки.
/// Наследник даёт разметку (EditForm с EditContext="@editContext" и OnSubmit="HandleSubmit") и способ загрузить/сохранить модель.
/// Серверная ошибка относится к модели целиком: её показывает <c>&lt;JoinValidationSummary Model="Model" /&gt;</c>,
/// а ошибки полей — JoinFormRowFor под самим полем, без дубля в сводке.
/// Модель загружается один раз, при инициализации, и параметром не передаётся: смена параметров наследника
/// (например, игры) её не перезагружает.
/// </summary>
public abstract class SettingsPanelBase<TModel> : ComponentBase, IDisposable
    where TModel : class
{
    /// <summary>
    /// Редактируемая модель — результат <see cref="LoadModel"/>; до окончания загрузки <c>null</c>.
    /// Форма правит её на месте, и она же уходит в <see cref="SaveModel"/>.
    /// </summary>
    protected TModel Model { get; private set; } = null!;

    /// <summary>Контекст формы над <see cref="Model"/>; до окончания загрузки <c>null</c>. Передаётся в EditForm наследника.</summary>
    protected EditContext? editContext;

    /// <summary>Последнее сохранение прошло успешно; сбрасывается при правке любого поля.</summary>
    protected bool success;

    /// <summary>Форма не проходит проверку — кнопку сохранения надо сделать неактивной.</summary>
    protected bool formInvalid = true;

    private ValidationMessageStore? messageStore;

    /// <summary>Загружает модель для редактирования. Вызывается один раз, при инициализации.</summary>
    protected abstract Task<TModel> LoadModel();

    /// <summary>
    /// Сохраняет модель. <see cref="ServerProblemException"/> показывается пользователю своим текстом,
    /// любое другое исключение — общим сообщением об ошибке.
    /// </summary>
    protected abstract Task SaveModel(TModel model);

    /// <inheritdoc />
    protected override async Task OnInitializedAsync()
    {
        Model = await LoadModel();
        editContext = new(Model);
        editContext.OnFieldChanged += HandleFieldChanged;
        messageStore = new(editContext);
        formInvalid = !await editContext.ValidateAsync();
    }

    private void HandleFieldChanged(object? sender, FieldChangedEventArgs e)
    {
        success = false;
        // Серверная ошибка относится к прошлой попытке сохранения, иначе она навсегда блокирует кнопку
        messageStore?.Clear();
        // Обработчик события синхронный: асинхронную проверку запускаем через диспетчер рендерера,
        // а её исключение отдаём ErrorBoundary, а не роняем рендерер из async void
        _ = InvokeAsync(RevalidateAfterFieldChange);
    }

    private async Task RevalidateAfterFieldChange()
    {
        if (editContext is null)
        {
            return;
        }
        try
        {
            formInvalid = !await editContext.ValidateAsync();
            StateHasChanged();
        }
        catch (Exception exception)
        {
            await DispatchExceptionAsync(exception);
        }
    }

    /// <summary>
    /// Обработчик OnSubmit, а не OnValidSubmit: EditForm валидирует до вызова обработчика,
    /// и оставшаяся серверная ошибка помешала бы повторной отправке.
    /// </summary>
    protected async Task HandleSubmit()
    {
        if (editContext is null)
        {
            return;
        }
        messageStore?.Clear();
        formInvalid = !await editContext.ValidateAsync();
        if (formInvalid)
        {
            return;
        }
        try
        {
            await SaveModel(Model);
            success = true;
        }
        catch (ServerProblemException exception)
        {
            success = false;
            messageStore?.Add(new FieldIdentifier(Model, string.Empty), exception.Message);
        }
        catch
        {
            success = false;
            messageStore?.Add(new FieldIdentifier(Model, string.Empty), "Неизвестная серверная ошибка при сохранении");
        }
        editContext.NotifyValidationStateChanged();
    }

    /// <summary>Отписывается от событий формы.</summary>
    public void Dispose()
    {
        if (editContext is not null)
        {
            editContext.OnFieldChanged -= HandleFieldChanged;
        }
    }
}
