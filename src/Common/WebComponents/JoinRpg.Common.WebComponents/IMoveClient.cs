namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Перестановка элементов упорядоченного списка на сервере — для <see cref="JoinMoveControl{TItem}"/>.
/// Приложение регистрирует реализацию в DI.
/// </summary>
public interface IMoveClient
{
    /// <summary>
    /// Поставить элемент сразу после другого элемента того же родителя и сохранить порядок.
    /// </summary>
    /// <param name="selfId">Id перемещаемого элемента (<see cref="IMoveableListItem.Id"/>).</param>
    /// <param name="parentId">Id родителя, внутри которого упорядочен список (<see cref="IMoveableListItem.ParentId"/>).</param>
    /// <param name="moveAfterId">Id элемента, после которого поставить; <c>null</c> — в начало списка.</param>
    /// <returns>Id элементов списка в новом порядке.</returns>
    /// <exception cref="ServerProblemException">Сервер отказал (нет прав, проект заблокирован); сообщение показывается пользователю.</exception>
    Task<string[]> MoveAfterAsync(string selfId, string parentId, string? moveAfterId);
}
