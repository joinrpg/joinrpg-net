using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Список ошибок формы — сообщения валидации каскадного <see cref="EditContext"/> списком над формой. Замена штатного
/// <see cref="ValidationSummary"/> с той же семантикой: без <see cref="Model"/> — все сообщения формы, с
/// <see cref="Model"/> — только ошибки модели целиком (так <see cref="SettingsPanelBase{TModel}"/> показывает
/// серверную ошибку, а ошибки полей остаются под полями в <see cref="JoinFormRowFor{T}"/>). Пока ошибок нет,
/// ничего не выводит. Ошибку одного поля под самим полем выводит <see cref="JoinFormRowFor{T}"/> (стандарт 17).
/// </summary>
/// <remarks>
/// <para>Режим: статический. В статической форме (<see cref="JoinEditForm"/> со <c>Static</c>) список приходит
/// со страницей после серверной валидации, в интерактивной — перерисовывается при изменении валидации.</para>
/// <para>
/// Доступность (стандарт 22): корень — <c>div</c> с <c>role="alert"</c>, внутри список <c>ul</c>. Роль — на обёртке,
/// а не на <c>ul</c>, как сделал бы <c>&lt;ValidationSummary role="alert" /&gt;</c>: роль на <c>ul</c> заменяет роль
/// списка, и пункты <c>li</c> остаются вне списка — экранный диктор не объявит «список из N пунктов».
/// Роль <c>alert</c> (то же, что <c>aria-live="assertive"</c> с <c>aria-atomic="true"</c>), а не <c>aria-live="polite"</c>:
/// список вставляется в страницу только при ошибке, а вставленный <c>alert</c> диктор зачитывает сразу; область
/// <c>aria-live</c> должна существовать до изменения, то есть пустой элемент пришлось бы выводить всегда. Ошибка
/// мешает отправить форму, поэтому прервать текущее чтение уместно.
/// </para>
/// <para>Цвет — переменная палитры <c>--join-input-error-color</c>, как у сообщения под полем.</para>
/// </remarks>
[RenderCategory(RenderCategory.Static)]
public partial class JoinValidationSummary : IDisposable
{
    private readonly EventHandler<ValidationStateChangedEventArgs> validationStateChangedHandler;
    private EditContext? previousEditContext;

    /// <summary>Создаёт компонент.</summary>
    public JoinValidationSummary() => validationStateChangedHandler = (_, _) => StateHasChanged();

    [CascadingParameter]
    private EditContext? CurrentEditContext { get; set; }

    /// <summary>
    /// Модель, ошибки уровня которой показывать (<c>new FieldIdentifier(Model, "")</c>). <c>null</c> — все сообщения
    /// формы, включая ошибки полей.
    /// </summary>
    [Parameter]
    public object? Model { get; set; }

    /// <summary>
    /// Прочие HTML-атрибуты (<c>id</c>, <c>data-*</c>, <c>aria-*</c>) — выводятся на корневой элемент; <c>class</c>
    /// дописывается к собственному, переданный <c>role</c> заменяет собственный.
    /// </summary>
    [Parameter(CaptureUnmatchedValues = true)]
    public IReadOnlyDictionary<string, object>? AdditionalAttributes { get; set; }

    private string CssClass
        => AdditionalAttributes?.TryGetValue("class", out var extra) == true && extra?.ToString() is { Length: > 0 } extraClass
            ? "join-validation-summary " + extraClass
            : "join-validation-summary";

    /// <inheritdoc />
    protected override void OnParametersSet()
    {
        if (CurrentEditContext is null)
        {
            throw new InvalidOperationException(
                $"{nameof(JoinValidationSummary)} требует каскадного {nameof(EditContext)} — разместите его внутри формы ({nameof(JoinEditForm)} или {nameof(EditForm)}).");
        }

        if (!ReferenceEquals(CurrentEditContext, previousEditContext))
        {
            Detach();
            CurrentEditContext.OnValidationStateChanged += validationStateChangedHandler;
            previousEditContext = CurrentEditContext;
        }
    }

    private List<string> CurrentMessages()
        => [.. Model is null
            ? CurrentEditContext!.GetValidationMessages()
            : CurrentEditContext!.GetValidationMessages(new FieldIdentifier(Model, string.Empty))];

    private void Detach()
    {
        if (previousEditContext is not null)
        {
            previousEditContext.OnValidationStateChanged -= validationStateChangedHandler;
        }
    }

    /// <inheritdoc />
    public void Dispose()
    {
        Detach();
        previousEditContext = null;
    }
}
