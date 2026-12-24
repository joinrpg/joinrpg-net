using Microsoft.AspNetCore.Components.Forms;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Поле модели обёртки над <see cref="JoinTypedSelector{TKey, TItem}"/> (<see cref="JoinEnumTypedSelector{TValue}"/>,
/// <see cref="JoinTimeZoneSelector"/>). Обёртка привязана к одиночному значению и не может передать свой
/// <c>ValueExpression</c> в <c>ValuesExpression</c> селектора (у того массив), поэтому каскадирует поле этим объектом:
/// по нему селектор показывает невалидное состояние и забирает сообщение строки формы (стандарт 17).
/// </summary>
/// <param name="Field">Поле модели, к которому привязана обёртка.</param>
internal sealed record SelectorBinding(FieldIdentifier Field);
