namespace JoinRpg.Common.WebComponents;

/// <summary>Элемент упорядоченного списка, который переставляет <see cref="JoinMoveControl{TItem}"/>.</summary>
public interface IMoveableListItem
{
    /// <summary>Id элемента — его передают в <see cref="IMoveClient"/> и по нему сопоставляют порядок из ответа сервера.</summary>
    string Id { get; }

    /// <summary>Id родителя, внутри которого упорядочен список (сюжет, поле, группа); передаётся в <see cref="IMoveClient"/>.</summary>
    string ParentId { get; }

    /// <summary>Название элемента в списке выбора диалога «Переместить».</summary>
    string DisplayText { get; }

    /// <summary>Пояснение под названием в списке выбора диалога «Переместить»; пустая строка — без пояснения.</summary>
    string Subtext { get; }
}
