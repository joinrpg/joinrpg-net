using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Модальное окно с формой: <see cref="JoinEditForm"/> над моделью <typeparamref name="TViewModel"/> с валидацией
/// по атрибутам DataAnnotations и кнопками «отправить» (<see cref="SubmitButtonPreset"/>) и «Отменить».
/// Кнопка отправки неактивна, пока модель не проходит валидацию. Отличие от <see cref="JoinDialog"/> с формой,
/// собранной вручную: <c>EditContext</c>, валидатор, блокировка отправки и сброс сообщений между показами
/// уже настроены, а <see cref="ShowModalAsync"/> возвращает заполненную модель.
/// </summary>
/// <remarks>
/// Режим: интерактивный. Окно открывает <see cref="ShowModalAsync"/>, без интерактивности он бросает
/// <see cref="InvalidOperationException"/>. До загрузки WebAssembly поля формы заблокированы
/// <c>&lt;fieldset disabled&gt;</c> внутри <see cref="JoinEditForm"/>, а кнопка отправки неактивна; окно с
/// <c>id</c> можно открыть разметкой, как <see cref="JoinDialog"/>, но заполнить форму до загрузки не получится.
/// </remarks>
/// <typeparam name="TViewModel">Модель формы.</typeparam>
public partial class JoinFormDialog<TViewModel> : IDisposable
    where TViewModel : class
{
    /// <summary>
    /// Заголовок окна. Если не задан — окно без заголовка.
    /// </summary>
    [Parameter]
    public string? Caption { get; set; }

    /// <summary>
    /// Имя формы (<see cref="JoinEditForm.FormName"/>): префикс имён полей, чтобы браузерное автозаполнение
    /// не принимало служебные поля за персональные данные.
    /// </summary>
    [Parameter, EditorRequired]
    public string FormName { get; set; } = null!;

    /// <summary>
    /// Пресет кнопки отправки: подпись и иконка («Сохранить», «Создать» и т. п.).
    /// </summary>
    [Parameter, EditorRequired]
    public ButtonPreset SubmitButtonPreset { get; set; }

    /// <summary>
    /// Модель формы. Поля в <see cref="ChildContent"/> привязываются к ней; её же возвращает
    /// <see cref="ShowModalAsync"/>. Новая модель — новый <see cref="EditContext"/> и сброс сообщений валидации.
    /// </summary>
    [Parameter, EditorRequired]
    public TViewModel Model { get; set; } = null!;

    /// <summary>
    /// Ширина окна (CSS-значение). По умолчанию <c>700px</c>.
    /// </summary>
    [Parameter]
    public string? Width { get; set; } = "700px";

    /// <summary>
    /// Максимальная ширина окна (CSS-значение). По умолчанию <c>80%</c>.
    /// </summary>
    [Parameter]
    public string? MaxWidth { get; set; } = "80%";

    /// <summary>
    /// Максимальная высота окна (CSS-значение). Если не задана — по содержимому.
    /// </summary>
    [Parameter]
    public string? MaxHeight { get; set; }

    /// <summary>
    /// Высота окна (CSS-значение). Если не задана — по содержимому.
    /// </summary>
    [Parameter]
    public string? Height { get; set; }

    /// <summary>
    /// Поля формы.
    /// </summary>
    [Parameter, EditorRequired]
    public RenderFragment ChildContent { get; set; } = null!;

    /// <summary>
    /// Прочие атрибуты — на <c>&lt;dialog&gt;</c> (через <see cref="JoinDialog.AdditionalAttributes"/>);
    /// <c>class</c> дописывается к <c>join-form-dialog</c>. Параметры <see cref="JoinDialog"/> так не передаются —
    /// <see cref="InvalidOperationException"/>: кнопки и их блокировку задаёт сам компонент.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private JoinDialog dialogRef = default!;
    private EditContext? editContext;
    private bool contextIsStale;
    private bool formInvalid;

    private IReadOnlyCollection<DialogButton> buttons = null!;
    private Dictionary<string, object> attributes = null!;

    /// <summary>
    /// Открывает окно и ждёт, пока его закроют.
    /// </summary>
    /// <returns>
    /// <see cref="Model"/> — форму отправили; <c>null</c> — нажали «Отменить» или закрыли окно без кнопки
    /// (крестик, Esc).
    /// </returns>
    /// <exception cref="InvalidOperationException">Компонент отрисован без интерактивности.</exception>
    public async Task<TViewModel?> ShowModalAsync()
    {
        var result = await dialogRef.ShowBoolModalAsync();
        // Следующий показ начнётся с чистого EditContext (без сообщений прошлого раза). Обнулять
        // его прямо здесь нельзя: закрытие диалога перерисовывает JoinDialog, тот рисует наше
        // содержимое, и EditForm получил бы null — падение рендера.
        contextIsStale = true;
        if (result)
        {
            return Model;
        }
        return null;
    }

    private void HandleFieldChanged(object? sender, FieldChangedEventArgs e)
    {
        formInvalid = !IsModelValid();
        StateHasChanged();
    }

    // Валидность считаем по самой модели, а не через editContext.Validate(): тот показал бы
    // ошибки сразу у всех полей, включая ещё не тронутые. Сообщения у полей выводит
    // DataAnnotationsValidator по мере их изменения.
    private bool IsModelValid()
        => Validator.TryValidateObject(
            Model,
            new ValidationContext(Model),
            validationResults: null,
            validateAllProperties: true);

    /// <inheritdoc />
    protected override Task OnParametersSetAsync()
    {
        buttons = [new DialogButton(SubmitButtonPreset), new DialogButton(ButtonPreset.Cancel, cancel: true)];
        attributes = DialogWrapperAttributes.Build(AdditionalAttributes, "join-form-dialog", "JoinFormDialog");
        // Новый EditContext заставляет EditForm пересоздать всё содержимое: поле, в которое
        // сейчас вводят, теряет фокус. Поэтому пересоздаём только при смене модели.
        if (editContext is null || contextIsStale || !ReferenceEquals(editContext.Model, Model))
        {
            contextIsStale = false;
            Unsubscribe();
            editContext = new(Model);
            editContext.OnFieldChanged += HandleFieldChanged;
        }
        // Пересчитываем на каждую перерисовку родителя: EditContext узнаёт не обо всех изменениях
        // модели — поле без ValueExpression (Value + ValueChanged) и правка модели кодом родителя
        // NotifyFieldChanged не вызывают, а перерисовку родителя @bind и обработчики вызывают всегда
        formInvalid = !IsModelValid();
        return base.OnParametersSetAsync();
    }

    private void Unsubscribe()
    {
        if (editContext is not null)
        {
            editContext.OnFieldChanged -= HandleFieldChanged;
        }
    }

    /// <summary>
    /// Отписывается от <see cref="EditContext.OnFieldChanged"/>: <see cref="EditContext"/> мог пережить окно.
    /// </summary>
    public void Dispose()
    {
        Unsubscribe();
        GC.SuppressFinalize(this);
    }
}
