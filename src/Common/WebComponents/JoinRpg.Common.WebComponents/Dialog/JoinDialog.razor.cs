using System.Diagnostics;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Модальное окно на нативном <c>&lt;dialog&gt;</c>: заголовок (<see cref="Caption"/> или
/// <see cref="CaptionContent"/>), крестик закрытия, содержимое и футер — кнопки <see cref="Buttons"/>
/// или своя разметка <see cref="FooterContent"/>.
/// Соседи: <see cref="JoinMessageDialog"/> — готовое сообщение с иконкой и стандартными кнопками по виду,
/// <c>JoinFormDialog</c> — окно с формой <see cref="JoinEditForm"/> и валидацией; оба построены на этом компоненте.
/// </summary>
/// <remarks>
/// <para>
/// Режим: гибридный. На статической странице окно открывает элемент с атрибутом
/// <c>data-join-dialog-open="&lt;id окна&gt;"</c> — например,
/// <c>&lt;JoinButton Label="…" AutoProgress="false" data-join-dialog-open="payment-type" /&gt;</c>
/// (<c>AutoProgress="false"</c> — иначе в интерактивном острове кнопка без <c>OnClick</c> останется в прогрессе),
/// а id окна передаётся атрибутом <c>id</c>. Закрывают окно крестик, кнопка отмены из <see cref="Buttons"/>,
/// любой элемент с атрибутом <c>data-join-dialog-close</c>, Esc и <c>&lt;form method="dialog"&gt;</c>. Это делает
/// <c>JoinRpg.Common.WebComponents.lib.module.js</c>. Форму со статическим рендером кладут в
/// <see cref="ChildContent"/>, а её кнопки — в <see cref="FooterContent"/> (или в саму форму).
/// В пререндеренном острове так тоже можно открыть окно до загрузки WebAssembly, но при старте рантайма
/// остров перерисуется и открытое окно закроется.
/// </para>
/// <para>
/// В интерактивном режиме поверх этого работают <see cref="ShowModal"/>, <see cref="ShowModalAsync"/>,
/// <see cref="ShowBoolModalAsync"/>, <see cref="Close"/> и <see cref="OnClose"/>. Кнопки
/// <see cref="Buttons"/>, кроме отмены, без интерактивности неактивны, как у <see cref="JoinButton"/> с <c>OnClick</c>.
/// </para>
/// </remarks>
public partial class JoinDialog
{
    /// <summary>
    /// Показывать ли крестик закрытия в правом верхнем углу. По умолчанию — показывать.
    /// </summary>
    [Parameter]
    public bool ShowCloseButton { get; set; } = true;

    /// <summary>
    /// Подпись крестика закрытия для экранного диктора. По умолчанию — «Закрыть».
    /// </summary>
    [Parameter]
    public string CloseLabel { get; set; } = "Закрыть";

    /// <summary>
    /// Заголовок окна строкой. Если задан и <see cref="CaptionContent"/>, в шапке выводится разметка,
    /// а эта строка становится доступным именем окна (<c>aria-label</c>).
    /// </summary>
    [Parameter]
    public string? Caption { get; set; }

    /// <summary>
    /// Заголовок окна разметкой. Выводится вместо <see cref="Caption"/>; см. там, как они работают вместе.
    /// </summary>
    [Parameter]
    public RenderFragment? CaptionContent { get; set; }

    /// <summary>
    /// Уровень заголовка окна (<c>h1</c>–<c>h6</c>). По умолчанию 2.
    /// </summary>
    [Parameter]
    public int HeadingLevel { get; set; } = 2;

    /// <summary>
    /// Содержимое окна.
    /// </summary>
    [Parameter, EditorRequired]
    public RenderFragment ChildContent { get; set; } = null!;

    /// <summary>
    /// Кнопки футера. Нажатие закрывает окно, а имя кнопки (<see cref="DialogButton.Name"/>) становится
    /// результатом <see cref="ShowModalAsync"/>. Готовые наборы — <see cref="DialogButtons"/>.
    /// </summary>
    [Parameter]
    public IReadOnlyCollection<DialogButton>? Buttons { get; set; }

    /// <summary>
    /// Своя разметка футера. Выводится вместо <see cref="Buttons"/> — например, когда кнопки не должны
    /// закрывать окно сразу или окно открывается без интерактивности.
    /// </summary>
    [Parameter]
    public RenderFragment? FooterContent { get; set; }

    /// <summary>Ширина окна — CSS-длина (<c>600px</c>, <c>50%</c>, <c>40rem</c>).</summary>
    [Parameter]
    public string? Width { get; set; }

    /// <summary>Минимальная ширина окна — CSS-длина.</summary>
    [Parameter]
    public string? MinWidth { get; set; }

    /// <summary>Максимальная ширина окна — CSS-длина.</summary>
    [Parameter]
    public string? MaxWidth { get; set; }

    /// <summary>Высота окна — CSS-длина.</summary>
    [Parameter]
    public string? Height { get; set; }

    /// <summary>Минимальная высота окна — CSS-длина.</summary>
    [Parameter]
    public string? MinHeight { get; set; }

    /// <summary>Максимальная высота окна — CSS-длина.</summary>
    [Parameter]
    public string? MaxHeight { get; set; }

    /// <summary>
    /// Вызывается, когда окно закрылось — кнопкой, крестиком, Esc или методом <see cref="Close"/>.
    /// <see cref="ShowModalAsync"/> завершается после этого обработчика.
    /// </summary>
    [Parameter]
    public EventCallback<DialogCloseEventArgs> OnClose { get; set; }

    /// <summary>
    /// <c>true</c> отключает все кнопки <see cref="Buttons"/>, кроме кнопки отмены. Например, пока форма
    /// в окне не проходит валидацию.
    /// </summary>
    [Parameter]
    public bool DisableSubmit { get; set; }

    /// <summary>Устаревшее имя <see cref="DisableSubmit"/> с опечаткой.</summary>
    [Parameter]
    [Obsolete("Используйте DisableSubmit. Будет удалён в следующем выпуске.")]
    public bool DisableSumbit { get; set; }

    /// <summary>
    /// Прочие атрибуты — выводятся на <c>&lt;dialog&gt;</c>. <c>id</c> нужен, чтобы открывать окно
    /// без интерактивности (<c>data-join-dialog-open</c>); <c>class</c> дописывается к собственному классу,
    /// <c>style</c> — к размерам из параметров.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private Task<IJSObjectReference>? _moduleTask;
    private ElementReference _dialogRef;

    private Dictionary<string, object> _attributes = [];

    /// <summary>Связь заголовка с окном — внутри компонента, поэтому id можно сгенерировать (стандарт 21).</summary>
    private readonly string _captionId = "join-dialog-caption-" + Guid.NewGuid().ToString("N");
    private RenderFragment? _captionContent;

    private bool _hasHeader;
    private bool _hasFooter;
    private IReadOnlyCollection<DialogButton>? _buttonsL;
    private IReadOnlyCollection<DialogButton>? _buttonsR;
    private IReadOnlyCollection<DialogButton>? _buttonsM;
    private DialogButton? _cancelButton;

    private DialogButton? _closingButton;
    private bool _focusInvalidPending;
    private TaskCompletionSource<string>? _resultTaskSource;

#pragma warning disable CS0618 // Устаревший синоним параметра учитывается, пока жив
    private bool ActualDisableSubmit => DisableSubmit || DisableSumbit;
#pragma warning restore CS0618

    /// <summary>
    /// Открывает окно. Если окно уже открыто этим методом, ничего не делает.
    /// </summary>
    /// <exception cref="InvalidOperationException">Компонент отрисован без интерактивности — открыть окно
    /// из кода нельзя, нужна кнопка с <c>data-join-dialog-open</c>.</exception>
    public void ShowModal()
    {
        if (!RendererInfo.IsInteractive)
        {
            throw new InvalidOperationException(
                "Без интерактивности окно открывается кнопкой с атрибутом data-join-dialog-open, а не из кода");
        }

        if (_resultTaskSource is not null)
        {
            return;
        }

        _closingButton = null;
        _resultTaskSource = new TaskCompletionSource<string>();
        _ = InvokeModuleAsync("showModal");
    }

    /// <summary>
    /// Открывает окно и ждёт, пока его закроют.
    /// </summary>
    /// <returns>
    /// <para>Задача завершается, когда окно закрыто и обработчик <see cref="OnClose"/> отработал. Результат:</para>
    /// <list type="bullet">
    /// <item><b>нажата кнопка</b> — её <see cref="DialogButton.Name"/>;</item>
    /// <item><b>крестик, Esc или <see cref="Close"/></b> — имя кнопки отмены, если она есть, иначе <c>Cancel</c>.</item>
    /// </list>
    /// </returns>
    /// <exception cref="InvalidOperationException">Компонент отрисован без интерактивности.</exception>
    /// <seealso cref="DialogButton"/>
    /// <seealso cref="Buttons"/>
    public Task<string> ShowModalAsync()
    {
        if (_resultTaskSource is null)
        {
            ShowModal();
            Debug.Assert(_resultTaskSource is not null);
        }

        return _resultTaskSource.Task;
    }

    /// <summary>
    /// Открывает окно с двумя кнопками и возвращает выбор пользователя.
    /// </summary>
    /// <returns>
    /// <c>false</c> — нажата кнопка отмены или окно закрыто без кнопки (крестик, Esc, <see cref="Close"/>);
    /// <c>true</c> — нажата другая кнопка. Кнопка отмены — помеченная <see cref="DialogButton.Cancel"/>,
    /// иначе первая с пресетом <see cref="ButtonPreset.Cancel"/> или <see cref="ButtonPreset.No"/>.
    /// </returns>
    /// <exception cref="InvalidOperationException">Кнопок не две, нет кнопки отмены или компонент отрисован без интерактивности.</exception>
    public async Task<bool> ShowBoolModalAsync()
    {
        if (Buttons?.Count != 2)
        {
            throw new InvalidOperationException("Только для диалога с двумя кнопками");
        }
        if (_cancelButton is null)
        {
            throw new InvalidOperationException("Нужна кнопка отмены: с пресетом Cancel или No либо с cancel: true");
        }
        var result = await ShowModalAsync();

        // Сравниваем с тем же, что подставил DialogCloseHandler при закрытии без кнопки:
        // Buttons могли смениться, пока окно было открыто
        return result != (_cancelButton?.Name ?? nameof(ButtonPreset.Cancel));
    }

    /// <summary>
    /// Закрывает окно так же, как крестик: результат <see cref="ShowModalAsync"/> — кнопка отмены.
    /// </summary>
    public void Close()
    {
        // У закрытого окна close() ничего не делает и события close не шлёт — проверять состояние не нужно
        _ = InvokeModuleAsync("closeModal");
    }

    /// <summary>
    /// JS-модуль грузится лениво и один раз. Раньше он грузился в <see cref="OnAfterRenderAsync"/>
    /// диалога, и открыть диалог из <c>OnAfterRenderAsync</c> родителя было нельзя: родитель
    /// получает его раньше дочернего компонента, модуля ещё нет.
    /// Путь начинается с <c>./</c> — Blazor считает его от базового адреса страницы, и он работает при <c>PathBase</c>.
    /// </summary>
    private async Task<IJSObjectReference?> GetModuleAsync()
    {
        try
        {
            _moduleTask ??= Js.InvokeAsync<IJSObjectReference>("import", "./_content/JoinRpg.Common.WebComponents/component-interop.js").AsTask();
            return await _moduleTask;
        }
        catch (JSDisconnectedException)
        {
            // Circuit уже закрыт — модуль не нужен.
            return null;
        }
    }

    private async Task InvokeModuleAsync(string identifier)
    {
        try
        {
            var module = await GetModuleAsync();
            if (module is not null)
            {
                await module.InvokeVoidAsync(identifier, _dialogRef);
            }
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error while calling dialog JS function {Identifier}", identifier);
        }
    }

    /// <summary>
    /// Есть ли в окне поле, ввод которого не понял сам браузер («20 шт» в числовом поле). Значение такого поля
    /// для кода — пустая строка, и модель считает его незаполненным; об ошибке сообщает браузер.
    /// </summary>
    private async Task<bool> ReportBadInputAsync()
    {
        try
        {
            var module = await GetModuleAsync();
            return module is not null && await module.InvokeAsync<bool>("reportBadInput", _dialogRef);
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error while calling dialog JS function {Identifier}", "reportBadInput");
            return false;
        }
    }

    private void CloseButtonClickHandler() => Close();

    private EventCallback<ButtonClickEventArgs> ButtonClickCallback(DialogButton db)
    {
        // Кнопку отмены без интерактивности закрывает lib.module.js (data-join-dialog-close);
        // с обработчиком JoinButton вывел бы её неактивной до загрузки WebAssembly.
        if (db == _cancelButton && !RendererInfo.IsInteractive)
        {
            return default;
        }
        return EventCallback.Factory.Create<ButtonClickEventArgs>(this, () => DialogButtonClickHandler(db));
    }

    private async Task DialogButtonClickHandler(DialogButton db)
    {
        if (db.CanClose is { } canClose)
        {
            if (!canClose())
            {
                // Фокус ставим после рендера: aria-invalid у полей появится только в нём
                _focusInvalidPending = true;
                return;
            }
            if (await ReportBadInputAsync())
            {
                return;
            }
        }
        _closingButton = db;
        Close();
    }

    // Кнопка отмены — та же, что возвращается при закрытии без кнопки: явная Cancel или первая с пресетом Cancel/No
    private bool CalculateButtonDisabled(DialogButton db) => db.Disabled || (db != _cancelButton && ActualDisableSubmit);

    private async Task DialogCloseHandler()
    {
        // Состояние сессии окна забираем и сбрасываем до await: обработчик OnClose может снова открыть окно
        // (ShowModal/ShowModalAsync), и новая сессия не должна ни ждать окончания старой, ни получить её результат.
        // Окно могли открыть и без ShowModal — кнопкой с data-join-dialog-open; тогда результата никто не ждёт.
        var button = _closingButton ?? _cancelButton;
        var resultTaskSource = _resultTaskSource;
        _resultTaskSource = null;
        _closingButton = null;

        try
        {
            await OnClose.InvokeAsync(new DialogCloseEventArgs { ButtonName = button?.Name });
        }
        catch (Exception ex)
        {
            Logger.LogError(ex, "Error while handling dialog close event");
        }

        resultTaskSource?.SetResult(button?.Name ?? nameof(ButtonPreset.Cancel));
    }

    private IEnumerable<string> GetStyles()
    {
        if (!string.IsNullOrWhiteSpace(Width))
        {
            yield return $"width: {Width}";
        }
        if (!string.IsNullOrWhiteSpace(MinWidth))
        {
            yield return $"min-width: {MinWidth}";
        }
        if (!string.IsNullOrWhiteSpace(MaxWidth))
        {
            yield return $"max-width: {MaxWidth}";
        }
        if (!string.IsNullOrWhiteSpace(Height))
        {
            yield return $"height: {Height}";
        }
        if (!string.IsNullOrWhiteSpace(MinHeight))
        {
            yield return $"min-height: {MinHeight}";
        }
        if (!string.IsNullOrWhiteSpace(MaxHeight))
        {
            yield return $"max-height: {MaxHeight}";
        }
    }

    private Dictionary<string, object> BuildAttributes()
    {
        var attributes = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        string? extraClass = null;
        string? extraStyle = null;
        foreach (var (name, value) in AdditionalAttributes ?? new Dictionary<string, object>())
        {
            if (string.Equals(name, "class", StringComparison.OrdinalIgnoreCase))
            {
                extraClass = value?.ToString();
            }
            else if (string.Equals(name, "style", StringComparison.OrdinalIgnoreCase))
            {
                extraStyle = value?.ToString();
            }
            else
            {
                attributes[name] = value;
            }
        }

        attributes["class"] = string.IsNullOrWhiteSpace(extraClass) ? "join-dialog" : "join-dialog " + extraClass;

        var style = string.Join("; ", GetStyles().Append(extraStyle).Where(s => !string.IsNullOrWhiteSpace(s)));
        if (style.Length > 0)
        {
            attributes["style"] = style;
        }

        // Доступное имя окна. Своё aria-label или aria-labelledby от потребителя не перебиваем.
        if (!attributes.ContainsKey("aria-label") && !attributes.ContainsKey("aria-labelledby"))
        {
            if (CaptionContent is not null && !string.IsNullOrWhiteSpace(Caption))
            {
                attributes["aria-label"] = Caption;
            }
            else if (_captionContent is not null)
            {
                attributes["aria-labelledby"] = _captionId;
            }
        }

        return attributes;
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        base.OnParametersSet();

        if (HeadingLevel is < 1 or > 6)
        {
            throw new InvalidOperationException($"{nameof(HeadingLevel)} должен быть от 1 до 6, а не {HeadingLevel}");
        }

        _captionContent = CaptionContent ?? (Caption is null ? null : (RenderFragment)(b => b.AddContent(0, Caption)));
        _hasHeader = ShowCloseButton || _captionContent is not null;

        _attributes = BuildAttributes();

        // FooterContent рисуется и без Buttons — раньше футер включали только кнопки, и разметка молча пропадала
        _hasFooter = FooterContent is not null || Buttons?.Count > 0;

        // Набор кнопок мог смениться — кнопки и кнопка отмены от прежнего набора не должны остаться
        _cancelButton = null;
        _buttonsL = null;
        _buttonsR = null;
        _buttonsM = null;

        if (Buttons?.Count > 0)
        {
            List<DialogButton>? buttonsL = null;
            List<DialogButton>? buttonsR = null;
            List<DialogButton>? buttonsM = null;

            foreach (var button in Buttons)
            {
                switch (button.Alignment)
                {
                    case DialogButtonAlignment.Right:
                        buttonsR ??= [];
                        buttonsR.Add(button);
                        break;
                    case DialogButtonAlignment.Left:
                        buttonsL ??= [];
                        buttonsL.Add(button);
                        break;
                    case DialogButtonAlignment.Centered:
                        buttonsM ??= [];
                        buttonsM.Add(button);
                        break;
                }

                // Кнопка, явно помеченная Cancel, — кнопка отмены.
                // Иначе ею становится первая кнопка с пресетом Cancel или No.

                if (button.Cancel && _cancelButton?.Cancel is null or false)
                {
                    _cancelButton = button;
                }

                if (_cancelButton is null && button.Preset is ButtonPreset.Cancel or ButtonPreset.No)
                {
                    _cancelButton = button;
                }
            }

            _buttonsL = buttonsL;
            _buttonsR = buttonsR;
            _buttonsM = buttonsM;

            if (_buttonsM is not null)
            {
                // Когда есть кнопки по центру, левый и правый блоки держат свои места, даже пустые
                if (_buttonsL is not null)
                {
                    _buttonsR ??= [];
                }
                if (_buttonsR is not null)
                {
                    _buttonsL ??= [];
                }
            }
        }
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (firstRender)
        {
            _ = await GetModuleAsync();
        }
        if (_focusInvalidPending)
        {
            _focusInvalidPending = false;
            await InvokeModuleAsync("focusFirstInvalid");
        }
    }

    async ValueTask IAsyncDisposable.DisposeAsync()
    {
        if (_moduleTask is { IsCompletedSuccessfully: true } && _moduleTask.Result is { } module)
        {
            try
            {
                await module.DisposeAsync();
            }
            catch (JSDisconnectedException)
            {
                // Circuit Blazor Server уже закрыт — освобождать на стороне браузера нечего.
            }
        }
    }
}
