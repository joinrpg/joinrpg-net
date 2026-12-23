using System.Linq.Expressions;
using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Выбор часового пояса из всех IANA-поясов (<see cref="TimeZoneList"/>) на <see cref="JoinTypedSelector{TKey, TItem}"/>.
/// Значение — IANA-идентификатор, например <c>Europe/Moscow</c>.
/// </summary>
/// <remarks>
/// <para>
/// Выбор нельзя сбросить: пустой пункт (<see cref="EmptyText"/>) показывается, только пока пояс не выбран, — чтобы
/// форма не постила пояс, которого человек не выбирал. Когда пояс выбран, вернуть <c>null</c> из списка нельзя.
/// </para>
/// <para>
/// Пояс, которого нет в системном списке (например, устаревший псевдоним), добавляется в список и остаётся
/// выбранным (<see cref="TimeZoneList.WithSelected"/>).
/// </para>
/// <para>Режим: гибридный, как у <see cref="JoinTypedSelector{TKey, TItem}"/>.</para>
/// </remarks>
public partial class JoinTimeZoneSelector
{
    private const string OwnClass = "join-time-zone-selector";

    private TimeZoneListItem[] items = [];
    private string[] selectedValues = [];
    private FieldIdentifier fieldIdentifier;
    private SelectorBinding? binding;
    private FieldRequirement requirement;

    /// <summary>Выбранный пояс — IANA-идентификатор. <c>null</c> или пустая строка — пояс не выбран.</summary>
    [Parameter]
    public string? Value { get; set; }

    /// <summary>Вызывается с IANA-идентификатором выбранного пояса.</summary>
    [Parameter]
    public EventCallback<string?> ValueChanged { get; set; }

    /// <summary>
    /// Привязываемое свойство: из него берутся имя поля (с учётом формы, см. <see cref="InputNameScope"/>)
    /// и поле для уведомления <see cref="EditContext"/>. Без него компонент работает, но не сообщает форме об изменениях.
    /// </summary>
    [Parameter]
    public Expression<Func<string?>>? ValueExpression { get; set; }

    /// <summary>Имя поля формы. Без него — имя из <see cref="ValueExpression"/>; явное значение побеждает.</summary>
    [Parameter]
    public string? Name { get; set; }

    /// <summary>Текст пустого пункта и текст на кнопке, пока пояс не выбран.</summary>
    [Parameter]
    public string EmptyText { get; set; } = "(не выбран)";

    /// <summary>CSS-ширина списка, см. <see cref="JoinTypedSelector{TKey, TItem}.Width"/>.</summary>
    [Parameter]
    public string? Width { get; set; } = "26em";

    /// <summary>
    /// Неактивный список: пояс не выбрать, панель не раскрывается. Так же список ведёт себя внутри
    /// <c>&lt;fieldset disabled&gt;</c>.
    /// </summary>
    [Parameter]
    public bool Disabled { get; set; }

    /// <summary>
    /// Обязательный выбор: экранный диктор узнаёт о нём по описанию кнопки списка (и по <c>aria-required</c> группы радиокнопок), см. <see cref="JoinTypedSelector{TKey, TItem}.Required"/>.
    /// Без параметра выбор обязателен, если на свойстве из <see cref="ValueExpression"/> стоит <c>[Required]</c>.
    /// </summary>
    [Parameter]
    public bool Required { get; set; }

    /// <summary>
    /// Прочие атрибуты (<c>id</c>, <c>data-*</c>, <c>aria-*</c>…) — выводятся на корень списка, как у
    /// <see cref="JoinTypedSelector{TKey, TItem}.AdditionalAttributes"/>. Переданный <c>class</c> дописывается к собственному.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    [CascadingParameter]
    private EditContext? EditContext { get; set; }

    /// <summary>Область имён формы (<see cref="InputNameScope"/>): квалифицирует производное имя поля.</summary>
    [CascadingParameter]
    private InputNameScope? NameScope { get; set; }

    private string? EffectiveName => InputNameScope.Resolve(Name, NameScope, fieldIdentifier, ValueExpression);

    private IReadOnlyDictionary<string, object> RootAttributes
    {
        get
        {
            var attributes = AdditionalAttributes?.ToDictionary() ?? new Dictionary<string, object>();
            attributes["class"] = attributes.TryGetValue("class", out var extra) && extra?.ToString() is { Length: > 0 } text
                ? $"{OwnClass} {text}"
                : OwnClass;
            return attributes;
        }
    }

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        fieldIdentifier = ValueExpression is null ? default : FieldIdentifier.Create(ValueExpression);
        binding = ValueExpression is null ? null : new SelectorBinding(fieldIdentifier);
        requirement = FieldRequirement.Resolve(Required, requiredMessage: null, ValueExpression);
        var value = string.IsNullOrWhiteSpace(Value) ? null : Value;
        items = TimeZoneList.WithSelected(value);
        // Без выбранного значения браузер молча выбрал бы первый пояс списка — показываем пустой пункт.
        selectedValues = value is null ? [] : [value];
    }

    private async Task UpdateSelected(string[] values)
    {
        await ValueChanged.InvokeAsync(values.FirstOrDefault());
        if (ValueExpression is not null)
        {
            EditContext?.NotifyFieldChanged(fieldIdentifier);
        }
    }
}
