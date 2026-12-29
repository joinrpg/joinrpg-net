using JoinRpg.Data.Interfaces.Claims;
using JoinRpg.DataModel;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.Services.Interfaces.ProjectAccess;
using JoinRpg.Services.Interfaces.Subscribe;

namespace JoinRpg.Services.Impl.Projects.Metadata;

internal class ProjectAccessService(
    IProjectPropsService projectPropsService,
    IClaimsRepository claimsRepository,
    IClaimService claimService,
    IGameSubscribeService gameSubscribeService,
    IProjectMetadataRepository projectMetadataRepository,
    ICurrentUserAccessor currentUserAccessor,
    ILogger<ProjectAccessService> logger) : IProjectAccessService
{
    public Task GrantAccess(GrantAccessRequest request)
        => GrantAccessCore(request, ProjectActiveRequirement.AllowBlocked, nameof(GrantAccess));

    private Task GrantAccessCore(GrantAccessRequest request, ProjectActiveRequirement activeRequirement, string operationName)
        => projectPropsService.ChangeProjectProperties(
            request.ProjectId,
            Permission.CanGrantRights,
            // В заблокированном проекте мастеров добавляют, чтобы было кому восстанавливать (ADR023).
            activeRequirement,
            request,
            ctx =>
            {
                var acl = ctx.Project.ProjectAcls.SingleOrDefault(a => a.UserId == ctx.Request.UserId);
                // У действующего мастера выдача прав профиль и ключи для внешних приложений не трогает.
                if (acl is null || !acl.IsActive)
                {
                    if (acl is null)
                    {
                        acl = new ProjectAcl
                        {
                            ProjectId = ctx.Project.ProjectId,
                            UserId = ctx.Request.UserId,
                            Project = ctx.Project,
                            Role = ctx.Request.Role.Value,
                        };
                        ctx.Project.ProjectAcls.Add(acl);
                    }
                    else
                    {
                        // Повторная выдача снятому мастеру — та же строка (ADR019, §1), профиль — из запроса.
                        // Так возвращает админа GrantFullAccess; из UI бывшего мастера возвращают правкой прав.
                        acl.Status = ProjectAclStatus.Active;
                        acl.Role = ctx.Request.Role.Value;
                    }
                    // Complex type EF6 не может быть null — пустое описание это пустой MarkdownDbValue.
                    acl.Description = new MarkdownDbValue(ctx.Request.Description?.Value);
                    acl.IsPublic = ctx.Request.IsPublic;
                    acl.ExternalKeys = ctx.Request.ExternalKeys;
                }
                acl.SetPermissions(ctx.Request.Permissions);
                KeepLastGranter(ctx.Project, acl);
            },
            operationName);

    public Task ChangeAccess(ChangeAccessRequest request)
        => projectPropsService.ChangeProjectProperties(
            request.ProjectId,
            Permission.CanGrantRights,
            ProjectActiveRequirement.AllowBlocked,
            request,
            ctx =>
            {
                var acl = ctx.Project.ProjectAcls.Single(a => a.UserId == ctx.Request.UserId);
                if (!acl.IsActive)
                {
                    // Бывшего мастера возвращают со страницы правки прав: та же строка, прежний профиль (ADR019, §1).
                    acl.Status = ProjectAclStatus.Active;
                }
                acl.SetPermissions(ctx.Request.Permissions);
                acl.ExternalKeys = ctx.Request.ExternalKeys;
                KeepLastGranter(ctx.Project, acl);
            });

    /// <summary>
    /// Последний с правом выдавать доступ не может его потерять: иначе в проекте некому будет назначать мастеров.
    /// </summary>
    private static void KeepLastGranter(Project project, ProjectAcl acl)
    {
        if (project.ProjectAcls.Where(a => a.IsActive).All(a => !a.CanGrantRights))
        {
            acl.CanGrantRights = true;
        }
    }

    public async Task RemoveAccess(ProjectIdentification projectId, UserIdentification userId, UserIdentification? newResponsibleMasterIdOrDefault)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);

        var requiredPermission = userId == currentUserAccessor.UserIdentification ? Permission.None : Permission.CanGrantRights;
        if (!currentUserAccessor.IsAdmin)
        {
            _ = projectInfo.RequestMasterAccess(currentUserAccessor, requiredPermission);
        }

        // Отказы проверяем до переназначения заявок: каждая заявка сохраняется отдельной операцией,
        // и отказ при снятии доступа ниже их уже не откатит (#5898). Внутри снятия проверки повторяются
        // по свежему Project — на случай гонки.
        if (!projectInfo.Masters.Any(m => m.UserId == userId))
        {
            throw new InvalidOperationException("Мастер уже снят с проекта."); // TODO[Localize]
        }
        if (!projectInfo.Masters.Any(m => m.UserId != userId && m.Permissions.Contains(Permission.CanGrantRights)))
        {
            throw new LastMasterWithGrantRightsException(projectId, userId);
        }

        var claims = await claimsRepository.GetClaimsForMaster(projectId, userId, ClaimStatusSpec.Any);
        var hasResponsibleGroups = projectInfo.GroupTree.ResponsibleMasterRules.Any(g => g.ResponsibleMasterId == userId);

        if (claims.Count > 0 || hasResponsibleGroups)
        {
            if (newResponsibleMasterIdOrDefault is null || newResponsibleMasterIdOrDefault == userId)
            {
                throw new MasterHasResponsibleException(projectId, userId);
            }

            _ = projectInfo.RequestMasterAccess(newResponsibleMasterIdOrDefault); // newResponsible must actually be a project master

            foreach (var claim in claims)
            {
                await claimService.SetResponsible(claim.GetId(), newResponsibleMasterIdOrDefault);
            }
        }

        await projectPropsService.ChangeProjectProperties(
            projectId,
            requiredPermission,
            ProjectActiveRequirement.AllowArchivedOrBlocked,
            (UserId: userId, NewResponsible: newResponsibleMasterIdOrDefault),
            ctx =>
            {
                // Заодно держит инвариант «у проекта остаётся хотя бы один действующий мастер» —
                // на нём стоят выбор ответственного по умолчанию и передача владения ниже.
                if (!ctx.Project.ProjectAcls.Any(a => a.IsActive && a.CanGrantRights && a.UserId != ctx.Request.UserId.Value))
                {
                    throw new LastMasterWithGrantRightsException(ctx.ProjectInfo.ProjectId, ctx.Request.UserId);
                }

                var acl = ctx.Project.ProjectAcls.Single(a => a.UserId == ctx.Request.UserId.Value && a.IsActive);

                foreach (var group in ctx.Project.CharacterGroups.Where(g => g.ResponsibleMasterUserId == ctx.Request.UserId.Value))
                {
                    group.ResponsibleMasterUserId = ctx.Request.NewResponsible?.Value;
                }

                if (acl.IsOwner)
                {
                    // Владение уходит тому, кто снимает (если это не сам владелец), иначе — действующему мастеру
                    // с наименьшим UserId. Снятым мастерам владение не передаётся. Админ сайта, не будучи
                    // мастером проекта, тоже попадает во вторую ветку.
                    var newOwner = ctx.Project.ProjectAcls.SingleOrDefault(a => a != acl && a.IsActive && a.UserId == ctx.CurrentUser.UserId)
                        ?? ctx.Project.ProjectAcls.Where(a => a != acl && a.IsActive).OrderBy(a => a.UserId).First();
                    newOwner.IsOwner = true;
                }

                // Мягкое удаление (ADR019, §1): строка остаётся историей. Права сбрасываются — защита в глубину
                // на случай проверки, которая забыла про статус, но спрашивает конкретное право.
                acl.Status = ProjectAclStatus.Removed;
                acl.IsOwner = false;
                acl.SetPermissions([]);
                // Ключи для внешних приложений — тоже выдача доступа, при возвращении их вводят заново.
                acl.ExternalKeys = [];
            });

        await gameSubscribeService.RemoveAllSubscriptions(projectId, userId);
    }

    public Task ChangeMasterProfile(ChangeMasterProfileRequest request)
        => projectPropsService.ChangeProjectProperties(
            request.ProjectId,
            // Свой профиль мастер правит сам, чужой — с правом выдавать доступ (ADR019, §7).
            request.UserId == currentUserAccessor.UserIdentificationOrDefault ? Permission.None : Permission.CanGrantRights,
            // Страница мастеров архивной игры — её «титры», их правят и после игры.
            ProjectActiveRequirement.AllowArchivedOrBlocked,
            request,
            ctx =>
            {
                var acl = ctx.Project.ProjectAcls.SingleOrDefault(a => a.UserId == ctx.Request.UserId.Value && a.IsActive)
                    ?? throw new InvalidOperationException("Мастер снят с проекта — его профиль больше не правится."); // TODO[Localize]
                acl.Role = ctx.Request.Role.Value;
                // Complex type EF6 не может быть null — пустое описание это пустой MarkdownDbValue, а не null.
                acl.Description = new MarkdownDbValue(ctx.Request.Description?.Value);
                acl.IsPublic = ctx.Request.IsPublic;
            });

    public Task<IReadOnlyList<UserIdentification>> MoveMasterAfter(ProjectIdentification projectId, UserIdentification userId, UserIdentification? afterUserId)
        => projectPropsService.ChangeProjectProperties<(UserIdentification UserId, UserIdentification? AfterUserId), IReadOnlyList<UserIdentification>>(
            projectId,
            Permission.CanGrantRights,
            ProjectActiveRequirement.AllowArchivedOrBlocked,
            (UserId: userId, AfterUserId: afterUserId),
            ctx =>
            {
                // Порядок храним только по действующим: снятые в строке не нужны и выпадут при следующей перестановке.
                var active = ctx.Project.ProjectAcls.Where(a => a.IsActive).ToList();
                var order = VirtualOrderContainerFacade.Create(active, ctx.Project.Details.MastersOrdering);
                // Страница могла устареть: мастера (или того, после кого ставим) уже сняли. Тогда двигать нечего.
                ProjectAcl? after = null;
                if (active.SingleOrDefault(a => a.UserId == ctx.Request.UserId.Value) is { } target
                    && (ctx.Request.AfterUserId is not { } afterId
                        || (after = active.SingleOrDefault(a => a.UserId == afterId.Value)) is not null))
                {
                    ctx.Project.Details.MastersOrdering = order.MoveAfter(target, after).GetStoredOrder();
                }
                return [.. order.OrderedItems.Select(a => new UserIdentification(a.UserId))];
            });

    public Task RegisterFormerMasters(ProjectIdentification projectId, IReadOnlyCollection<UserIdentification> userIds)
        => projectPropsService.ChangeProjectProperties(
            projectId,
            Permission.CanGrantRights, // джоба работает под роботом-админом, admin-bypass срабатывает сам
            ProjectActiveRequirement.AllowArchivedOrBlocked, // почти все такие проекты в архиве
            userIds,
            ctx =>
            {
                foreach (var userId in ctx.Request.Where(u => !ctx.Project.ProjectAcls.Any(a => a.UserId == u.Value)).Distinct())
                {
                    ctx.Project.ProjectAcls.Add(new ProjectAcl
                    {
                        ProjectId = ctx.Project.ProjectId,
                        UserId = userId.Value,
                        Project = ctx.Project,
                        Status = ProjectAclStatus.Removed,
                        Role = "Мастер", // ADR019, §4. TODO[Localize]
                    });
                }
            });

    public Task GrantFullAccess(ProjectIdentification projectId)
    {
        logger.LogInformation("Администратор {UserId} запрашивает полный доступ к проекту {ProjectId}", currentUserAccessor.UserId, projectId);
        return GrantAccessCore(
            new GrantAccessRequest
            {
                ProjectId = projectId,
                UserId = currentUserAccessor.UserIdentification,
                Permissions = [.. Enum.GetValues<Permission>().Where(p => p != Permission.None)],
                // Админ сайта, зашедший помочь, — не член команды проекта (ADR019, §4). TODO[Localize]
                Role = new("Техподдержка joinrpg.ru"),
                IsPublic = false,
            },
            // Техподдержке доступ нужен и в архивных проектах (см. ADR023).
            ProjectActiveRequirement.AllowArchivedOrBlocked,
            nameof(GrantFullAccess));
    }
}
