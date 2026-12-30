using JoinRpg.Common.PrimitiveTypes.Users;

namespace JoinRpg.Data.Interfaces;

public class CharacterHeader
{
    public int CharacterId { get; set; }
    public DateTime UpdatedAt { get; set; }
    public bool IsActive { get; set; }
}
public interface ICharacterRepository : IDisposable
{
    Task<IReadOnlyCollection<CharacterHeader>> GetCharacterHeaders(int projectId, DateTime? modifiedSince);
}

public class ClaimWithPlayer
{
    public required ClaimIdentification ClaimId { get; set; }
    public required string CharacterName { get; set; }
    public required UserInfoHeader Player { get; set; }
    public required string? ExtraNicknames { get; set; }
    public required UserIdentification ResponsibleMasterUserId { get; set; }
    public required CharacterIdentification CharacterId { get; set; }
}
