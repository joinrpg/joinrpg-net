using Microsoft.AspNetCore.Components;
using Microsoft.AspNetCore.Components.Forms;
using Microsoft.AspNetCore.Components.Rendering;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Сообщение валидации строки <see cref="JoinFormRowFor{T}"/> (стандарт 17): элемент с <c>role="alert"</c>, на который
/// поле ссылается через <c>aria-describedby</c>, и место для сообщения jquery.validate (<c>data-valmsg-for</c>).
/// Отдельный компонент, чтобы при изменении валидации формы перерисовывалось только сообщение, а не вся строка
/// с полями. Сообщения выводит сам, а не штатным <c>ValidationMessage</c>: тот помечает каждое сообщение своим
/// <c>data-valmsg-for</c> (с путём выражения, а не с <c>name</c> поля), и jquery.validate нашёл бы два места для поля.
/// </summary>
internal sealed class FormRowMessage : ComponentBase, IDisposable
{
    [CascadingParameter]
    private EditContext? EditContext { get; set; }

    /// <summary>Сообщение строки: id и <c>name</c> забравшего его поля.</summary>
    [Parameter, EditorRequired]
    public FormRowValidation Validation { get; set; } = null!;

    /// <summary>Поле модели строки; default — строка вне формы (сообщений нет).</summary>
    [Parameter]
    public FieldIdentifier Field { get; set; }

    private FieldValidation? fieldValidation;

    protected override void OnParametersSet()
    {
        fieldValidation ??= new FieldValidation(this, StateHasChanged);
        fieldValidation.Attach(EditContext);
        Validation.Changed = StateHasChanged;
    }

    protected override void BuildRenderTree(RenderTreeBuilder builder)
    {
        // Без data-valmsg-for, пока поле не сообщило name: иначе jquery.validate принял бы элемент за чужое место.
        var inputName = Validation.InputName;
        builder.OpenElement(0, "div");
        builder.AddAttribute(1, "id", Validation.MessageId);
        builder.AddAttribute(2, "class", "join-form-row__message");
        builder.AddAttribute(3, "role", "alert");
        builder.AddAttribute(4, "data-valmsg-for", inputName);
        builder.AddAttribute(5, "data-valmsg-replace", inputName is null ? null : "true");
        foreach (var message in fieldValidation!.Messages(Field))
        {
            builder.OpenElement(6, "div");
            builder.AddAttribute(7, "class", "validation-message");
            builder.AddContent(8, message);
            builder.CloseElement();
        }

        builder.CloseElement();
    }

    public void Dispose()
    {
        fieldValidation?.Dispose();
        Validation.Changed = null;
    }
}
