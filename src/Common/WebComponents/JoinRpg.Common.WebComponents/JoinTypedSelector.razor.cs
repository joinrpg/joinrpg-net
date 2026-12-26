using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Выбор одного или нескольких пунктов из списка на нативном <c>&lt;details&gt;</c>: в раскрывающейся панели —
/// поиск (если пунктов больше 10) и radio/checkbox с <c>name</c>, поэтому обычная форма постит выбранное сама,
/// без скриптов. В отличие от <see cref="JoinTypedDropdownButton{TKey, TItem}"/>, хранит выбор, а не запускает
/// действие; для значения enum есть готовая обёртка <see cref="JoinEnumTypedSelector{TValue}"/>.
/// </summary>
/// <remarks>
/// <para>
/// <c>value</c> пункта — <c>KeySelector(item).ToString()</c>: полный идентификатор вроде
/// <c>CharacterGroupId(5-10)</c>, его разбирает <c>ProjectEntityIdModelBinder</c>.
/// </para>
/// <para>
/// Пока ничего не выбрано, ничего и не отмечено — даже без <see cref="AllowEmpty"/>. Нативный
/// <c>&lt;select&gt;</c> тут молча выбирал первый пункт, и форма постила то, чего человек не выбирал. Теперь
/// форма не постит под этим именем ничего, и экшен, принимающий значение, обязан это проверить.
/// </para>
/// <para>
/// Режим: гибридный. В интерактивном режиме поиск и текст на кнопке ведёт C#. В статическом
/// (<c>render-mode="Static"</c> в MVC-формах) Blazor в браузере не исполняется — там то же самое делает
/// делегированный слушатель в <c>wwwroot/JoinRpg.Common.WebComponents.lib.module.js</c>, только для корней
/// с <c>data-join-typed-selector-static</c>. Открытие и закрытие панели (клик мимо, Esc, выбор одиночного
/// пункта) и раскрытие панели вверх у нижнего края окна — тот же скрипт в обоих режимах.
/// </para>
/// </remarks>
/// <typeparam name="TKey">Ключ пункта: им задаётся выбор, его строка — <c>value</c> поля формы.</typeparam>
/// <typeparam name="TItem">Объект, из которого строится пункт.</typeparam>
[RenderCategory(RenderCategory.Hybrid)]
public partial class JoinTypedSelector<TKey, TItem> : IDisposable
    where TKey : notnull
{
    /// <summary>Поиск появляется, когда пунктов больше этого числа (как data-live-search у bootstrap-select).</summary>
    private const int SearchThreshold = 10;

    /// <summary>
    /// Имя поля формы. Без него — имя из <see cref="ValuesExpression"/> (с учётом формы, см. <see cref="InputNameScope"/>),
    /// а без обоих radio получают сгенерированное имя — чтобы группировались между собой.
    /// В одиночном выборе radio с одним именем в одной форме (или вне форм) браузер объединяет в одну группу
    /// даже у разных селекторов: если несколько селекторов привязаны к полям с одинаковым именем, задайте
    /// каждому свой <c>Name</c>.
    /// </summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Объекты, из которых строятся пункты, в порядке показа. <c>null</c> — список ещё грузится: выводится <see cref="JoinLoadingMessage"/>.</summary>
    [Parameter]
    public TItem[]? Items { get; set; }

    /// <summary>Ключ пункта: по нему сравнивается выбор (<see cref="Values"/>), его строка уходит в форму.</summary>
    [Parameter]
    [EditorRequired]
    public Func<TItem, TKey> KeySelector { get; set; } = null!;

    /// <summary>Текст, подстрочник, слова для поиска и неактивность пункта.</summary>
    [Parameter]
    [EditorRequired]
    public Func<TItem, TypedSelectListItem<TKey>> ToListItem { get; set; } = null!;

    /// <summary>
    /// Выбранные ключи. Изменение снаружи отражается в списке; перерисовка родителя с прежним значением выбор
    /// не сбрасывает, поэтому родитель может слушать только <see cref="SelectedItemsChanged"/> и не возвращать выбор сюда.
    /// </summary>
    [Parameter]
    public TKey[] Values { get; set; } = [];

    /// <summary>Вызывается с новым выбором (ключи в порядке списка) после каждого изменения.</summary>
    [Parameter]
    public EventCallback<TKey[]> ValuesChanged { get; set; }

    /// <summary>
    /// Привязываемое свойство: из него берутся имя поля и поле для <see cref="EditContext"/>.
    /// Без него компонент работает, но не сообщает форме об изменениях.
    /// </summary>
    [Parameter]
    public Expression<Func<TKey[]>>? ValuesExpression { get; set; }

    /// <summary>
    /// Поле модели, если <see cref="ValuesExpression"/> к нему не подходит: обёртка с одиночным значением хранит в
    /// модели <c>TKey?</c>, а не массив. По нему список показывает ошибку валидации. Об изменении поля
    /// (<c>NotifyFieldChanged</c>) сообщает сама обёртка.
    /// </summary>
    [Parameter]
    public FieldIdentifier? Field { get; set; }

    /// <summary>Вызывается с выбранными объектами (в порядке <see cref="Items"/>) после каждого изменения выбора.</summary>
    [Parameter]
    public EventCallback<TItem[]> SelectedItemsChanged { get; set; }

    /// <summary>Множественный выбор: пункты — checkbox, панель не закрывается после выбора.</summary>
    [Parameter]
    public bool Multiple { get; set; }

    /// <summary>Добавить пустой пункт с текстом <see cref="EmptyText"/>. Для <see cref="Multiple"/> не нужен: там пусто — это ничего не отмечено.</summary>
    [Parameter]
    public bool AllowEmpty { get; set; }

    /// <summary>Текст пустого пункта и текст на кнопке, когда ничего не выбрано.</summary>
    [Parameter]
    public string EmptyText { get; set; } = "(нет)";

    /// <summary>CSS-ширина, например <c>"30em"</c> или <c>"100%"</c>. null — ширина по умолчанию (220px, как была у bootstrap-select).</summary>
    [Parameter]
    public string? Width { get; set; }

    /// <summary>
    /// Неактивный список: все пункты отключены, панель не раскрывается. Так же список ведёт себя внутри
    /// <c>&lt;fieldset disabled&gt;</c>.
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>
    /// Обязательный выбор. Кнопка списка (<c>&lt;summary&gt;</c>) получает описание <see cref="RequiredDescription"/>
    /// (<c>aria-describedby</c>): диктор сообщает обязательность, пока панель свёрнута, и у множественного выбора
    /// (<see cref="Multiple"/>), где у группы галочек в ARIA нет <c>aria-required</c>. У одиночного выбора список
    /// радиокнопок вдобавок становится группой (<c>role="radiogroup"</c>) с <c>aria-required</c>. Без параметра
    /// выбор обязателен, если на свойстве из <see cref="ValuesExpression"/> стоит <c>[Required]</c>.
    /// Клиентской валидации (<c>data-val-*</c>) нет.
    /// </summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>Текст-подсказка в пустом поле поиска.</summary>
    [Parameter]
    public string SearchPlaceholder { get; set; } = "Поиск";

    /// <summary>Имя поля поиска для экранного диктора (<c>aria-label</c>).</summary>
    [Parameter]
    public string SearchLabel { get; set; } = "Поиск по списку";

    /// <summary>Описание кнопки обязательного списка для экранного диктора (см. <see cref="Required"/>); на экране его не видно.</summary>
    [Parameter]
    public string RequiredDescription { get; set; } = "Обязательное поле";

    /// <summary>
    /// Прочие атрибуты (<c>id</c>, <c>data-*</c>, <c>aria-*</c>…) — выводятся на корневой <c>&lt;details&gt;</c>.
    /// Переданный <c>class</c> дописывается к собственным классам, <c>style</c> — к ширине <see cref="Width"/>.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [CascadingParameter]
    private EditContext? EditContext { get; set; }

    /// <summary>Поле модели обёртки (<see cref="JoinEnumTypedSelector{TValue}"/>, <see cref="JoinTimeZoneSelector"/>), если селектор внутри неё.</summary>
    [CascadingParameter]
    private SelectorBinding? Binding { get; set; }

    /// <summary>Сообщение валидации строки <see cref="JoinFormRowFor{T}"/>: на него ссылается <c>aria-describedby</c>.</summary>
    [CascadingParameter]
    private FormRowValidation? RowValidation { get; set; }

    /// <summary>Область имён формы (<see cref="InputNameScope"/>): квалифицирует производное имя поля.</summary>
    [CascadingParameter]
    private InputNameScope? NameScope { get; set; }

    /// <summary>
    /// Подпись строки формы. &lt;summary&gt; не labelable: <c>&lt;label for&gt;</c> на нём фокус не ставит и имени не даёт.
    /// Поэтому клик по подписи открывает список скриптом (lib.module.js), а имя — через aria-labelledby: подпись и выбранное значение.
    /// </summary>
    [CascadingParameter]
    private FormRowLabelTarget? LabelTarget { get; set; }

    // Guid, а не счётчик: статические корни нумерует сервер, острова — WASM, и счётчики совпали бы.
    private readonly string generatedName = $"join-typed-selector-{Guid.NewGuid():N}";

    private string? toggleId;
    private FieldIdentifier fieldIdentifier;
    private FieldRequirement requirement;
    private FieldValidation validation = null!;

    /// <summary>
    /// Список одиночного выбора, обязательного или с ошибкой, — группа радиокнопок: на ней <c>aria-required</c> и
    /// <c>aria-invalid</c> (стандарты 16, 17). У списка без роли этих атрибутов ARIA не предусматривает.
    /// </summary>
    private bool IsRadioGroup => !Multiple && (requirement.IsRequired || IsInvalid);

    private bool IsInvalid => validation.IsInvalid(fieldIdentifier);

    /// <summary>
    /// У множественного выбора группы с <c>aria-invalid</c> нет: ошибку несёт каждая галочка (у роли <c>checkbox</c>
    /// атрибут есть), там же ссылка на сообщение строки.
    /// </summary>
    private string? CheckboxAriaInvalid => Multiple ? validation.AriaInvalid(fieldIdentifier) : null;

    private string? CheckboxAriaDescribedBy => Multiple ? validation.AriaDescribedBy(fieldIdentifier) : null;

    /// <summary>
    /// <c>aria-describedby</c> кнопки списка: пометка обязательности (стандарт 16) и сообщение ошибки строки формы
    /// (стандарт 17) — оба id через пробел; нет ни одного — атрибута нет. Прочие атрибуты выводятся на
    /// <c>details</c>, а не на <c>summary</c>, поэтому их <c>aria-describedby</c> сюда не дописывается.
    /// </summary>
    private string? SummaryAriaDescribedBy
    {
        get
        {
            var ids = string.Join(' ', new[] { requirement.IsRequired ? RequiredId : null, validation.AriaDescribedBy(fieldIdentifier) }
                .Where(id => !string.IsNullOrWhiteSpace(id)));
            return ids.Length == 0 ? null : ids;
        }
    }

    /// <summary>В группе радиокнопок пункты — не элементы списка: <c>li</c> без роли нарушил бы ARIA.</summary>
    private string? ItemRole => IsRadioGroup ? "none" : null;
    private (TKey Key, TypedSelectListItem<TKey> Item, string Search)[] options = [];
    private TKey[] currentSelection = [];
    private TKey[]? lastValues;
    private string summaryText = "";
    private string emptySearch = "";
    private string query = "";

    private string ValueId => $"{generatedName}-value";

    private string RequiredId => $"{generatedName}-required";

    private string InputName
        => InputNameScope.Resolve(Name, NameScope, fieldIdentifier, ValuesExpression) ?? generatedName;

    private bool HasSearch { get; set; }

    private bool ShowEmptyItem => AllowEmpty && !Multiple;

    private string CssClass
    {
        get
        {
            var own = IsInvalid ? "join-typed-selector join-typed-selector--invalid" : "join-typed-selector";
            return ExtraAttribute("class") is { } extra ? $"{own} {extra}" : own;
        }
    }

    private string? RootStyle
    {
        get
        {
            var width = Width is null ? null : $"width: {Width}";
            return (width, ExtraAttribute("style")) switch
            {
                (null, var extra) => extra,
                (var own, null) => own,
                (var own, var extra) => $"{own}; {extra}",
            };
        }
    }

    private IReadOnlyDictionary<string, object>? OtherAttributes
        => AdditionalAttributes?.Keys.Any(IsOwnAttribute) == true
            ? AdditionalAttributes.Where(a => !IsOwnAttribute(a.Key)).ToDictionary()
            : AdditionalAttributes;

    private static bool IsOwnAttribute(string name) => name is "class" or "style";

    private string? ExtraAttribute(string name)
        => AdditionalAttributes?.TryGetValue(name, out var value) == true && value?.ToString() is { Length: > 0 } text
            ? text
            : null;

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        fieldIdentifier = ValuesExpression is not null ? FieldIdentifier.Create(ValuesExpression) : Binding?.Field ?? Field ?? default;
        requirement = FieldRequirement.Resolve(Required, requiredMessage: null, ValuesExpression);
        validation ??= new FieldValidation(this, StateHasChanged);
        validation.Update(EditContext, RowValidation, InputName, claimRow: ValuesExpression is not null || Binding is not null || Field is not null);

        // Пока список грузится, <summary> нет — подпись не должна ссылаться на несуществующий id.
        // Вторым полем строки id не достанется: тогда и подпись строки не наша, имя берётся из содержимого.
        // title при подписи не нужен: имя и так содержит значение, а title скринридер прочитал бы второй раз.
        // Явный id из AdditionalAttributes в Claim не передаём (отступление от стандарта 15): он уходит на корень
        // <details>, а подпись должна указывать на <summary> — по нему lib.module.js открывает список кликом по подписи.
        toggleId = Items is null ? null : LabelTarget?.Claim(this);
        HasSearch = Items is { Length: > SearchThreshold };
        // Нормализация не бесплатная, а без поля поиска строки пунктов не нужны (селектор бывает в каждой строке сетки).
        options = Items is null
            ? []
            : [.. Items.Select(item =>
            {
                var listItem = ToListItem(item);
                return (KeySelector(item), listItem, HasSearch ? TypedSelectSearch.ForItem(listItem) : "");
            })];
        emptySearch = HasSearch ? TypedSelectSearch.Normalize(EmptyText) : "";

        // Родитель может не вернуть выбор обратно в Values (слушает только SelectedItemsChanged).
        // Тогда выбор живёт здесь, а Values перечитываем, только когда родитель и правда передал другие.
        if (lastValues is null || !lastValues.SequenceEqual(Values))
        {
            currentSelection = Values;
            lastValues = Values;
        }

        RefreshSummary();
    }

    private bool IsChecked(TKey key) => currentSelection.Contains(key);

    /// <summary>Отписывает поле от валидации формы и возвращает сообщение строки.</summary>
    public void Dispose() => validation?.Dispose();

    private void RefreshSummary()
    {
        var texts = options.Where(o => IsChecked(o.Key)).Select(o => o.Item.Text).ToArray();
        summaryText = texts.Length == 0 ? EmptyText : string.Join(", ", texts);
    }

    private void OnQueryChanged(ChangeEventArgs args) => query = args.Value?.ToString() ?? "";

    private Task SelectEmptyAsync() => SetSelectionAsync([]);

    private Task ToggleAsync(TKey key, ChangeEventArgs args)
    {
        if (!Multiple)
        {
            return SetSelectionAsync([key]);
        }
        var isChecked = args.Value is true || (args.Value is string text && bool.TryParse(text, out var parsed) && parsed);
        TKey[] newSelection = isChecked
            ? [.. currentSelection.Where(k => !k.Equals(key)), key]
            : [.. currentSelection.Where(k => !k.Equals(key))];
        // Порядок — как в списке, а не как кликали.
        return SetSelectionAsync([.. options.Select(o => o.Key).Where(newSelection.Contains)]);
    }

    private async Task SetSelectionAsync(TKey[] selection)
    {
        currentSelection = selection;
        RefreshSummary();
        await ValuesChanged.InvokeAsync(selection);
        if (ValuesExpression is not null)
        {
            EditContext?.NotifyFieldChanged(fieldIdentifier);
        }
        if (SelectedItemsChanged.HasDelegate)
        {
            await SelectedItemsChanged.InvokeAsync([.. Items!.Where(i => selection.Contains(KeySelector(i)))]);
        }
    }
}
