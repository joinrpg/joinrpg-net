using JoinRpg.DomainTypes;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.Mcp;

/// <summary>Id и название группы персонажей.</summary>
public sealed class McpGroupHeader
{
    public required CharacterGroupIdentification CharacterGroupId { get; init; }

    public required string CharacterGroupName { get; init; }

    internal static McpGroupHeader[] FromAll(ProjectIdentification projectId, IEnumerable<GroupHeader> groups)
        => [.. groups.Select(group => new McpGroupHeader
        {
            CharacterGroupId = new CharacterGroupIdentification(projectId, group.CharacterGroupId),
            CharacterGroupName = group.CharacterGroupName,
        })];
}

/// <summary>Id и имя персонажа.</summary>
public sealed class McpCharacterReference
{
    public required CharacterIdentification CharacterId { get; init; }

    public required string CharacterName { get; init; }

    internal static McpCharacterReference[] FromAll(ProjectIdentification projectId, IEnumerable<CharacterReference> characters)
        => [.. characters.Select(character => new McpCharacterReference
        {
            CharacterId = new CharacterIdentification(projectId, character.CharacterId),
            CharacterName = character.CharacterName,
        })];
}
