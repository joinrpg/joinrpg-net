using System.Diagnostics;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Web;
using Microsoft.Extensions.Logging;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Кнопка или кнопка-ссылка: подпись и иконка (своя или из пресета <see cref="ButtonPreset"/>), вариант и размер,
/// состояние прогресса на время <see cref="OnClick"/>, подтверждение действия (<see cref="AutoConfirm"/>),
/// подсказка <see cref="Title"/>. Маленькая иконка-ссылка без рамки — <see cref="JoinIconButton"/>,
/// кнопка с меню — <see cref="JoinDropdownButton"/>.
/// </summary>
/// <remarks>
/// Режим: гибридный. Без Blazor-рантайма работают ссылка (<see cref="Href"/>) и отправка формы
/// (<see cref="Submit"/>). <see cref="OnClick"/> и <see cref="AutoConfirm"/> требуют интерактивности:
/// пока её нет (пререндер до загрузки WebAssembly, статическая страница), такая кнопка выводится неактивной.
/// </remarks>
public partial class JoinButton : IDisposable
{
    /// <summary>Текст на месте подписи, если у кнопки нет ни подписи, ни иконки.</summary>
    private const string InvalidButtonLabel = "Кнопка без подписи";

    /// <summary>
    /// Адрес ссылки. Если задан, кнопка выводится ссылкой <c>&lt;a&gt;</c>; вместе с <see cref="OnClick"/> не задаётся.
    /// Неактивная ссылка (<see cref="Disabled"/>) выводится без <c>href</c>, с <c>aria-disabled="true"</c>.
    /// Внутри <c>&lt;fieldset disabled&gt;</c> ссылка остаётся активной: браузер отключает только поля и кнопки.
    /// </summary>
    [Parameter]
    public string? Href { get; set; }

    /// <summary>Устаревшее имя <see cref="Href"/>.</summary>
    [Parameter]
    [Obsolete("Используйте Href")]
    public string? Link { get; set; }

    /// <summary>
    /// Цветовой вариант кнопки. Если не задан — вариант пресета (<see cref="Preset"/>), иначе вид по умолчанию.
    /// </summary>
    [Parameter]
    public VariationStyleEnum? Variation { get; set; }

    /// <summary>Устаревшее имя <see cref="Variation"/>.</summary>
    [Parameter]
    [Obsolete("Используйте Variation")]
    public VariationStyleEnum? Style { get; set; }

    /// <summary>Размер кнопки. Если не задан — размер окружающей <see cref="JoinButtonGroup"/>.</summary>
    [Parameter]
    public SizeStyleEnum? Size { get; set; }

    /// <summary>
    /// Размер, заданный окружающей <see cref="JoinButtonGroup"/>. Используется, если у кнопки нет своего <see cref="Size"/>.
    /// </summary>
    [CascadingParameter(Name = JoinButtonGroup.GroupSizeCascadeName)]
    public SizeStyleEnum? GroupSize { get; set; }

    /// <summary>
    /// Кнопка отправляет форму (<c>type="submit"</c>). Для ссылки (<see cref="Href"/>) не действует.
    /// Прогресс (<see cref="AutoProgress"/>) после нажатия снимает форма, а не <see cref="OnClick"/>:
    /// <list type="bullet">
    /// <item>в интерактивной <see cref="JoinEditForm"/> — при неуспешной валидации сразу, при успешной — когда
    /// <see cref="JoinEditForm.OnValidSubmit"/> (или <see cref="JoinEditForm.OnSubmit"/>) завершился, успешно или
    /// с исключением; обработчик, который уходит со страницы, оставляет прогресс через
    /// <see cref="EditContextSubmitProgressExtensions.KeepSubmitProgress"/>;</item>
    /// <item>в голом <c>EditForm</c> — при первом изменении состояния валидации после нажатия, при любом её
    /// результате: когда закончится обработчик, кнопка не знает;</item>
    /// <item>в обычной HTML-форме (и вне формы) прогресс остаётся до перехода на другую страницу.</item>
    /// </list>
    /// </summary>
    [Parameter]
    public bool Submit { get; set; }

    /// <summary>Кнопка неактивна.</summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>Подсказка при наведении. У кнопки из одной иконки — ещё и её имя для экранного диктора.</summary>
    [Parameter]
    public string? Title { get; set; }

    /// <summary>
    /// Подсказка-разметка. Если задана, выводится вместо <see cref="Title"/>; <see cref="Title"/> при этом
    /// остаётся именем кнопки из одной иконки для экранного диктора.
    /// </summary>
    [Parameter]
    public RenderFragment? TitleContent { get; set; }

    /// <summary>Подсказка неактивной кнопки (<see cref="Disabled"/>) вместо <see cref="Title"/>.</summary>
    [Parameter]
    public string? DisabledTitle { get; set; }

    /// <summary>Пресет: подпись, иконка, подпись прогресса и вариант по умолчанию.</summary>
    /// <seealso cref="ButtonPreset"/>
    [Parameter]
    public ButtonPreset Preset { get; set; } = ButtonPreset.None;

    /// <summary>Перед <see cref="OnClick"/> спросить подтверждение в диалоге.</summary>
    [Parameter]
    public bool AutoConfirm { get; set; }

    /// <summary>
    /// Вопрос в диалоге подтверждения (<see cref="AutoConfirm"/>). Если не задан, берётся <see cref="Title"/>;
    /// без обоих <see cref="AutoConfirm"/> недопустим.
    /// </summary>
    [Parameter]
    public string? AutoConfirmMessage { get; set; }

    /// <summary>
    /// Подпись кнопки. Если задан и <see cref="ChildContent"/>, на кнопке выводится он, а <see cref="Label"/>
    /// остаётся текстом: заголовком диалога подтверждения, подписью его кнопки и подписью прогресса по умолчанию.
    /// </summary>
    [Parameter]
    public string? Label { get; set; }

    /// <summary>
    /// Содержимое кнопки вместо <see cref="Label"/> и <see cref="Icon"/> — когда подпись не строка
    /// (например, дата из <see cref="JoinEventTime"/>).
    /// </summary>
    [Parameter]
    public RenderFragment? ChildContent { get; set; }

    /// <summary>Иконка в обычном и неактивном состоянии. Если не задана — иконка пресета.</summary>
    [Parameter]
    public JoinIconType? Icon { get; set; }

    /// <summary>
    /// Кнопка в состоянии прогресса. Учитывается при изменении значения: <c>true</c> с самого начала показывает
    /// кнопку в прогрессе, а прогресс, начатый нажатием, повторный рендер родителя с тем же значением не снимает.
    /// </summary>
    [Parameter]
    public bool InProgress { get; set; }

    /// <summary>
    /// По нажатию переходить в состояние прогресса на время <see cref="OnClick"/> (и диалога <see cref="AutoConfirm"/>):
    /// кнопка не нажимается повторно. Когда обработчик завершился (успешно или с исключением) или подтверждение
    /// отменили, прогресс снимается сам. Оставить прогресс — например,
    /// когда обработчик уходит со страницы, — <see cref="ButtonClickEventArgs.ExitProgressState"/> = <c>false</c>.
    /// Кнопка <see cref="Submit"/> по умолчанию прогресс после <see cref="OnClick"/> не снимает: его снимает
    /// форма (см. <see cref="Submit"/>) или переход на другую страницу. При <c>false</c> или <see cref="InProgress"/> = <c>true</c>
    /// прогрессом управляет родитель.
    /// </summary>
    [Parameter]
    public bool AutoProgress { get; set; } = true; // true — для обратной совместимости

    /// <summary>Устаревшее имя <see cref="ProgressLabel"/>.</summary>
    [Parameter]
    [Obsolete("Используйте ProgressLabel")]
    public string? ProgressText { get; set; }

    /// <summary>Подпись в состоянии прогресса. Если не задана — подпись прогресса пресета или <see cref="Label"/>.</summary>
    [Parameter]
    public string? ProgressLabel { get; set; }

    /// <summary>Иконка в состоянии прогресса.</summary>
    [Parameter]
    public JoinIconType? ProgressIcon { get; set; } = DefaultProgressIcon;

    /// <summary>Иконка прогресса по умолчанию.</summary>
    public const JoinIconType DefaultProgressIcon = JoinIconType.Progress;

    /// <summary>
    /// Нажатие на кнопку. Пока обработчик выполняется, кнопка в прогрессе (<see cref="AutoProgress"/>); после
    /// завершения прогресс снимается сам. Через <see cref="ButtonClickEventArgs"/> обработчик может оставить прогресс
    /// (<see cref="ButtonClickEventArgs.ExitProgressState"/> = <c>false</c> — если после успеха обработчик уходит со
    /// страницы или перезагружает её: <c>NavigateTo(..., forceLoad: true)</c>, <c>Refresh(forceReload: true)</c>; иначе
    /// до перехода кнопку можно нажать второй раз) или сделать кнопку неактивной. Исключение обработчика
    /// пробрасывается дальше, прогресс при этом снимается (кроме прогресса, который держит родитель через
    /// <see cref="InProgress"/>).
    /// Требует интерактивного рендера; вместе с <see cref="Href"/> не задаётся.
    /// </summary>
    [Parameter]
    public EventCallback<ButtonClickEventArgs> OnClick { get; set; }

    /// <summary>
    /// Прочие HTML-атрибуты, которые надо повесить на сам элемент кнопки или ссылки.
    /// Например, <c>form</c>, чтобы кнопка сабмитила форму, внутри которой она не лежит.
    /// Переданный <c>class</c> дописывается к собственным классам кнопки.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [CascadingParameter]
    private EditContext? CascadingEditContext { get; set; }

    /// <summary>Отправка интерактивной <see cref="JoinEditForm"/>, в которой лежит кнопка.</summary>
    [CascadingParameter]
    private JoinEditFormSubmitScope? FormSubmitScope { get; set; }

    [Inject]
    private ILogger<JoinButton> Logger { get; set; } = null!;

    private JoinMessageDialog? _confirmDialogRef;

    /// <summary>Контекст формы, на чьё <see cref="EditContext.OnValidationStateChanged"/> подписана кнопка.</summary>
    private EditContext? _subscribedEditContext;

    private bool _inProgress;
    private bool _lastInProgressParameter;

    /// <summary>Кнопка отправила голый <c>EditForm</c> и ждёт результата его валидации.</summary>
    private bool _awaitingSubmitValidation;

    private bool _disposed;

#pragma warning disable CS0618 // Устаревшие синонимы параметров учитываются, пока живы
    private string? ActualHref => Href ?? Link;

    /// <summary>Вариант, заданный параметром (без варианта пресета) — для кнопки диалога подтверждения.</summary>
    internal VariationStyleEnum? ExplicitVariation => Variation ?? Style;

    private string? ActualProgressLabel => ProgressLabel ?? ProgressText;
#pragma warning restore CS0618

    private string ButtonType => Submit ? "submit" : "button";

    private string CssClass
    {
        get
        {
            var own = StyleModifiers.Build("join-button", ActualVariation, Size, GroupSize);
            return AdditionalAttributes?.TryGetValue("class", out var extra) == true
                && extra?.ToString() is { Length: > 0 } extraClass
                ? own + " " + extraClass
                : own;
        }
    }

    private IReadOnlyDictionary<string, object>? OtherAttributes
        => AdditionalAttributes?.ContainsKey("class") == true
            ? AdditionalAttributes.Where(a => a.Key != "class").ToDictionary()
            : AdditionalAttributes;

    /// <summary>Обработчик нажатия попросил сделать кнопку неактивной (<see cref="ButtonClickEventArgs.EnterDisabledState"/>).</summary>
    private bool DisabledByClick { get; set; }

    private bool IsDisabled => Disabled || DisabledByClick;

    /// <summary>Нажатие обрабатывает Blazor, а интерактивности (ещё) нет — нажатие пропало бы.</summary>
    private bool WaitsForInteractivity => (OnClick.HasDelegate || AutoConfirm) && !RendererInfo.IsInteractive;

    private bool IsButtonDisabled => IsDisabled || WaitsForInteractivity;

    private bool PreventClick => IsDisabled || _inProgress;

    private string? ActualTitle => IsDisabled ? DisabledTitle ?? Title : Title;

    private string? ActualConfirmMessage => AutoConfirmMessage ?? Title;

    private RenderFragment LabelContent => _inProgress ? ProgressContent : NormalContent;

    /// <summary>
    /// Подпись для скринридера. Подсказка <see cref="JoinTooltip"/> скрыта, пока на кнопку не навели,
    /// а иконка помечена aria-hidden, поэтому у кнопки из одной иконки без этого нет имени.
    /// У кнопки с видимым текстом подпись — сам текст, дублировать его <see cref="Title"/> не нужно.
    /// </summary>
    private string? AriaLabel => (_inProgress ? ProgressIsIconOnly : NormalIsIconOnly) && !string.IsNullOrWhiteSpace(ActualTitle)
        ? ActualTitle
        : null;

    private RenderFragment NormalContent { get; set; } = null!;
    private RenderFragment ProgressContent { get; set; } = null!;
    private bool NormalIsIconOnly { get; set; }
    private bool ProgressIsIconOnly { get; set; }
    private VariationStyleEnum ActualVariation { get; set; }
    private string? DialogCaption { get; set; }

    private async Task OnClickHappened(MouseEventArgs e)
    {
        if (PreventClick)
        {
            return;
        }
        await DoClick(e);
    }

    private async Task DoClick(MouseEventArgs e)
    {
        if (AutoProgress)
        {
            _inProgress = true;
            if (Submit && FormSubmitScope is not null)
            {
                // Нажатие приходит раньше отправки формы: JoinEditForm заберёт кнопку и сообщит, когда обработчик
                // отправки завершится (CompleteSubmit).
                FormSubmitScope.RegisterSubmitButton(this);
                _awaitingSubmitValidation = false;
            }
            else
            {
                // Отправку голого EditForm проверит он сам; прогресс снимет EditContextValidationStateChanged.
                _awaitingSubmitValidation = Submit && CascadingEditContext is not null;
            }
        }

        var confirmed = true;
        var args = new ButtonClickEventArgs { MouseEvent = e };
        var failed = true;
        try
        {
            if (AutoConfirm)
            {
                Debug.Assert(_confirmDialogRef is not null);
                confirmed = await _confirmDialogRef.ShowBoolModalAsync();
            }
            if (confirmed)
            {
                await OnClick.InvokeAsync(args);
            }
            failed = false;
        }
        finally
        {
            if (ShouldExitProgress(args, confirmed, failed))
            {
                _inProgress = false;
                _awaitingSubmitValidation = false;
            }

            if (!failed && args.EnterDisabledState)
            {
                DisabledByClick = true;
            }

            // После исключения Blazor сам кнопку не перерисует. Удалённую кнопку перерисовывать незачем.
            if (failed && !_disposed)
            {
                StateHasChanged();
            }
        }
    }

    /// <summary>Снимать ли после нажатия прогресс (см. <see cref="ButtonClickEventArgs.ExitProgressState"/>).</summary>
    private bool ShouldExitProgress(ButtonClickEventArgs args, bool confirmed, bool failed)
    {
        if (args.ExitProgressState is true)
        {
            return true;
        }
        if (!AutoProgress)
        {
            // Прогрессом управляет родитель через InProgress.
            return false;
        }
        if (!confirmed)
        {
            return true;
        }
        if (InProgress)
        {
            // Родитель сам держит кнопку в прогрессе — снимет, когда сочтёт нужным.
            return false;
        }
        if (failed)
        {
            // Действие не выполнено, страница остаётся: кнопку можно нажать снова.
            return true;
        }
        if (args.ExitProgressState is false)
        {
            return false;
        }
        // Submit по умолчанию прогресс не снимает: его снимает форма или переход на другую страницу (#6536, #6696).
        return !Submit;
    }

    /// <summary>
    /// <see cref="JoinEditForm"/>, которую отправила эта кнопка, закончила отправку: обработчик завершился или
    /// форма не прошла валидацию. <paramref name="keepProgress"/> — обработчик уходит со страницы
    /// (<see cref="EditContextSubmitProgressExtensions.KeepSubmitProgress"/>).
    /// </summary>
    internal void CompleteSubmit(bool keepProgress)
    {
        // Удалённую кнопку перерисовывать незачем; прогресс, который держит родитель, снимает он сам.
        if (_disposed || keepProgress || InProgress || !_inProgress)
        {
            return;
        }
        _inProgress = false;
        StateHasChanged();
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (!Disabled && ActualHref is not null && OnClick.HasDelegate)
        {
            throw new InvalidOperationException($"The {nameof(OnClick)} event handler and {nameof(Href)} property can not be both set in the same time");
        }

        if (AutoConfirm && string.IsNullOrWhiteSpace(ActualConfirmMessage))
        {
            throw new InvalidOperationException($"The {nameof(AutoConfirmMessage)} is required when {nameof(AutoConfirm)} is true");
        }

        if (InProgress != _lastInProgressParameter)
        {
            _lastInProgressParameter = InProgress;
            _inProgress = InProgress;
        }

        var presetContent = ButtonPresets.All[Preset];
        NormalContent = ChildContent ?? FormatLabelLogged(Label, presetContent.Normal.Label, Icon, presetContent.Normal.Icon, "Normal");
        ProgressContent = FormatLabelLogged(ActualProgressLabel, presetContent.Progress.Label ?? Label, ProgressIcon, presetContent.Progress.Icon, "Progress");
        NormalIsIconOnly = ChildContent is null && string.IsNullOrEmpty(ResolveLabel(Label, presetContent.Normal.Label));
        ProgressIsIconOnly = string.IsNullOrEmpty(ResolveLabel(ActualProgressLabel, presetContent.Progress.Label ?? Label));
        ActualVariation = ExplicitVariation ?? presetContent.Style;
        DialogCaption = Label?.Trim() ?? presetContent.Normal.Label ?? "Подтверждение";

        SubscribeTo(CascadingEditContext);
    }

    private void SubscribeTo(EditContext? editContext)
    {
        if (ReferenceEquals(editContext, _subscribedEditContext))
        {
            return;
        }
        if (_subscribedEditContext is not null)
        {
            _subscribedEditContext.OnValidationStateChanged -= EditContextValidationStateChanged;
            _subscribedEditContext.OnFieldChanged -= EditContextFieldChanged;
        }
        _subscribedEditContext = editContext;
        if (editContext is not null)
        {
            editContext.OnValidationStateChanged += EditContextValidationStateChanged;
            editContext.OnFieldChanged += EditContextFieldChanged;
        }
    }

    /// <summary>
    /// Валидация формы, отправленной этой кнопкой, закончилась — снимаем прогресс, начатый нажатием.
    /// Прогресс прочих кнопок формы (и этой, если она формы не отправляла) управляется их <see cref="OnClick"/>:
    /// изменение поля во время долгого обработчика не должно снова делать кнопку доступной.
    /// </summary>
    private void EditContextValidationStateChanged(object? sender, ValidationStateChangedEventArgs e)
    {
        if (!_awaitingSubmitValidation)
        {
            return;
        }
        _awaitingSubmitValidation = false;
        if (_inProgress)
        {
            _inProgress = false;
            _ = InvokeAsync(StateHasChanged);
        }
    }

    /// <summary>
    /// Кнопка нажата в <see cref="JoinEditForm"/>, но форма не отправилась (не пустила нативная проверка браузера),
    /// а поле уже изменили — прогресс снимаем, как в голом <c>EditForm</c> его сняла бы валидация.
    /// </summary>
    private void EditContextFieldChanged(object? sender, FieldChangedEventArgs e)
    {
        if (FormSubmitScope?.CancelPendingSubmit(this) == true)
        {
            _ = InvokeAsync(() => CompleteSubmit(keepProgress: false));
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        _disposed = true;
        SubscribeTo(null);
        GC.SuppressFinalize(this);
    }

    internal static RenderFragment FormatLabel(string? customLabel, string? defaultLabel, JoinIconType? customIcon, JoinIconType? defaultIcon)
        => FormatLabel(ResolveLabel(customLabel, defaultLabel), customIcon ?? defaultIcon);

    private static string? ResolveLabel(string? customLabel, string? defaultLabel) => customLabel?.Trim() ?? defaultLabel;

    private RenderFragment FormatLabelLogged(string? customLabel, string? defaultLabel, JoinIconType? customIcon, JoinIconType? defaultIcon, string state)
    {
        var label = ResolveLabel(customLabel, defaultLabel);
        var icon = customIcon ?? defaultIcon;
        if (string.IsNullOrEmpty(label) && icon is null)
        {
            Logger.LogWarning(
                "JoinButton preset {Preset} ({State}) has neither label nor icon (Label={Label}, Icon={Icon}); rendering placeholder",
                Preset, state, Label, Icon);
        }
        return FormatLabel(label, icon);
    }
}
