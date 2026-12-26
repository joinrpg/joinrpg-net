using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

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

    /// <summary>Отписывает поле от валидации формы и возвращает сообщение строки.</summary>
    public void Dispose() => validation?.Dispose();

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
            var user = await resolveClient.ResolveUserLink(key);
            resolved[key] = new ResolveState(user, null);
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

    private async Task NotifyChangedAsync(IReadOnlyList<string> next)
    {
        currentValues = next;
        await ValuesChanged.InvokeAsync(next);
        if (ValuesExpression is not null)
        {
            EditContext?.NotifyFieldChanged(fieldIdentifier);
        }
    }
}
