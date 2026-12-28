using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.JSInterop;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// <para>
/// Ввод ссылок на пользователей: мастер вписывает id, ссылку на профиль, vk, telegram или email, а
/// компонент сразу проверяет строку через <see cref="IUserLinkResolveClient"/> и показывает под ней,
/// кто найден (<see cref="UserLink"/>), или причину отказа. В отличие от <see cref="UserLink"/>,
/// который только показывает пользователя, этот компонент — поле ввода. Без зарегистрированного
/// клиента резолва работает как обычный ввод строк.
/// </para>
/// <para>
/// В режиме <see cref="Multiple"/> под заполненными строками всегда есть пустая для следующей ссылки,
/// у каждой заполненной — кнопка удаления. Значение — список введённых строк (<see cref="Values"/>), а
/// не id: неразрезолвленные строки тоже в нём. В форму (скрытый инпут с именем <see cref="Name"/> или
/// из <see cref="ValuesExpression"/>) уходят только найденные id через запятую — так компонент
/// встраивается островом в обычную MVC-форму (ADR017 §5).
/// </para>
/// <para>
/// Там же можно вставить список столбиком: каждая строка текста становится строкой редактора. Вставка, с которой
/// строка редактора стала бы длиннее 5000 символов, отклоняется с сообщением.
/// </para>
/// <para>
/// Режим: интерактивный. До загрузки WebAssembly строки заблокированы (<c>&lt;fieldset disabled&gt;</c>):
/// введённое в пререндеренное поле потерялось бы при перерисовке острова. Скрытый инпут при этом
/// не блокируется — сохранённое значение уходит с формой и до загрузки.
/// </para>
/// </summary>
public partial class JoinUserLinkEditor : IDisposable
{
    /// <summary>Несколько ссылок (строки добавляются и удаляются) или одна.</summary>
    [Parameter]
    public bool Multiple { get; set; } = false;

    /// <summary>
    /// Введённые строки. Компонент переданный список не меняет: новый список приходит в
    /// <see cref="ValuesChanged"/>. Без <see cref="ValuesChanged"/> компонент держит правки у себя
    /// (так он работает островом в MVC-форме).
    /// </summary>
    [Parameter, EditorRequired]
    public IReadOnlyList<string> Values { get; set; } = null!;

    /// <summary>Вызывается с новым списком строк после каждой правки.</summary>
    [Parameter]
    public EventCallback<IReadOnlyList<string>> ValuesChanged { get; set; }

    /// <summary>
    /// Выражение привязки (<c>@bind-Values</c> задаёт его само): по нему компонент сообщает
    /// <see cref="EditContext"/> об изменении поля и выводит имя скрытого инпута, если не задан <see cref="Name"/>.
    /// </summary>
    [Parameter]
    public Expression<Func<IReadOnlyList<string>>>? ValuesExpression { get; set; }

    /// <summary>
    /// Имя скрытого инпута, в который уезжают разрезолвленные id через запятую. Нужно, когда
    /// компонент встроен островом в обычную MVC-форму (ADR017 §5). Без него имя берётся из
    /// <see cref="ValuesExpression"/> (с учётом области имён <see cref="JoinEditForm"/>); если нет
    /// и выражения — скрытого инпута нет.
    /// </summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>
    /// Уже известные пользователи для начальных значений <see cref="Values"/> (i-й соответствует
    /// i-му значению). Нужны, чтобы при загрузке страницы сохранённое значение сразу показывалось
    /// именем, а не голым числом и не после лишнего запроса.
    /// </summary>
    [Parameter]
    public IReadOnlyList<UserLinkViewModel> InitialUsers { get; set; } = [];

    /// <summary>Подсказка в пустой строке.</summary>
    [Parameter]
    public string Placeholder { get; set; } = "Ссылка или ID";

    /// <summary>
    /// Поле неактивно: строки и кнопки удаления заблокированы, скрытый инпут с формой не уходит —
    /// как у нативного <c>disabled</c>.
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>
    /// Только для чтения: строки не редактируются, пустой строки для новой ссылки и кнопок удаления
    /// нет, а значение уходит с формой.
    /// </summary>
    [Parameter]
    public bool ReadOnly { get; set; }

    /// <summary>
    /// Обязательное поле: первая строка выводит <c>aria-required</c> для экранного диктора. Без параметра поле
    /// обязательно, если на свойстве из <see cref="ValuesExpression"/> стоит <c>[Required]</c>.
    /// Клиентской валидации (<c>data-val-*</c>) нет: компонент интерактивный.
    /// </summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>
    /// Прочие атрибуты — на корневой элемент; переданный <c>class</c> дописывается к собственному.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [CascadingParameter]
    private EditContext? EditContext { get; set; }

    /// <summary>Область имён формы (<see cref="InputNameScope"/>): квалифицирует производное имя скрытого инпута.</summary>
    [CascadingParameter]
    private InputNameScope? NameScope { get; set; }

    /// <summary>Сообщение валидации строки <see cref="JoinFormRowFor{T}"/>: на него ссылается <c>aria-describedby</c>.</summary>
    [CascadingParameter]
    private FormRowValidation? RowValidation { get; set; }

    private FieldIdentifier fieldIdentifier;
    private FieldRequirement requirement;
    private FieldValidation validation = null!;

    /// <summary>
    /// Предел вставки. Больше SignalR в Blazor Server может не принять: лимит сообщения — 32 КБ, на символ уходит
    /// до 3 байт, а текст поля Blazor присылает дважды.
    /// </summary>
    private const int MaxPasteLength = 5000;

    private static readonly string PasteRejectedMessage =
        $"Слишком длинный список. Вставьте его по частям, не больше {MaxPasteLength} символов за раз.";

    [Inject]
    private IJSRuntime JS { get; set; } = null!;

    private ElementReference root;
    private DotNetObjectReference<UserLinkPasteHandler>? pasteHandler;
    private bool pasteRejected;

    /// <summary>
    /// Вставленные строки, до которых проверка ещё не дошла. Их видно по пометке: в скрытый инпут уходят только
    /// найденные id, и форма, отправленная раньше времени, потеряла бы остальные молча.
    /// </summary>
    private readonly HashSet<string> awaitingCheck = new(StringComparer.Ordinal);

    /// <summary>Отписывает поле от валидации формы, возвращает сообщение строки и отключает обработчик вставки.</summary>
    public void Dispose()
    {
        validation?.Dispose();
        pasteHandler?.Dispose();
    }

    /// <inheritdoc />
    protected override async Task OnAfterRenderAsync(bool firstRender)
    {
        if (pasteHandler is not null || !Multiple || !RendererInfo.IsInteractive)
        {
            return;
        }

        pasteHandler = DotNetObjectReference.Create(new UserLinkPasteHandler(
            (row, userLinks) => InvokeAsync(() => OnRowsPastedAsync(row, userLinks)),
            () => InvokeAsync(OnPasteRejected)));
        try
        {
            await using var module = await JS.InvokeAsync<IJSObjectReference>(
                "import", "./_content/JoinRpg.Common.WebComponents/component-interop.js");
            await module.InvokeVoidAsync("handleListPaste", root, pasteHandler, MaxPasteLength);
        }
        catch (Exception exception) when (exception is JSDisconnectedException or ObjectDisposedException or OperationCanceledException)
        {
            // Страницу уже закрыли или ушли с неё
        }
        catch (Exception exception)
        {
            // Поле работает и без этого, только список придётся вводить по одной ссылке
            Logger.LogError(exception, "Не удалось включить вставку списка пользователей");
        }
    }

    /// <param name="User">Найденный пользователь; <c>null</c>, если не найден или проверка не удалась.</param>
    /// <param name="Error">Сообщение об ошибке; <c>null</c>, если проверка прошла.</param>
    /// <param name="IsTransient">Сбой, а не ответ: такой результат не запоминаем и при следующей правке строки спрашиваем снова.</param>
    private sealed record ResolveState(UserLinkViewModel? User, string? Error, bool IsTransient = false);

    /// <summary>
    /// Клиент резолва берётся из DI мягко: если хост его не зарегистрировал, компонент работает
    /// как чистый ввод строк — ровно так, как он работал до появления резолва. Жёсткий
    /// <c>@inject</c> сломал бы такие хосты рендером.
    /// </summary>
    private IUserLinkResolveClient? resolveClient;

    private readonly Dictionary<string, ResolveState> resolved = new(StringComparer.Ordinal);
    private readonly HashSet<string> inFlight = new(StringComparer.Ordinal);

    /// <summary>
    /// Запросы идут по одному: в Blazor Server клиент резолва может работать на общем DbContext. Проходов по списку
    /// бывает несколько сразу — после вставки и когда родитель вернул новый <see cref="Values"/>.
    /// </summary>
    private readonly SemaphoreSlim resolveQueue = new(1, 1);

    /// <summary>
    /// Текущие строки. Совпадает с <see cref="Values"/>, пока родитель не передал другой список;
    /// после правки — новый список, отданный в <see cref="ValuesChanged"/>. Никогда не меняется на месте.
    /// </summary>
    private IReadOnlyList<string> currentValues = [];

    /// <summary>Последний полученный <see cref="Values"/>: по смене ссылки видно, что значение поменяли снаружи.</summary>
    private IReadOnlyList<string>? receivedValues;

    private string RootClass
        => AdditionalAttributes?.TryGetValue("class", out var extra) == true && extra?.ToString() is { Length: > 0 } extraClass
            ? $"join-user-link-editor {extraClass}"
            : "join-user-link-editor";

    private bool RowsDisabled => Disabled || !RendererInfo.IsInteractive;

    private string? HiddenInputName => InputNameScope.Resolve(Name, NameScope, fieldIdentifier, ValuesExpression);

    /// <inheritdoc />
    protected override void OnInitialized()
    {
        resolveClient = Services.GetService<IUserLinkResolveClient>();

        // Ключ — сам id строкой: сохранённое значение поля выглядит именно так, а раскладывать
        // по индексам нельзя — мусорное значение в базе сдвинуло бы соответствие.
        foreach (var user in InitialUsers)
        {
            if (user.UserId is not null)
            {
                resolved[user.UserId.Value.ToString()] = new ResolveState(user, null);
            }
        }
    }

    /// <inheritdoc />
    protected override async Task OnParametersSetAsync()
    {
        if (ValuesExpression is not null)
        {
            fieldIdentifier = FieldIdentifier.Create(ValuesExpression);
        }
        requirement = FieldRequirement.Resolve(Required, requiredMessage: null, ValuesExpression);
        // Строки — внутренние JoinTextInput без привязки: сообщение строки формы забирает сам редактор,
        // а aria-invalid и aria-describedby передаёт первой строке, как aria-required.
        validation ??= new FieldValidation(this, StateHasChanged);
        validation.Update(EditContext, RowValidation, HiddenInputName, claimRow: ValuesExpression is not null);

        // Резолвим только новое значение снаружи: на каждой перерисовке родителя строки со сбоем
        // уходили бы в запрос заново. Свои правки резолвит OnRowChangedAsync.
        if (!ReferenceEquals(Values, receivedValues))
        {
            receivedValues = Values;
            currentValues = Values ?? [];
            foreach (var value in currentValues)
            {
                await ResolveIfNeededAsync(value);
            }
        }
    }

    private static string Key(string? value) => value?.Trim() ?? "";

    private ResolveState? StateFor(string value)
        => resolved.TryGetValue(Key(value), out var state) ? state : null;

    private string HiddenValue
        => string.Join(
            ",",
            currentValues
                .Select(v => StateFor(v)?.User?.UserId?.Value)
                .Where(id => id is not null)
                .Distinct());

    private async Task ResolveIfNeededAsync(string value)
    {
        var key = Key(value);
        if (resolveClient is null || key.Length == 0 || resolved.TryGetValue(key, out var known) && !known.IsTransient)
        {
            return;
        }

        if (!inFlight.Add(key))
        {
            return;
        }

        try
        {
            await resolveQueue.WaitAsync();
            try
            {
                var user = await resolveClient.ResolveUserLink(key);
                resolved[key] = new ResolveState(user, null);
            }
            finally
            {
                _ = resolveQueue.Release();
            }
        }
        // FormatException бросает серверная реализация клиента при пререндере — её текст тоже для пользователя.
        // Ровно этот тип: у наследников вроде UriFormatException текст английский
        catch (Exception exception) when (exception is ServerProblemException || exception.GetType() == typeof(FormatException))
        {
            resolved[key] = new ResolveState(
                null,
                string.IsNullOrWhiteSpace(exception.Message) ? "Пользователь не найден" : exception.Message);
        }
        catch (Exception exception)
        {
            // Саму строку в лог не пишем: это может быть email или телеграм
            Logger.LogError(exception, "Ошибка при поиске пользователя по ссылке");
            resolved[key] = new ResolveState(null, "Не удалось проверить пользователя, попробуйте ещё раз", IsTransient: true);
        }
        finally
        {
            _ = inFlight.Remove(key);
            _ = awaitingCheck.Remove(key);
        }

        StateHasChanged();
    }

    private IReadOnlyList<string> RowsToRender
    {
        get
        {
            if (!Multiple)
            {
                return [currentValues.Count > 0 ? currentValues[0] : ""];
            }

            // Пустая строка для следующей ссылки — только если её можно ввести
            if (!ReadOnly && (currentValues.Count == 0 || !string.IsNullOrEmpty(currentValues[^1])))
            {
                return [.. currentValues, ""];
            }

            return currentValues.Count == 0 ? [""] : currentValues;
        }
    }

    private async Task OnRowChangedAsync(int index, string newValue)
    {
        List<string> next;
        if (!Multiple)
        {
            next = string.IsNullOrEmpty(newValue) ? [] : [newValue];
        }
        else if (index == currentValues.Count)
        {
            if (string.IsNullOrEmpty(newValue))
            {
                return;
            }
            next = [.. currentValues, newValue];
        }
        else
        {
            next = [.. currentValues];
            next[index] = newValue;
            if (index == next.Count - 1 && string.IsNullOrEmpty(newValue))
            {
                next.RemoveAt(index);
            }
        }

        await NotifyChangedAsync(next);
        await ResolveIfNeededAsync(newValue);
    }

    private async Task OnRemoveRowAsync(int index)
    {
        List<string> next = [.. currentValues];
        next.RemoveAt(index);
        await NotifyChangedAsync(next);
    }

    /// <summary>Ставит вставленные ссылки на место строки, в которую вставляли.</summary>
    private async Task OnRowsPastedAsync(int row, IReadOnlyList<string> userLinks)
    {
        if (resolveClient is not null)
        {
            awaitingCheck.UnionWith(userLinks.Select(Key));
        }

        try
        {
            await NotifyChangedAsync([.. currentValues.Take(row), .. userLinks, .. currentValues.Skip(row + 1)]);
        }
        catch (Exception exception)
        {
            // Вызов пришёл из скрипта: без этого исключение родителя осталось бы в консоли браузера, а не в ErrorBoundary
            await DispatchExceptionAsync(exception);
        }
        StateHasChanged();
        // Не ждём: скрипт после ответа ставит фокус в пустую строку, а проверка длинного списка идёт долго
        _ = ResolveAllAsync(userLinks);
    }

    private async Task ResolveAllAsync(IReadOnlyList<string> userLinks)
    {
        foreach (var userLink in userLinks)
        {
            await ResolveIfNeededAsync(userLink);
        }
    }

    private void OnPasteRejected()
    {
        pasteRejected = true;
        StateHasChanged();
    }

    private async Task NotifyChangedAsync(IReadOnlyList<string> next)
    {
        pasteRejected = false;
        currentValues = next;
        await ValuesChanged.InvokeAsync(next);
        if (ValuesExpression is not null)
        {
            EditContext?.NotifyFieldChanged(fieldIdentifier);
        }
    }
}
