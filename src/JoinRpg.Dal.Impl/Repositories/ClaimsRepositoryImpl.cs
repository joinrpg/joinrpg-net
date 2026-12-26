using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Data.Interfaces.Claims;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.Interfaces;
using LinqKit;

namespace JoinRpg.Dal.Impl.Repositories;

internal class ClaimsRepositoryImpl(MyDbContext ctx) : GameRepositoryImplBase(ctx), IClaimsRepository
{
    public Task<IReadOnlyCollection<Claim>> GetClaims(int projectId, ClaimStatusSpec status) => GetClaimsImpl(projectId, status, claim => true);

    private async Task<IReadOnlyCollection<Claim>> GetClaimsImpl(int projectId, ClaimStatusSpec status, Expression<Func<Claim, bool>> predicate)
    {
        await LoadProjectFields(projectId);
        await LoadProjectGroups(projectId);
        await LoadMasters(projectId);

        var predicateBuilder = PredicateBuilder.New<Claim>()
            .And(claim => claim.ProjectId == projectId)
            .And(predicate)
            .And(ClaimPredicates.GetClaimStatusPredicate(status));

        return await GetClaimsImpl(predicateBuilder);
    }

    private async Task<IReadOnlyCollection<Claim>> GetClaimsImpl(Expression<Func<Claim, bool>> predicate)
    {
        return await Ctx
          .ClaimSet
          .Include(c => c.Player.Extra)
          .Include(c => c.FinanceOperations)
          .Include(c => c.Character)
          // Права на заявку смотрят на утверждённую заявку персонажа (AccessArgumentsFactory).
          // В списке отклонённых это чаще всего чужая заявка, которой нет в выборке, — без
          // Include она догружалась бы лениво на каждую строку (#5221).
          .Include(c => c.Character.ApprovedClaim)
          .Where(predicate)
          .ToListAsync();
    }


    public Task<IReadOnlyCollection<Claim>> GetClaimsForMaster(int projectId, int userId, ClaimStatusSpec status) => GetClaimsImpl(projectId, status, ClaimPredicates.GetResponsible(userId));

    public Task<Claim?> GetClaim(ClaimIdentification claimId) => GetClaimImpl(e => e.ClaimId == claimId.ClaimId && e.ProjectId == claimId.ProjectId.Value);

    public async Task<IReadOnlyCollection<ClaimCountByMaster>> GetClaimsCountByMasters(int projectId, ClaimStatusSpec claimStatusSpec)
    {
        return await Ctx.Set<Claim>().Where(claim => claim.ProjectId == projectId)
          .Where(ClaimPredicates.GetClaimStatusPredicate(claimStatusSpec)).GroupBy(claim => claim.ResponsibleMasterUserId)
          .Select(grouping => new ClaimCountByMaster() { ClaimCount = grouping.Count(), MasterId = grouping.Key })
          .ToListAsync();
    }

    public async Task<IReadOnlyCollection<ClaimWithPlayer>> GetClaimHeadersWithPlayer(ProjectIdentification projectId, ClaimStatusSpec claimStatusSpec)
    {
        return await GetHeadersByPredicate(projectId, ClaimPredicates.GetClaimStatusPredicate(claimStatusSpec));
    }

    async Task<IReadOnlyCollection<ClaimWithPlayer>> IClaimsRepository.GetClaimHeadersWithPlayer(IReadOnlyCollection<ClaimIdentification> claimIds)
    {
        if (claimIds.Count == 0)
        {
            return [];
        }
        var projectId = claimIds.First().ProjectId;
        var idList = claimIds.EnsureSameProject().Select(c => c.ClaimId).ToArray();
        return await GetHeadersByPredicate(projectId, claim => idList.Contains(claim.ClaimId));
    }

    public async Task<IReadOnlyCollection<ClaimWithPlayer>> GetApprovedClaimHeadersWithoutAccommodation(ProjectIdentification projectId)
        => await GetHeadersByPredicate(
            projectId,
            claim => claim.ClaimStatus == ClaimStatus.Approved && claim.AccommodationRequest_Id == null);

    public async Task<IReadOnlyCollection<ClaimIdentification>> GetActiveClaimIdsWithoutAccommodation(ProjectIdentification projectId)
    {
        var predicate = PredicateBuilder.New<Claim>()
            .And(ClaimPredicates.GetForProject(projectId))
            .And(ClaimPredicates.GetClaimStatusPredicate(ClaimStatusSpec.Active))
            .And(claim => claim.AccommodationRequest_Id == null);

        var ids = await Ctx.ClaimSet
            .AsExpandable()
            .Where(predicate)
            .Select(claim => claim.ClaimId)
            .ToListAsync();

        return [.. ids.Select(id => new ClaimIdentification(projectId, id))];
    }

    public Task<IReadOnlyCollection<Claim>> GetClaimsForRoomType(int projectId, ClaimStatusSpec claimStatusSpec, int? roomTypeId)
    {
        if (roomTypeId != null)
        {
            return GetClaimsImpl(projectId,
                claimStatusSpec,
                claim => claim.AccommodationRequest!.AccommodationTypeId == roomTypeId);
        }
        else
        {
            return GetClaimsImpl(projectId,
                claimStatusSpec,
                claim => claim.AccommodationRequest == null);
        }
    }

    private async Task<Claim?> GetClaimImpl(Expression<Func<Claim, bool>> predicate)
    {
        return
            await
          Ctx.ClaimSet.Include(c => c.Project)
            .Include(c => c.Project.ProjectAcls)
            .Include(c => c.Character)
            .Include(c => c.Player)
            .Include(c => c.Player.Claims)
            .SingleOrDefaultAsync(predicate);
    }


    public async Task<Claim?> GetClaimWithDetails(ClaimIdentification claimId)
    {
        await LoadProjectFields(claimId.ProjectId);
        await LoadMasters(claimId.ProjectId);
        await LoadProjectGroups(claimId.ProjectId);

        return
          await
            // Комментарии сюда не входят: обсуждение страница заявки грузит доменным снимком (ADR026, шаг 8).
            // Все заявки проекта (LoadProjectClaims) тоже не грузим: из них странице был нужен только
            // игрок этой заявки.
            Ctx.ClaimSet
              .Include(c => c.Player)
              .Include(c => c.Character)
              .SingleOrDefaultAsync(e => e.ClaimId == claimId.ClaimId && e.ProjectId == claimId.ProjectId.Value);
    }

    public Task<IReadOnlyCollection<Claim>> GetClaimsForGroups(ProjectIdentification projectId, ClaimStatusSpec active, CharacterGroupIdentification[] characterGroupsIds)
    {
        return GetClaimsImpl(projectId, active, ClaimPredicates.GetInGroupPredicate(characterGroupsIds));
    }

    public async Task<IReadOnlyCollection<ClaimWithPlayer>> GetClaimsHeadersForPlayer(ProjectIdentification projectId, ClaimStatusSpec claimStatusSpec, UserIdentification userId)
    {
        var query = Ctx.ClaimSet
          .Where(ClaimPredicates.GetClaimStatusPredicate(claimStatusSpec))
          .Where(ClaimPredicates.GetForUser(userId))
          .Where(c => c.ProjectId == projectId);
        return await MapToClaimWithPlayer(query);
    }

    private async Task<IReadOnlyCollection<ClaimWithPlayer>> GetHeadersByPredicate(ProjectIdentification projectId, Expression<Func<Claim, bool>> predicate)
    {
        var query = Ctx.ClaimSet
              .Where(predicate)
              .Where(c => c.ProjectId == projectId);
        return await MapToClaimWithPlayer(query);
    }

    private static async Task<IReadOnlyCollection<ClaimWithPlayer>> MapToClaimWithPlayer(IQueryable<Claim> query)
    {
        var result = await query
          .Select(claim => new
          {
              claim.ProjectId,
              claim.PlayerUserId,
              claim.Character.CharacterName,
              claim.Player.Extra!.Nicknames,
              claim.Player.PrefferedName,
              claim.Player.SurName,
              claim.Player.BornName,
              claim.Player.FatherName,
              claim.ClaimId,
              claim.Player.Email,
              claim.Player.SelectedAvatarId,
              claim.ResponsibleMasterUserId,
              claim.CharacterId
          })
          .ToListAsync();

        return [.. result.Select(
            c => new ClaimWithPlayer
            {
                CharacterName = c.CharacterName,
                ClaimId = new (c.ProjectId, c.ClaimId),
                ExtraNicknames = c.Nicknames,
                ResponsibleMasterUserId = new( c.ResponsibleMasterUserId),
                Player = new UserInfoHeader(new (c.PlayerUserId),
                                new UserDisplayName(
                                    new UserFullName(
                                        PrefferedName.FromOptional(c.PrefferedName),
                                        BornName.FromOptional(c.BornName),
                                        SurName.FromOptional(c.SurName),
                                        FatherName.FromOptional(c.FatherName)
                                        ),
                                    new Email(c.Email)
                                    ),
                                AvatarIdentification.FromOptional(c.SelectedAvatarId)),
                CharacterId = new CharacterIdentification(c.ProjectId, c.CharacterId),
            }
            )];
    }

    public async Task<IReadOnlyCollection<ClaimSearchEntry>> GetClaimsForSearch(
        ProjectIdentification projectId, ClaimStatusSpec claimStatusSpec, UserIdentification? responsibleMasterId)
    {
        var predicate = PredicateBuilder.New<Claim>()
            .And(ClaimPredicates.GetForProject(projectId))
            .And(ClaimPredicates.GetClaimStatusPredicate(claimStatusSpec));

        if (responsibleMasterId is not null)
        {
            predicate = predicate.And(ClaimPredicates.GetResponsible(responsibleMasterId.Value));
        }

        var result = await Ctx.ClaimSet
            .AsExpandable()
            .Where(predicate)
            .Select(claim => new
            {
                claim.ClaimId,
                claim.CharacterId,
                claim.Character.CharacterName,
                ParentGroups = claim.Character.ParentGroupsImpl,
                claim.PlayerUserId,
                claim.Player.PrefferedName,
                claim.Player.Email,
                claim.Player.Extra!.Nicknames,
                claim.ClaimStatus,
                claim.ResponsibleMasterUserId,
                claim.CreateDate,
                claim.LastUpdateDateTime,
                claim.CommentDiscussionId,
            })
            .ToListAsync();

        return [.. result.Select(c => new ClaimSearchEntry(
            new ClaimIdentification(projectId, c.ClaimId),
            new CharacterIdentification(projectId, c.CharacterId),
            c.CharacterName,
            new UserIdentification(c.PlayerUserId),
            // ФИО в отображаемом имени не участвует, поэтому из БД его и не берём.
            new UserDisplayName(
                new UserFullName(PrefferedName.FromOptional(c.PrefferedName), null, null, null),
                new Email(c.Email)).DisplayName,
            c.Nicknames,
            c.ClaimStatus,
            new UserIdentification(c.ResponsibleMasterUserId),
            c.CreateDate,
            c.LastUpdateDateTime,
            new CommentDiscussionId(c.CommentDiscussionId),
            [.. c.ParentGroups._parentCharacterGroupIds.Select(id => new CharacterGroupIdentification(projectId, id))]))];
    }

    /// <summary>
    /// Непрочитанное по конкретным заявкам (ADR027 §4): тот же запрос, что по статусу проекта,
    /// но выборка ограничена переданными id — тяжёлый подзапрос обсуждения идёт ровно по ним.
    /// </summary>
    public async Task<Dictionary<CommentDiscussionId, int>> GetUnreadDiscussionsForClaims(IReadOnlyCollection<ClaimIdentification> claimIds, UserIdentification userId, bool hasMasterAccess)
    {
        if (claimIds.Count == 0)
        {
            return [];
        }
        var projectId = claimIds.First().ProjectId;
        var idList = claimIds.EnsureSameProject().Select(c => c.ClaimId).ToArray();

        var claims = Ctx.Set<Claim>()
            .AsExpandable()
            .Where(claim => claim.ProjectId == projectId.Value)
            .Where(claim => idList.Contains(claim.ClaimId));

        var unreadCount = CommentDiscussionPredicates.UnreadCount;

        var query =
            from claim in claims
            select
            new
            {
                claim.CommentDiscussionId,
                UnreadCommentsCount = unreadCount.Invoke(claim.CommentDiscussion, userId.Value, hasMasterAccess),
            };

        var rows = await query.ToListAsync();
        return rows.ToDictionary(x => new CommentDiscussionId(x.CommentDiscussionId), x => x.UnreadCommentsCount);
    }
    public async Task<Dictionary<CommentDiscussionId, int>> GetUnreadDiscussionsForClaims(int projectId, ClaimStatusSpec claimStatusSpec, int userId, bool hasMasterAccess)
    {
        var claims = Ctx.Set<Claim>()
            .AsExpandable()
            .Where(claim => claim.ProjectId == projectId)
          .Where(ClaimPredicates.GetClaimStatusPredicate(claimStatusSpec));

        var unreadCount = CommentDiscussionPredicates.UnreadCount;

        var query =
            from claim in claims
            select
            new
            {
                claim.CommentDiscussionId,
                UnreadCommentsCount = unreadCount.Invoke(claim.CommentDiscussion, userId, hasMasterAccess),
            };

        var rows = await query.ToListAsync();
        return rows.ToDictionary(x => new CommentDiscussionId(x.CommentDiscussionId), x => x.UnreadCommentsCount);
    }

    public async Task<Dictionary<CommentDiscussionId, int>> GetUnreadDiscussionsForPlayerClaims(UserIdentification playerId, UserIdentification viewerId)
    {
        var claims = Ctx.Set<Claim>()
            .AsExpandable()
            .Where(ClaimPredicates.GetForUser(playerId));

        var unreadCount = CommentDiscussionPredicates.UnreadCount;
        var masterAccess = ProjectPredicates.MasterAccess(viewerId);

        // Список кросспроектный: признак мастера смотрящего — свой у каждого проекта.
        var query =
            from claim in claims
            select
            new
            {
                claim.CommentDiscussionId,
                UnreadCommentsCount = unreadCount.Invoke(claim.CommentDiscussion, viewerId.Value, masterAccess.Invoke(claim.Project)),
            };

        var rows = await query.ToListAsync();
        return rows.ToDictionary(x => new CommentDiscussionId(x.CommentDiscussionId), x => x.UnreadCommentsCount);
    }

    public async Task<IReadOnlyCollection<Claim>> GetClaimsForPlayer(UserIdentification userId, ClaimStatusSpec status)
    {
        var predicateBuilder = PredicateBuilder.New<Claim>()
        .And(ClaimPredicates.GetForUser(userId))
        .And(ClaimPredicates.GetClaimStatusPredicate(status));

        return await Ctx
          .ClaimSet
          .Include(c => c.Player)
          .Include(c => c.FinanceOperations)
          .Include(c => c.Character)
          // Та же догрузка, что в GetClaimsImpl: отклонённая заявка игрока на роль, занятую другим.
          .Include(c => c.Character.ApprovedClaim)
          .Include(c => c.Project)
          .Where(predicateBuilder)
          .ToListAsync();
    }

    public async Task<IReadOnlyCollection<MyClaimShortInfo>> GetMyActiveClaimsInActiveProjects(UserIdentification userId)
    {
        var result = await Ctx.ClaimSet
            .AsExpandable()
            .Where(ClaimPredicates.GetMyActiveClaimsInActiveProjects(userId))
            .Select(claim => new
            {
                claim.ProjectId,
                claim.ClaimId,
                claim.Project.ProjectName,
                claim.Character.CharacterName,
            })
            .ToListAsync();

        return [.. result.Select(c => new MyClaimShortInfo(
            new ClaimIdentification(c.ProjectId, c.ClaimId),
            new ProjectName(c.ProjectName),
            c.CharacterName))];
    }

    public Task<IReadOnlyCollection<Claim>> GetClaimsForPlayer(ProjectIdentification projectId, UserIdentification userId, ClaimStatusSpec status)
    {
        var predicateBuilder = PredicateBuilder.New<Claim>()
            .And(ClaimPredicates.GetForUser(userId))
            .And(ClaimPredicates.GetForProject(projectId))
            .And(ClaimPredicates.GetClaimStatusPredicate(status));

        return GetClaimsImpl(predicateBuilder);
    }

    public Task<bool> HasRecentPlayerClaimOnCharacter(CharacterIdentification characterId, UserIdentification playerId, DateTime createdAfter)
    {
        var predicate = PredicateBuilder.New<Claim>()
            .And(ClaimPredicates.GetForUser(playerId))
            .And(ClaimPredicates.GetForProject(characterId.ProjectId))
            .And(ClaimPredicates.GetClaimStatusPredicate(ClaimStatusSpec.Active))
            .And(claim => claim.ClaimStatus != ClaimStatus.AddedByMaster)
            .And(claim => claim.CreateDate >= createdAfter)
            // Вторая половина условия — про автоприём: заявка со шаблона в том же запросе
            // переезжает на созданного из него персонажа, и по CharacterId она бы не нашлась.
            .And(claim => claim.CharacterId == characterId.CharacterId
                || (claim.Character.OriginalCharacterSlot != null
                    && claim.Character.OriginalCharacterSlot.CharacterId == characterId.CharacterId));

        return Ctx.ClaimSet.AsExpandable().AnyAsync(predicate);
    }

    public async Task<IReadOnlyCollection<ClaimWithPlayer>> GetClaimHeadersWithPlayer(IReadOnlyCollection<CharacterGroupIdentification> characterGroupsIds, ClaimStatusSpec spec)
    {
        var query = Ctx.ClaimSet
            .AsExpandable()
            .Where(ClaimPredicates.GetInGroupPredicate(characterGroupsIds))
            .Where(ClaimPredicates.GetClaimStatusPredicate(spec));

        return await MapToClaimWithPlayer(query);
    }

    /// <summary>
    /// Номера заявок игроков проекта — во всех статусах и без агрегатов (ADR028)
    /// </summary>
    public async Task<IReadOnlyCollection<PlayerClaimId>> GetClaimIdsForPlayers(ProjectIdentification projectId, IReadOnlyCollection<UserIdentification> userIds)
    {
        if (userIds.Count == 0)
        {
            return [];
        }

        var players = userIds.Select(userId => userId.Value).ToList();
        var predicate = PredicateBuilder.New<Claim>()
            .And(ClaimPredicates.GetForProject(projectId))
            .And(claim => players.Contains(claim.PlayerUserId));

        var result = await Ctx.ClaimSet
            .AsExpandable()
            .Where(predicate)
            .Select(claim => new { claim.PlayerUserId, claim.ClaimId })
            .ToListAsync();

        return [.. result.Select(claim => new PlayerClaimId(
            new UserIdentification(claim.PlayerUserId),
            new ClaimIdentification(projectId, claim.ClaimId)))];
    }

    /// <summary>
    /// Заявки, в чьём обсуждении лежат перечисленные комментарии, — одним запросом (ADR028)
    /// </summary>
    public async Task<IReadOnlyCollection<CommentClaimId>> GetClaimIdsByCommentIds(IReadOnlyCollection<int> commentIds)
    {
        if (commentIds.Count == 0)
        {
            return [];
        }

        var ids = commentIds.ToList();
        var result = await (
            from comment in Ctx.Set<Comment>()
            join claim in Ctx.Set<Claim>() on comment.CommentDiscussionId equals claim.CommentDiscussionId
            where ids.Contains(comment.CommentId)
            select new { comment.CommentId, claim.ProjectId, claim.ClaimId }).ToListAsync();

        return [.. result.Select(found => new CommentClaimId(
            found.CommentId,
            new ClaimIdentification(found.ProjectId, found.ClaimId)))];
    }
}
