using JoinRpg.Common.WebComponents;

namespace JoinRpg.Common.WebComponentBook.Client;

/// <summary>
/// Фальшивое перемещение элементов списка для <see cref="JoinMoveControl{TItem}"/>: сервера в каталоге
/// компонентов нет, поэтому порядок хранится в памяти, а перемещение всегда успешно.
/// </summary>
internal sealed class DemoMoveClient : IMoveClient
{
    private readonly Dictionary<string, List<string>> orders = [];

    /// <summary>Задать исходный порядок элементов списка — демо вызывает при показе.</summary>
    public void SetOrder(string parentId, IEnumerable<string> ids) => orders[parentId] = [.. ids];

    public Task<string[]> MoveAfterAsync(string selfId, string parentId, string? moveAfterId)
    {
        var order = orders[parentId];
        _ = order.Remove(selfId);
        var index = moveAfterId is null ? 0 : order.IndexOf(moveAfterId) + 1;
        order.Insert(index, selfId);
        return Task.FromResult(order.ToArray());
    }
}
