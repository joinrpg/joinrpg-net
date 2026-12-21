namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Пункт списка <see cref="JoinTypedSelector{TKey, TItem}"/> и меню <see cref="JoinTypedDropdownButton{TKey, TItem}"/>:
/// что показать и по каким словам искать.
/// </summary>
/// <typeparam name="TKey">Ключ пункта.</typeparam>
/// <param name="Value">Ключ пункта: им задаётся выбор, его строка уходит в форму.</param>
/// <param name="Text">Текст пункта; у <see cref="JoinTypedSelector{TKey, TItem}"/> он же — на кнопке, когда пункт выбран.</param>
/// <param name="Subtext">Подстрочник — приглушённый текст после основного; пустая строка — без подстрочника.</param>
/// <param name="ExtraSearch">Дополнительные слова, по которым пункт находится поиском, но которые не показываются.</param>
/// <param name="Disabled">Пункт виден, но не выбирается и не нажимается.</param>
public record TypedSelectListItem<TKey>(
        TKey Value,
        string Text,
        string Subtext = "",
        string ExtraSearch = "",
        bool Disabled = false
    ) where TKey : notnull
{

}

/// <summary>Фабрика пунктов <see cref="TypedSelectListItem{TKey}"/>.</summary>
public static class TypedSelectList
{
    /// <summary>
    /// Создать пункт. В отличие от конструктора record, тип ключа выводится из аргумента — в разметке
    /// не нужно писать <c>new TypedSelectListItem&lt;CharacterIdentification&gt;(…)</c>.
    /// </summary>
    /// <param name="Value">Ключ пункта.</param>
    /// <param name="Text">Текст пункта.</param>
    /// <param name="Subtext">Подстрочник; пустая строка — без подстрочника.</param>
    /// <param name="ExtraSearch">Дополнительные слова для поиска.</param>
    /// <param name="Disabled">Пункт виден, но не выбирается.</param>
    public static TypedSelectListItem<TKey> CreateItem<TKey>(TKey Value, string Text, string Subtext = "", string ExtraSearch = "", bool Disabled = false)
    where TKey : notnull
    => new TypedSelectListItem<TKey>(Value, Text, Subtext, ExtraSearch, Disabled);
}
