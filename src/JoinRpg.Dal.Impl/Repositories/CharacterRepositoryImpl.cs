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

    public async Task<Character> GetCharacterWithGroups(int projectId, int characterId)
    {
        await LoadProjectGroups(projectId);
        await LoadProjectFields(projectId);

        return
          await Ctx.Set<Character>().Include(ch => ch.ApprovedClaim!.Player)
            .SingleOrDefaultAsync(e => e.CharacterId == characterId && e.ProjectId == projectId);
    }
    public async Task<Character> GetCharacterWithDetails(int projectId, int characterId)
    {
        await LoadProjectGroups(projectId);

        return
          await Ctx.Set<Character>()
            .Include(ch => ch.ApprovedClaim)
            .Include(ch => ch.Claims)
            .SingleOrDefaultAsync(e => e.CharacterId == characterId && e.ProjectId == projectId);
    }

    public async Task<Character> GetCharacterAsync(CharacterIdentification characterId)
    {
        int projectIntId = characterId.ProjectId;
        var characterIntId = characterId.CharacterId;

        await LoadProjectFields(projectIntId);
        await LoadProjectGroups(projectIntId);

        return
          await Ctx.Set<Character>()
            .Include(c => c.Project)
            .Include(c => c.Claims)
            .Include(c => c.ApprovedClaim)
            .SingleOrDefaultAsync(e => e.CharacterId == characterIntId && e.ProjectId == projectIntId);
    }
}
