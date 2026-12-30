namespace JoinRpg.Dal.Impl.Repositories;

internal class CharacterRepositoryImpl(MyDbContext ctx) : GameRepositoryImplBase(ctx), ICharacterRepository
{
    public async Task<IReadOnlyCollection<CharacterHeader>> GetCharacterHeaders(int projectId, DateTime? modifiedSince)
    {
        return await Ctx.Set<Character>()
          .Where(c => c.ProjectId == projectId && c.IsActive &&
                                                     (modifiedSince == null ||
                                                      c.UpdatedAt >= modifiedSince))
          .Select(c => new CharacterHeader
          {
              IsActive = c.IsActive,
              CharacterId = c.CharacterId,
              UpdatedAt = c.UpdatedAt,
          }).ToListAsync();
    }
}
