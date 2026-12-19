namespace JoinRpg.XGameApi.Contract;

/// <summary>
/// Лёгкий результат поиска персонажа — по найденным id потом загружают детали пачкой
/// (MCP get_characters или x-game-api GET characters/by-ids).
/// </summary>
public class CharacterSearchResult
{
    public int CharacterId { get; set; }

    public required string CharacterName { get; set; }

    public bool IsPerfectMatch { get; set; }
}
