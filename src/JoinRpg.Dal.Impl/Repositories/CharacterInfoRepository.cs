using JoinRpg.Data.Interfaces.Characters;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.Helpers;
using LinqKit;

namespace JoinRpg.Dal.Impl.Repositories;

/// <summary>
/// Загрузчик <see cref="CharacterInfo"/> (ADR013).
/// </summary>
/// <remarks>
/// Тонкая обёртка над <see cref="CharacterInfoLoader"/>: сам запрос живёт там, здесь только
/// получение <see cref="ProjectInfo"/> из <see cref="IProjectMetadataRepository"/> (за ним
/// в Portal стоит кеш запроса).
///
/// Исключение — <see cref="GetCharactersForList"/>: он отдаёт не агрегат, а лёгкую проекцию,
/// не нуждается в <see cref="ProjectInfo"/> и к ядру загрузки <see cref="CharacterInfo"/>
/// отношения не имеет, поэтому свой запрос держит здесь.
/// </remarks>
internal class CharacterInfoRepository(MyDbContext ctx, IProjectMetadataRepository projectMetadataRepository)
    : ICharacterInfoRepository
{
    private readonly CharacterInfoLoader loader = new(ctx);

    public async Task<IReadOnlyCollection<CharacterListEntry>> GetCharactersForList(
        ProjectIdentification projectId,
        CharacterStatusSpec spec = CharacterStatusSpec.Any)
    {
        var activeClaims = ClaimPredicates.GetClaimStatusPredicate(ClaimStatusSpec.Active);
        var statusPredicate = CharacterPredicates.ByStatus(spec);

        var query =
            from character in ctx.Set<Character>().AsNoTracking().AsExpandable()
            where character.ProjectId == projectId.Value
            where statusPredicate.Invoke(character)
            select new
            {
                character.CharacterId,
                character.CharacterName,
                Description = character.Description.Contents,
                character.IsPublic,
                character.IsActive,
                character.CharacterType,
                character.IsHot,
                character.CharacterSlotLimit,
                character.HidePlayerForCharacter,
                character.IsAcceptingClaims,
                character.ApprovedClaimId,
                ActiveClaimPlayerIds = character.Claims
                    .Where(claim => activeClaims.Invoke(claim))
                    .Select(claim => claim.PlayerUserId),
            };

        var rows = await query.ToListAsync();

        return [.. rows.Select(row => new CharacterListEntry(
            new CharacterIdentification(projectId, row.CharacterId),
            row.CharacterName,
            row.Description ?? "",
            row.IsPublic,
            row.IsActive,
            // Маппинг флагов живёт в одном месте — иначе он разойдётся с ToCharacterTypeInfo.
            CharacterTypeInfo.Create(
                row.CharacterType,
                row.IsHot,
                row.CharacterSlotLimit,
                row.CharacterName,
                row.IsPublic,
                row.HidePlayerForCharacter,
                row.IsAcceptingClaims),
            ClaimIdentification.FromOptional(projectId, row.ApprovedClaimId),
            [.. row.ActiveClaimPlayerIds.Select(id => new UserIdentification(id))]))];
    }

    public async Task<IReadOnlyCollection<CharacterLinkEntry>> GetCharactersForLinks(
        ProjectIdentification projectId,
        IReadOnlyCollection<CharacterIdentification> characterIds,
        IReadOnlyCollection<CharacterGroupIdentification> activeInGroupIds)
    {
        // Чужие проекту id ничего не найдут: запрос ниже ограничен projectId.
        var characterIntIds = characterIds.Select(c => c.CharacterId).ToArray();

        // Пустые части в предикат не попадают: EF6 не сокращает ветки дерева выражений,
        // и «пустой Contains OR ...» ушёл бы в SQL целиком.
        var predicate = PredicateBuilder.New<Character>(false);
        if (characterIntIds.Length > 0)
        {
            predicate = predicate.Or(character => characterIntIds.Contains(character.CharacterId));
        }
        if (activeInGroupIds.Count > 0)
        {
            predicate = predicate.Or(
                PredicateBuilder.New(CharacterPredicates.ByGroup(activeInGroupIds))
                    .And(CharacterPredicates.ByStatus(CharacterStatusSpec.Active)));
        }
        if (!predicate.IsStarted)
        {
            return [];
        }
        Expression<Func<Character, bool>> filter = predicate;

        var query =
            from character in ctx.Set<Character>().AsNoTracking().AsExpandable()
            where character.ProjectId == projectId.Value
            where filter.Invoke(character)
            let player = character.ApprovedClaim!.Player
            select new
            {
                character.CharacterId,
                character.CharacterName,
                character.IsActive,
                character.CharacterType,
                character.ParentGroupsImpl.ListIds,
                PlayerUserId = (int?)player.UserId,
                player.PrefferedName,
                player.BornName,
                player.SurName,
                player.FatherName,
                player.Email,
                player.Extra!.Vk,
                player.Extra.Telegram,
            };

        var rows = await query.ToListAsync();

        return [.. rows.Select(row => new CharacterLinkEntry(
            new CharacterIdentification(projectId, row.CharacterId),
            row.CharacterName,
            row.IsActive,
            row.CharacterType,
            [.. (row.ListIds?.ParseToIntList() ?? []).Select(id => new CharacterGroupIdentification(projectId, id))],
            row.PlayerUserId is null
                ? null
                : new PlayerContactsEntry(
                    new UserDisplayName(
                        new UserFullName(
                            PrefferedName.FromOptional(row.PrefferedName),
                            BornName.FromOptional(row.BornName),
                            SurName.FromOptional(row.SurName),
                            FatherName.FromOptional(row.FatherName)),
                        new Email(row.Email)),
                    row.Email,
                    row.Vk,
                    row.Telegram)))];
    }

    public async Task<CharacterInfo?> GetCharacterInfoOrDefault(CharacterIdentification characterId)
    {
        var characterIntId = characterId.CharacterId;
        var result = await GetCoreAsync(characterId.ProjectId, character => character.CharacterId == characterIntId);
        return result.SingleOrDefault();
    }

    public async Task<CharacterInfo?> GetCharacterInfoOrDefault(
        CharacterIdentification characterId,
        ProjectInfo projectInfo)
    {
        var characterIntId = characterId.CharacterId;
        var result = await loader.LoadAsync(projectInfo, character => character.CharacterId == characterIntId);
        return result.SingleOrDefault();
    }

    public async Task<IReadOnlyCollection<CharacterInfo>> GetCharacterInfos(
        IReadOnlyCollection<CharacterIdentification> characterIds)
    {
        if (characterIds.Count == 0)
        {
            return [];
        }

        var projectId = characterIds.EnsureSameProject().First().ProjectId;
        var characterIntIds = characterIds.Select(c => c.CharacterId).ToArray();

        return await GetCoreAsync(projectId, character => characterIntIds.Contains(character.CharacterId));
    }

    public async Task<IReadOnlyCollection<CharacterInfo>> GetCharacterInfosByClaims(
        IReadOnlyCollection<ClaimIdentification> claimIds)
    {
        if (claimIds.Count == 0)
        {
            return [];
        }

        var projectId = claimIds.EnsureSameProject().First().ProjectId;
        var claimIntIds = claimIds.Select(c => c.ClaimId).ToArray();

        return await GetCoreAsync(projectId, character => character.Claims.Any(claim => claimIntIds.Contains(claim.ClaimId)));
    }

    public async Task<IReadOnlyCollection<CharacterInfo>> GetCharacterInfosByPlayer(
        ProjectIdentification projectId,
        UserIdentification playerId,
        ClaimStatusSpec claimStatusSpec)
    {
        Expression<Func<Claim, bool>> claimPredicate = PredicateBuilder.New(ClaimPredicates.GetForUser(playerId))
            .And(ClaimPredicates.GetClaimStatusPredicate(claimStatusSpec));

        return await GetCoreAsync(projectId, character => character.Claims.Any(claim => claimPredicate.Invoke(claim)));
    }

    public async Task<IReadOnlyCollection<CharacterInfo>> GetCharacterInfosByGroups(
        ProjectIdentification projectId,
        IReadOnlyCollection<CharacterGroupIdentification> groupIds,
        CharacterStatusSpec spec = CharacterStatusSpec.Any)
    {
        if (groupIds.Count == 0)
        {
            return [];
        }

        return await GetCoreAsync(
            projectId,
            PredicateBuilder.New(CharacterPredicates.ByGroup(groupIds)).And(CharacterPredicates.ByStatus(spec)));
    }

    public async Task<DateTime?> GetLastUpdatedAt(ProjectIdentification projectId, CharacterStatusSpec spec)
    {
        var statusPredicate = CharacterPredicates.ByStatus(spec);
        return await ctx.Set<Character>().AsNoTracking().AsExpandable()
            .Where(character => character.ProjectId == projectId.Value)
            .Where(character => statusPredicate.Invoke(character))
            .MaxAsync(character => (DateTime?)character.UpdatedAt);
    }

    public async Task<IReadOnlyCollection<CharacterInfo>> GetAllCharacterInfos(
        ProjectIdentification projectId,
        CharacterStatusSpec spec = CharacterStatusSpec.Any)
        => await GetCoreAsync(projectId, CharacterPredicates.ByStatus(spec));

    private async Task<IReadOnlyCollection<CharacterInfo>> GetCoreAsync(
        ProjectIdentification projectId,
        Expression<Func<Character, bool>> predicate)
    {
        // Метаданные проекта берутся из своего репозитория (за ним в Portal стоит кеш запроса).
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);

        return await loader.LoadAsync(projectInfo, predicate);
    }
}
