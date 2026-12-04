using System.Collections.Immutable;
using JoinRpg.DataModel.Finances;
using JoinRpg.DataModel.Projects;
using JoinRpg.DomainTypes.Advertisement;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.ProjectMetadata.Payments;
using JoinRpg.Helpers;
using LinqKit;

namespace JoinRpg.Dal.Impl.Repositories;

internal class ProjectRepository(MyDbContext ctx) : GameRepositoryImplBase(ctx), IProjectRepository
{
    // Проекты без обновлений за этот срок не рекламируем — мастера их забросили.
    private const int AdvertisementStaleThresholdDays = 14;

    private IQueryable<Project> AllProjects => Ctx.ProjectsSet.AsExpandable();

    public Task<Project> GetProjectAsync(int project) => AllProjects.SingleOrDefaultAsync(p => p.ProjectId == project);

    public async Task<Project> GetProjectForMarkdownRendering(ProjectIdentification projectId)
    {
        // Директивы %список/%контакты печатают игрока персонажа, то есть ходят по
        // ApprovedClaim.Player (а для контактов — и по Extra). Без этих Include EF6 тянул их
        // по одному на персонажа: на публичной странице персонажа это давало до 28 запросов
        // в Claims за анонимный заход (#4992).
        await Ctx.ProjectsSet
            .Include(p => p.CharacterGroups)
            .Include(p => p.Characters.Select(c => c.Claims))
            .Include(p => p.Characters.Select(c => c.ApprovedClaim!.Player.Extra))
            .Where(p => p.ProjectId == projectId.Value)
            .LoadAsync();

        return await Ctx.ProjectsSet.SingleAsync(p => p.ProjectId == projectId.Value);
    }


    public async Task<CharacterGroup?> GetGroupAsync(CharacterGroupIdentification characterGroupId)
    {
        return
          await Ctx.Set<CharacterGroup>()
            .Include(cg => cg.Project)
            .SingleOrDefaultAsync(cg => cg.CharacterGroupId == characterGroupId.CharacterGroupId && cg.ProjectId == characterGroupId.ProjectId);
    }

    public async Task<CharacterGroup?> LoadGroupWithTreeAsync(int projectId, int? characterGroupId)
    {
        await LoadProjectCharactersAndGroups(projectId);
        await LoadMasters(projectId);
        await LoadProjectClaims(projectId);
        await LoadProjectFields(projectId);

        var project = await Ctx.ProjectsSet
          .Include(p => p.Details)
          .SingleOrDefaultAsync(p => p.ProjectId == projectId);

        if (characterGroupId != null)
        {
            return project.CharacterGroups.SingleOrDefault(
              cg => cg.CharacterGroupId == characterGroupId);
        }
        else
        {
            return project.RootGroup;
        }
    }

    public async Task<IList<CharacterGroup>> LoadGroups(IReadOnlyCollection<CharacterGroupIdentification> groupIds)
    {
        if (groupIds.Count == 0)
        {
            return [];
        }
        (var projectId, var ids) = EnsureSingleProject(groupIds);
        return await Ctx.Set<CharacterGroup>().Where(cg => cg.ProjectId == projectId && ids.Contains(cg.CharacterGroupId)).ToListAsync();
    }

    public Task<Project> GetProjectWithFinances(int projectid)
      => Ctx.ProjectsSet.Include(f => f.Claims)
        .Include(f => f.FinanceOperations)
        .Include(p => p.FinanceOperations.Select(fo => fo.Comment.Author))
        .SingleOrDefaultAsync(p => p.ProjectId == projectid);

    public Task<Project> GetProjectForFinanceSetup(int projectid)
      => Ctx.ProjectsSet.Include(f => f.PaymentTypes)
        .Include(p => p.Details)
        .Include(p => p.ProjectAcls)
        .Include(p => p.ProjectFeeSettings)
        .Include(p => p.FinanceOperations)
        .SingleOrDefaultAsync(p => p.ProjectId == projectid);

    public Task<Guid?> GetMasterExportToken(ProjectIdentification projectId, UserIdentification userId)
      => Ctx.Set<ProjectAcl>()
        // Снятый мастер (ADR019) токена не получает: SummaryByMaster его и не пустит
        .Where(acl => acl.ProjectId == projectId.Value && acl.UserId == userId.Value && acl.Status == ProjectAclStatus.Active)
        .Select(acl => (Guid?)acl.Token)
        .SingleOrDefaultAsync();

    public Task<bool> IsActiveMasterExportToken(ProjectIdentification projectId, Guid token)
      => Ctx.Set<ProjectAcl>()
        .AnyAsync(acl => acl.ProjectId == projectId.Value && acl.Token == token && acl.Status == ProjectAclStatus.Active);

    public async Task<IReadOnlyDictionary<ProjectIdentification, DateOnly>> GetLastUpdateDates(
        IReadOnlyCollection<ProjectIdentification> projectIds)
    {
        var dateTimes = await GetLastUpdateDateTimes(projectIds.Select(id => id.Value).ToArray());
        return dateTimes.ToDictionary(
            pair => new ProjectIdentification(pair.Key),
            pair => DateOnly.FromDateTime(pair.Value));
    }

    // Точные даты последнего обновления только для указанных проектов (#6352).
    // Проекты без строк активности в словарь не попадают (семантика inner join).
    private async Task<Dictionary<int, DateTime>> GetLastUpdateDateTimes(int[] projectIds)
    {
        if (projectIds.Length == 0)
        {
            return [];
        }

        var rows = await GetProjectWithLastUpdateQuery(projectIds).ToListAsync();
        return rows.ToDictionary(row => row.ProjectId, row => row.LastUpdated);
    }

    public async Task<IReadOnlyCollection<ProjectWithUpdateDateDto>> GetStaleProjects(
        DateTime inActiveSince)
    {
        // Фаза 1: активные незаблокированные проекты без свежей активности — NOT EXISTS
        // вместо агрегации MAX по шести таблицам целиком (#6352).
        // Заблокированный проект (ADR023) не заброшен: его восстанавливают, джоба закрытия его не трогает.
        var candidates = await AllProjects
            .Where(p => p.Active && !p.IsBlocked)
            .Where(p => !UpdatedSince(inActiveSince).Invoke(p))
            .Select(p => new { p.ProjectId, p.ProjectName })
            .ToListAsync();

        // Фаза 2: точные даты только для кандидатов. Между фазами проект может получить
        // свежую активность — тогда LastUpdated будет >= inActiveSince; потребители это
        // переживают (джоба закрытия перепроверяет дату через ProjectStaleDateCalculator).
        var lastUpdated = await GetLastUpdateDateTimes(candidates.Select(c => c.ProjectId).ToArray());

        return [.. candidates
            .Where(c => lastUpdated.ContainsKey(c.ProjectId))
            .Select(c => new ProjectWithUpdateDateDto
            {
                ProjectId = c.ProjectId,
                ProjectName = c.ProjectName,
                LastUpdated = lastUpdated[c.ProjectId],
            })
            .OrderBy(x => x.LastUpdated)];
    }

    public async Task<IReadOnlyCollection<ProjectWithUpdateDateDto>> GetBlockedProjects()
    {
        // Фаза 1: заблокированные проекты с датой КогдаИгры (#6352).
        // Сортировка по имени — в SQL (collation БД), как в прежнем однозапросном варианте.
        var candidates = await AllProjects
            .Where(p => p.IsBlocked)
            .OrderBy(p => p.ProjectName)
            .Select(p => new
            {
                p.ProjectId,
                p.ProjectName,
                // Берём дату наиболее поздней активной карточки КогдаИгры; null = не привязана.
                KogdaIgraGameDate = Ctx.Set<KogdaIgraGame>()
                    .Where(ki => ki.Active && ki.Projects.Any(kp => kp.ProjectId == p.ProjectId))
                    .Max(ki => (DateTime?)ki.Begin),
            })
            .ToListAsync();

        // Фаза 2: точные даты только для кандидатов.
        var lastUpdated = await GetLastUpdateDateTimes(candidates.Select(c => c.ProjectId).ToArray());

        return [.. candidates
            .Where(c => lastUpdated.ContainsKey(c.ProjectId))
            .Select(c => new ProjectWithUpdateDateDto
            {
                ProjectId = c.ProjectId,
                ProjectName = c.ProjectName,
                LastUpdated = lastUpdated[c.ProjectId],
                KogdaIgraGameDate = c.KogdaIgraGameDate,
            })];
    }

    public async Task<IReadOnlyCollection<FormerMasterCandidate>> GetFormerMasterCandidates()
    {
        // Следы мастерства, которые пережили физическое удаление ACL:
        // 1. Комментарии в заявках «как мастер» (IsCommentByPlayer пишется в момент создания). Только заявки:
        //    обсуждения форума тоже CommentDiscussion, но мастерство там не фиксируется.
        var fromComments =
            from claim in Ctx.ClaimSet
            from comment in claim.CommentDiscussion.Comments
            where !comment.IsCommentByPlayer
            select new { claim.ProjectId, UserId = comment.AuthorUserId };

        // 2. Касса мастера — тип оплаты, на который игроки платят ему лично (по нему же идут финансовые
        //    операции). Онлайн-оплаты оформлены на служебного пользователя — это не мастер.
        var fromPaymentTypes =
            from paymentType in Ctx.Set<PaymentType>()
            where paymentType.TypeKind != PaymentTypeKind.Online && paymentType.TypeKind != PaymentTypeKind.OnlineSubscription
            select new { paymentType.ProjectId, paymentType.UserId };

        // 3. Переводы между мастерами: отправитель, получатель, кто создал и кто менял.
        var transfers = Ctx.Set<MoneyTransfer>();
        var fromTransfers =
            transfers.Select(t => new { t.ProjectId, UserId = t.SenderId })
            .Concat(transfers.Select(t => new { t.ProjectId, UserId = t.ReceiverId }))
            .Concat(transfers.Select(t => new { t.ProjectId, UserId = t.CreatedById }))
            .Concat(transfers.Select(t => new { t.ProjectId, UserId = t.ChangedById }));

        // 4. Авторство персонажей и групп: кто создал и кто последним менял. Админы правят чужие проекты
        //    через admin-bypass (ADR009), а робот джоб — тоже админ, поэтому админов здесь не берём.
        var admins = Ctx.Set<UserAuthDetails>().Where(auth => auth.IsAdmin);

        //    Группы пишут только операции с мастерским доступом.
        var groups = Ctx.Set<CharacterGroup>();
        var fromGroups =
            groups.Select(g => new { g.ProjectId, UserId = g.CreatedById })
            .Concat(groups.Select(g => new { g.ProjectId, UserId = g.UpdatedById }))
            .Where(trace => !admins.Any(auth => auth.UserId == trace.UserId));

        //    Персонажа штатно пишет и игрок: создание персонажа из слота при принятии заявки, правка полей
        //    в заявке, отзыв заявки. Исключаем любого, у кого есть заявка в проекте, а не только на этого
        //    персонажа: заявку переносят на другого персонажа, а авторство на старом остаётся.
        var characters = Ctx.Set<Character>();
        var fromCharacters =
            characters.Select(c => new { c.ProjectId, UserId = c.CreatedById })
            .Concat(characters.Select(c => new { c.ProjectId, UserId = c.UpdatedById }))
            .Where(trace => !admins.Any(auth => auth.UserId == trace.UserId))
            .Where(trace => !Ctx.ClaimSet.Any(claim => claim.ProjectId == trace.ProjectId && claim.PlayerUserId == trace.UserId));

        var query =
            (from trace in fromComments.Concat(fromPaymentTypes).Concat(fromTransfers).Concat(fromGroups).Concat(fromCharacters)
             where !Ctx.Set<ProjectAcl>().Any(acl => acl.ProjectId == trace.ProjectId && acl.UserId == trace.UserId)
             select trace)
            .Distinct();

        var pairs = await query.ToListAsync();
        return [.. pairs.Select(p => new FormerMasterCandidate(new ProjectIdentification(p.ProjectId), new UserIdentification(p.UserId)))];
    }

    private class ProjectUpdateDateDto
    {
        public required int ProjectId { get; set; }
        public required DateTime LastUpdated { get; set; }
    }

    private IQueryable<ProjectUpdateDateDto> GetProjectWithLastUpdateQuery(IReadOnlyCollection<int>? projectIds = null)
    {
        var commentQuery = GetLastUpdateQuery<Comment>(comment => comment.LastEditTime, projectIds);
        var characterQuery = GetLastUpdateQuery<Character>(character => character.UpdatedAt, projectIds);
        var characterGroupQuery = GetLastUpdateQuery<CharacterGroup>(group => group.UpdatedAt, projectIds);
        var plotQuery = GetLastUpdateQuery<PlotFolder>(pf => pf.ModifiedDateTime, projectIds);
        var plotElementQuery = GetLastUpdateQuery<PlotElement>(pe => pe.ModifiedDateTime, projectIds);
        var claimQuery = GetLastUpdateQuery<Claim>(pfs => pfs.LastUpdateDateTime, projectIds);

        return
            from updated in
                commentQuery
                    .Union(characterQuery)
                    .Union(characterGroupQuery)
                    .Union(plotQuery)
                    .Union(plotElementQuery)
                    .Union(claimQuery)
            group updated by updated.ProjectId
            into gr
            select new ProjectUpdateDateDto()
            {
                ProjectId = gr.Key,
                LastUpdated = gr.Max(g => g.LastUpdated),
            };
    }

    private IQueryable<ProjectUpdateDateDto> GetLastUpdateQuery<T>(
        Expression<Func<T, DateTime>> lastUpdateExpression,
        IReadOnlyCollection<int>? projectIds) where T : class, IProjectEntity
    {
        var entities = Ctx.Set<T>().AsExpandable();
        if (projectIds is not null)
        {
            // Фильтр до группировки (#6352): агрегируем только строки нужных проектов,
            // а не всю таблицу.
            entities = entities.Where(e => projectIds.Contains(e.ProjectId));
        }
        return from entity in entities
               group entity by entity.ProjectId
            into gr
               select new ProjectUpdateDateDto
               {
                   ProjectId = gr.Key,
                   LastUpdated = gr.Max(g => lastUpdateExpression.Invoke(g)),
               };
    }

    public async Task<ICollection<Character>> GetCharacterByGroups(IReadOnlyCollection<CharacterGroupIdentification> characterGroupIdentifications)
    {
        if (characterGroupIdentifications.Count == 0)
        {
            return [];
        }

        return await Ctx.Set<Character>()
            .Include(c => c.Claims)
            .Include(c => c.ApprovedClaim!.Player.Extra)
            .Include(c => c.ApprovedClaim!.Player.ExternalLogins)
            .Where(CharacterPredicates.ByGroup(characterGroupIdentifications))
            .ToListAsync();
    }

    async Task<ProjectPersonalizedInfo[]> IProjectRepository.GetPersonalizedProjectsBySpecification(PersonalizedProjectListSpecification projectListSpecification)
    {
        var filterPredicate = ProjectPredicates.BySpecification(projectListSpecification);
        return await GetProjectPersonalizedListInternal(projectListSpecification.PersonalizeForUser, filterPredicate);
    }

    async Task<ProjectShortInfo[]> IProjectRepository.GetProjectsBySpecification(ProjectListSpecification projectListSpecification)
    {
        if (projectListSpecification.Criteria == ProjectListCriteria.KogdaIgraMissing)
        {
            return await GetKogdaIgraMissingGames();
        }
        var filterPredicate = ProjectPredicates.BySpecification(projectListSpecification);
        return await GetProjectListInternal(filterPredicate);
    }

    Task<bool> IProjectRepository.HasActiveProjects() => AllProjects.AnyAsync(p => p.Active);

    private async Task<ProjectShortInfo[]> GetKogdaIgraMissingGames()
    {
        var now = DateTime.Now;

        // Фаза 1 (#6352): SQL-часть предиката + дата конца последней активной КИ-игры,
        // без агрегации дат по таблицам активности.
        var candidates = await AllProjects
            .Where(KogdaIgraMissingGamesPredicate.SqlPart(now))
            .Select(p => new
            {
                p.ProjectId,
                MaxActiveGameEnd = p.KogdaIgraGames.Where(g => g.Active).Max(g => (DateTime?)g.End),
            })
            .ToListAsync();

        // Фаза 2: точные даты активности только для кандидатов; проекты без строк активности
        // отпадают (семантика inner join прежнего запроса).
        var lastUpdated = await GetLastUpdateDateTimes(candidates.Select(c => c.ProjectId).ToArray());

        var ids = candidates
            .Where(c => lastUpdated.ContainsKey(c.ProjectId))
            .Where(c => c.MaxActiveGameEnd is null
                || KogdaIgraMissingGamesPredicate.NeedsBindingAfterGame(lastUpdated[c.ProjectId], c.MaxActiveGameEnd.Value))
            .Select(c => c.ProjectId)
            .ToArray();

        if (ids.Length == 0)
        {
            return [];
        }

        var projection = GetProjectListProjection();
        var result = await AllProjects
            // SqlPart перепроверяем: между фазами проект мог получить актуальную КИ-привязку.
            .Where(KogdaIgraMissingGamesPredicate.SqlPart(now))
            .Where(p => ids.Contains(p.ProjectId))
            .Select(p => projection.Invoke(p))
            .ToListAsync();

        return [.. result.Select(BuildProjectShortInfo)];
    }

    private IQueryable<Project> PublicOpenProjects =>
        AllProjects
            .Where(ProjectPredicates.Status(ProjectLifecycleStatus.ActiveClaimsOpen))
            .Where(ProjectPredicates.Public());

    // Проект обновлялся с момента threshold, если свежая строка есть хотя бы в одной из шести
    // таблиц активности. EXISTS вместо агрегации MAX по всем таблицам (#6352): MAX >= t
    // эквивалентно EXISTS(строка >= t), включая проекты совсем без строк активности.
    private Expression<Func<Project, bool>> UpdatedSince(DateTime threshold) =>
        p =>
            p.Claims.Any(c => c.LastUpdateDateTime >= threshold)
            || p.Characters.Any(c => c.UpdatedAt >= threshold)
            || p.CharacterGroups.Any(g => g.UpdatedAt >= threshold)
            || p.PlotFolders.Any(pf => pf.ModifiedDateTime >= threshold)
            || Ctx.Set<PlotElement>().Any(pe => pe.ProjectId == p.ProjectId && pe.ModifiedDateTime >= threshold)
            || Ctx.Set<Comment>().Any(cm => cm.ProjectId == p.ProjectId && cm.LastEditTime >= threshold);

    private static ProjectAdvertisementCandidate ToAdvertisementCandidate(int projectId, string projectName, int activeClaimsCount, int advertisementCount) =>
        new(new ProjectIdentification(projectId), new ProjectName(projectName), activeClaimsCount, advertisementCount);

    async Task<IReadOnlyCollection<ProjectAdvertisementCandidate>> IProjectRepository.GetPublicProjectsOpenForHotRoleAdvertisement(IReadOnlySet<Region>? regions)
    {
        var activeClaimPredicate = ClaimPredicates.GetClaimStatusPredicate(ClaimStatusSpec.Active);
        var staleThreshold = DateTime.UtcNow.AddDays(-AdvertisementStaleThresholdDays);

        var projects = PublicOpenProjects
                        .Where(ProjectPredicates.HasFutureKogdaIgraGame())
                        .Where(p => p.Characters.AsQueryable().Any(CharacterPredicates.Hot()));
        if (regions is not null)
        {
            projects = projects.Where(ProjectPredicates.HasFutureOkKogdaIgraGameInRegions(regions));
        }

        var query = from project in projects
                    where UpdatedSince(staleThreshold).Invoke(project)
                    select new
                    {
                        project.ProjectId,
                        project.ProjectName,
                        ActiveClaimsCount = project.Claims.Count(claim => activeClaimPredicate.Invoke(claim)),
                        AdvertisementCount = Ctx.AdvertisementLogEntriesSet.Count(e =>
                            e.ProjectId == project.ProjectId && e.Status == (int)AdvertisementLogStatus.Sent),
                    };

        var result = await query.ToListAsync();

        return [.. result.Select(x => ToAdvertisementCandidate(x.ProjectId, x.ProjectName, x.ActiveClaimsCount, x.AdvertisementCount))];
    }

    async Task<IReadOnlyCollection<ProjectAdvertisementCandidate>> IProjectRepository.GetPublicProjectsOpenedForClaimsInLastWeek(IReadOnlySet<Region>? regions)
    {
        var weekAgo = DateTime.UtcNow.AddDays(-7);
        var activeClaimPredicate = ClaimPredicates.GetClaimStatusPredicate(ClaimStatusSpec.Active);
        var staleThreshold = DateTime.UtcNow.AddDays(-AdvertisementStaleThresholdDays);

        // Ранжирование между собой — вне репозитория, той же формулой, что и для горячих ролей
        // (AdvertisementGameRanking), поэтому здесь порядок не важен.
        var projects = PublicOpenProjects.Where(p => p.ClaimsOpenedDate >= weekAgo);
        if (regions is not null)
        {
            projects = projects.Where(ProjectPredicates.HasFutureOkKogdaIgraGameInRegions(regions));
        }

        var query = from project in projects
                    where UpdatedSince(staleThreshold).Invoke(project)
                    select new
                    {
                        project.ProjectId,
                        project.ProjectName,
                        ActiveClaimsCount = project.Claims.Count(claim => activeClaimPredicate.Invoke(claim)),
                        AdvertisementCount = Ctx.AdvertisementLogEntriesSet.Count(e =>
                            e.ProjectId == project.ProjectId && e.Status == (int)AdvertisementLogStatus.Sent),
                    };

        var result = await query.ToListAsync();

        return [.. result.Select(x => ToAdvertisementCandidate(x.ProjectId, x.ProjectName, x.ActiveClaimsCount, x.AdvertisementCount))];
    }

    Task<ProjectPersonalizedInfo[]> IProjectRepository.GetProjectsByIds(UserIdentification? userId, ProjectIdentification[] ids)
    {
        var idArray = ids.Select(id => id.Value).ToArray();
        return GetProjectPersonalizedListInternal(userId, project => idArray.Contains(project.ProjectId));
    }
    private async Task<ProjectShortInfo[]> GetProjectListInternal(Expression<Func<Project, bool>> filterPredicate)
    {

        var projection = GetProjectListProjection();

        var query = from project in AllProjects
                    where filterPredicate.Invoke(project)
                    select projection.Invoke(project);

        var result = await query.ToListAsync();

        return [.. result.Select(BuildProjectShortInfo)];
    }

    private static ProjectShortInfo BuildProjectShortInfo(ProjectListProjection x)
    {
        var kiGames = x.KogdaIgraGames.Select(KogdaIgraRepository.TryConvert).WhereNotNull().ToList();
        return new ProjectShortInfo(
                    new(x.ProjectId),
                    ProjectLoaderCommon.CreateStatus(x.Active, x.IsAcceptingClaims, x.IsBlocked),
                    x.PublishPlot,
                    new(x.ProjectName),
                    x.ActiveClaimsCount,
                    KiLinks:
                        (x.DisableKogdaIgraMapping, kiGames.Count) switch
                        {
                            (true, _) => [],
                            (false, 0) => null,
                            (false, _) => kiGames,
                        }
                    );
    }

    private static Expression<Func<Project, ProjectListProjection>> GetProjectListProjection()
    {
        var activeClaimPredicate = ClaimPredicates.GetClaimStatusPredicate(ClaimStatusSpec.Active);
        return project => new ProjectListProjection
        {
            ProjectId = project.ProjectId,
            ProjectName = project.ProjectName,
            IsAcceptingClaims = project.IsAcceptingClaims,
            PublishPlot = project.Details.PublishPlot,
            Active = project.Active,
            IsBlocked = project.IsBlocked,
            ActiveClaimsCount = project.Claims.Count(claim => activeClaimPredicate.Invoke(claim)),
            KogdaIgraGames = project.KogdaIgraGames.Where(x => x.Active),
            DisableKogdaIgraMapping = project.Details.DisableKogdaIgraMapping
        };
    }

    private async Task<ProjectPersonalizedInfo[]> GetProjectPersonalizedListInternal(UserIdentification? userId, Expression<Func<Project, bool>> filterPredicate)
    {
        var masterPredicate = userId is null ? project => false : ProjectPredicates.MasterAccess(userId);
        var claimPredicate = userId is null ? project => false : ProjectPredicates.HasActiveClaim(userId);

        var activeClaimPredicate = ClaimPredicates.GetClaimStatusPredicate(ClaimStatusSpec.Active);

        var query = from project in AllProjects
                    where filterPredicate.Compile()(project)
                    select new
                    {
                        project.ProjectId,
                        project.ProjectName,
                        project.IsAcceptingClaims,
                        project.Details.PublishPlot,
                        project.Active,
                        project.IsBlocked,
                        IAmMaster = masterPredicate.Compile()(project),
                        HasMyClaims = claimPredicate.Compile()(project),
                        ActiveClaimsCount = project.Claims.Count(claim => activeClaimPredicate.Invoke(claim)),
                        LastKogdaIgraId = (int?)project.KogdaIgraGames.Where(x => x.Active).OrderByDescending(x => x.KogdaIgraGameId).FirstOrDefault()!.KogdaIgraGameId,
                        project.Details.IsPublicProject
                    };

        var result = await query.ToListAsync();

        return [.. result.Select(x => new ProjectPersonalizedInfo(
            new(x.ProjectId),
            ProjectLoaderCommon.CreateStatus(x.Active, x.IsAcceptingClaims, x.IsBlocked),
            x.PublishPlot,
            new(x.ProjectName),
            x.ActiveClaimsCount,
            x.HasMyClaims,
            x.IAmMaster,
            KogdaIgraIdentification.FromOptional(x.LastKogdaIgraId),
            x.IsPublicProject
            ))];
    }

    private static (ProjectIdentification, IReadOnlyCollection<int>) EnsureSingleProject(IReadOnlyCollection<CharacterGroupIdentification> groupIds)
    {
        var projectId = groupIds.First().ProjectId;
        List<int> ids = new List<int>(groupIds.Count);
        foreach (var g in groupIds)
        {
            if (g.ProjectId != projectId)
            {
                throw new ArgumentException("Нельзя смешивать разные проекты в запросе!", nameof(groupIds));
            }
            ids.Add(g.CharacterGroupId);
        }

        return (projectId, ids);
    }

    private class ProjectListProjection
    {
        public required int ProjectId { get; set; }
        public required string ProjectName { get; set; }
        public required bool IsAcceptingClaims { get; set; }
        public required bool PublishPlot { get; set; }
        public required bool Active { get; set; }
        public required bool IsBlocked { get; set; }
        public required int ActiveClaimsCount { get; set; }
        public required IEnumerable<KogdaIgraGame> KogdaIgraGames { get; set; }
        public required bool DisableKogdaIgraMapping { get; set; }
    }
}
