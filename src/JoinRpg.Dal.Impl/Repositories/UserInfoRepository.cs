using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Data.Interfaces.Subscribe;
using JoinRpg.DataModel.Users;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.Interfaces;
using JoinRpg.DomainTypes.Users;
using JoinRpg.Interfaces;
using LinqKit;
using Microsoft.Extensions.Logging;

namespace JoinRpg.Dal.Impl.Repositories;

internal class UserInfoRepository(MyDbContext ctx) : IUserRepository, IUserSubscribeRepository
{
    // "Google" — раньше был рабочим провайдером входа, сейчас отключён (не регистрируется
    // в IdentityConfigurator), но старые привязки в UserExternalLogins остались и это ожидаемо,
    // в отличие от прочих нераспознанных значений Provider.
    private const string LegacyGoogleProvider = "Google";

    private static readonly string[] KnownExternalLoginProviders =
    [
        UserExternalLogin.TelegramProvider,
        UserExternalLogin.VkProvider,
        LegacyGoogleProvider,
    ];


    public Task<User> GetById(int id) => ctx.UserSet.FindAsync(id) ?? throw new JoinRpgEntityNotFoundException(id, nameof(User));
    public Task<User> WithProfile(int userId)
    {
        return ctx.Set<User>()
          .Include(u => u.Auth)
          .Include(u => u.Allrpg)
          .Include(u => u.Extra)
          .Include(u => u.Avatars)
          .Include(u => u.SelectedAvatar)
          .Include(u => u.ExternalLogins)
          .SingleOrDefaultAsync(u => u.UserId == userId);
    }

    public async Task<IReadOnlyCollection<UserIdentification>> GetUsersWithoutSelectedAvatar(KeySetPagination pagination)
    {
        var ids = await ctx.Set<User>()
            .AsExpandable()
            .Where(u => u.SelectedAvatarId == null)
            .ApplyPaginationEf(pagination, u => u.UserId)
            .Select(u => u.UserId)
            .ToListAsync();
        return [.. ids.Select(id => new UserIdentification(id))];
    }

    public async Task<IReadOnlyCollection<User>> GetUsersWithAvatars(IReadOnlyCollection<UserIdentification> userIds)
    {
        var ids = userIds.Select(x => x.Value).ToList();
        return await ctx.Set<User>()
            .Include(u => u.Avatars)
            .Where(u => ids.Contains(u.UserId))
            .ToListAsync();
    }

    public Task<User> GetWithSubscribe(int currentUserId)
        => ctx
            .Set<User>()
            .Include(u => u.Subscriptions)
            .SingleOrDefaultAsync(u => u.UserId == currentUserId);

    public async Task<(User User, UserSubscriptionDto[] UserSubscriptions)>
        LoadSubscriptionsForProject(UserIdentification userId, ProjectIdentification projectId)
    {
        var user = await WithProfile(userId);
        UserSubscriptionDto[] subscribe = await GetSubscriptionsByPredicate(x => x.ProjectId == projectId && x.UserId == userId);
        return (user, subscribe);
    }

    public async Task<UserSubscriptionDto> LoadSubscriptionById(ProjectIdentification projectId, int subscriptionId)
    {
        // AsExpandable обязателен: SubscriptionDtoBuilder внутри делает Invoke другого выражения,
        // и без раскрытия LinqKit запрос падает в NotSupportedException уже на выполнении.
        // Соседний GetSubscriptionsByPredicate с тем же проектором его не забыл.
        var subscribe = await ctx.Set<UserSubscription>().AsExpandable()
            .Where(x => x.ProjectId == projectId && x.UserSubscriptionId == subscriptionId)
            .Select(SubscriptionDtoBuilder())
            .FirstOrDefaultAsync();
        return subscribe;
    }

    Task<UserAvatar> IUserRepository.LoadAvatar(AvatarIdentification userAvatarId)
        => ctx.Set<User>()
            .SelectMany(user => user.Avatars)
            .SingleOrDefaultAsync(a => a.UserAvatarId == userAvatarId.Value);

    async Task<IReadOnlyCollection<UserAvatar>> IUserRepository.LoadAvatars(IReadOnlyCollection<AvatarIdentification> avatarIds)
    {
        if (avatarIds.Count == 0)
        {
            return [];
        }

        var ids = avatarIds.Select(x => x.Value).Distinct().ToList();
        return await ctx.Set<User>()
            .AsNoTracking()
            .SelectMany(user => user.Avatars)
            .Where(a => ids.Contains(a.UserAvatarId))
            .ToListAsync();
    }

    public async Task<UserInfoExtended?> GetUserInfoExtended(UserIdentification userId)
    {
        var id = userId.Value;
        if ((await GetUserInfosByPredicate(user => user.UserId == id)).SingleOrDefault() is not { } profile)
        {
            return null;
        }

        // Заявки и доступы — отдельными запросами по одному пользователю, а не коллекциями в проекции
        // профиля: три коллекции EF6 раскладывал в UNION ALL ×3 с сортировкой поверх (#6350).
        var claims = await ctx.Set<Claim>()
            .Where(ClaimPredicates.GetClaimStatusPredicate(ClaimStatusSpec.Active))
            .Where(claim => claim.PlayerUserId == id)
            .Select(claim => new { claim.ClaimId, claim.ProjectId, claim.ClaimStatus })
            .ToListAsync();

        var projects = await ctx.Set<ProjectAcl>()
            .Where(acl => acl.UserId == id && acl.Status == ProjectAclStatus.Active)
            .Select(acl => new { acl.ProjectId, acl.Project.Active })
            .ToListAsync();

        return new UserInfoExtended(
            profile.UserId,
            profile.Social,
            [.. claims.Select(c => new UserClaimInfo(new ClaimIdentification(c.ProjectId, c.ClaimId), c.ClaimStatus))],
            [.. projects.Where(p => p.Active).Select(p => new ProjectIdentification(p.ProjectId))],
            [.. projects.Select(p => new ProjectIdentification(p.ProjectId))],
            profile.IsAdmin,
            profile.SelectedAvatar,
            profile.Email,
            profile.EmailConfirmed,
            profile.UserFullName,
            profile.VerifiedProfileFlag,
            profile.PhoneNumber,
            profile.HasPassword,
            BirthDate: profile.BirthDate,
            PassportData: profile.PassportData,
            RegistrationAddress: profile.RegistrationAddress,
            IsBastiliaMember: profile.IsBastiliaMember);
    }

    public async Task<IReadOnlyCollection<UserInfoHeader>> GetUserInfoHeaders(IReadOnlyCollection<UserIdentification> userIds)
    {
        var ids = userIds.Select(x => x.Value).ToList();
        return await GetUserInfoHeadersByPredicate(user => ids.Contains(user.UserId));
    }

    public async Task<IReadOnlyDictionary<UserIdentification, PhoneNumber>> GetPhoneNumbers(
        IReadOnlyCollection<UserIdentification> userIds)
    {
        if (userIds.Count == 0)
        {
            return new Dictionary<UserIdentification, PhoneNumber>();
        }

        var ids = userIds.Select(x => x.Value).ToList();

        // Телефон живёт в отдельной таблице UserExtra. Её ряд создаётся при регистрации
        // (MyUserStore), но JOIN всё равно LEFT OUTER — так EF6 строит обращение к навигации
        // 1:1-зависимой сущности, — поэтому у пользователя без ряда колонка просто приедет null,
        // а не выбросит его из выборки. Каст к string? ничего в SQL не меняет: он только делает
        // nullability явной для FromOptional ниже.
        var rows = await (
            from user in ctx.Set<User>()
            where ids.Contains(user.UserId)
            select new { user.UserId, PhoneNumber = (string?)user.Extra!.PhoneNumber })
            .ToListAsync();

        return rows
            .Select(row => (Id: new UserIdentification(row.UserId), Phone: PhoneNumber.FromOptional(row.PhoneNumber)))
            .Where(row => row.Phone is not null)
            .ToDictionary(row => row.Id, row => row.Phone!);
    }

    private async Task<IReadOnlyCollection<UserInfoHeader>> GetUserInfoHeadersByPredicate(Expression<Func<User, bool>> predicate)
    {
        var builder = UserInfoHeaderDtoBuilder();
        var userQuery =
            from user in ctx.Set<User>().AsExpandable()
            where predicate.Invoke(user)
            select builder.Invoke(user);

        var list = await userQuery.ToListAsync();

        return [.. list.Select(x => x.ToUserInfoHeader())];
    }

    async Task<IReadOnlyCollection<UserInfo>> IUserRepository.GetUserInfos(IReadOnlyCollection<UserIdentification> userIds)
    {
        if (userIds.Count == 0)
        {
            return [];
        }

        var ids = userIds.Select(x => x.Value).Distinct().ToList();
        return await GetUserInfosByPredicate(user => ids.Contains(user.UserId));
    }

    /// <summary>
    /// Профиль без связей. Проекция намеренно плоская — без коллекций: на каждую коллекцию EF6
    /// добавляет ветку UNION ALL и ORDER BY поверх всех колонок, а сортировка широких nvarchar(max)
    /// давала memory grant в 150–190 МБ на запрос (#6350). Внешние логины — вторым запросом.
    /// </summary>
    private async Task<IReadOnlyCollection<UserInfo>> GetUserInfosByPredicate(Expression<Func<User, bool>> predicate)
    {
        var userQuery =
            from user in ctx.Set<User>().AsExpandable()
            where predicate.Invoke(user)
            select new
            {
                user.UserId,
                user.PrefferedName,
                user.FatherName,
                user.SurName,
                user.BornName,
                user.Email,
                user.Extra.Telegram,
                user.Auth.IsAdmin,
                user.Extra!.Livejournal,
                AllRpgInfoId = user.Allrpg!.Sid,
                user.Extra.Vk,
                user.Extra.VkVerified,
                user.Extra.SocialNetworksAccess,
                user.SelectedAvatarId,
                SelectedAvatarCachedUri = user.SelectedAvatar.CachedUri,
                SelectedAvatarOriginalUri = user.SelectedAvatar.OriginalUri,
                user.VerifiedProfileFlag,
                user.IsBastiliaMember,
                user.Extra.PhoneNumber,
                user.Auth.EmailConfirmed,
                HasPassword = user.PasswordHash != null,
                user.Extra.BirthDate,
                // Паспорт и адрес регистрации UserInfo объявляет как свои свойства, и по ним
                // UserInfo.GetMissingItems() считает незаполненность профиля — значит проекция
                // обязана их отдавать, иначе у любого репозиторного UserInfo они всегда null
                // и паспорт/адрес вечно «не заполнены». Отсечение по доступу к чувствительным
                // данным живёт выше — в UserProfileProblemsCalculator (sensitiveDataAccessAllowed)
                // и claim.PlayerAllowedSenstiveData. В дешёвую проекцию для отображения
                // (GetUserInfoHeadersByPredicate) эти поля намеренно не попадают.
                user.Extra.PassportData,
                user.Extra.RegistrationAddress,
            };


        var results = await userQuery.ToListAsync();

        if (results.Count == 0)
        {
            return [];
        }

        var foundIds = results.Select(r => r.UserId).ToList();
        var logins = (await ctx.Set<UserExternalLogin>()
            .Where(login => foundIds.Contains(login.UserId))
            .Select(login => new { login.UserId, login.UserExternalLoginId, login.Provider, login.Key })
            .ToListAsync())
            .ToLookup(login => login.UserId);

        return [.. results.Select(result => {
             var externalLogins = logins[result.UserId];
             var telegram = TelegramSocialLink.FromUserData(externalLogins.SingleOrDefault(x => string.Equals(x.Provider, UserExternalLogin.TelegramProvider, StringComparison.OrdinalIgnoreCase))?.Key, PrefferedName.FromOptional(result.Telegram));
             var vk = VkSocialLink.FromUserData(externalLogins.SingleOrDefault(x => string.Equals(x.Provider, UserExternalLogin.VkProvider, StringComparison.OrdinalIgnoreCase))?.Key, result.Vk, result.VkVerified);

             foreach (var unrecognized in externalLogins.Where(x => !KnownExternalLoginProviders.Any(known => string.Equals(known, x.Provider, StringComparison.OrdinalIgnoreCase))))
             {
                 ctx.Logger?.LogWarning(
                     "У пользователя {userId} обнаружена внешняя привязка с нераспознанным провайдером {provider} (UserExternalLoginId={loginId})",
                     result.UserId, unrecognized.Provider, unrecognized.UserExternalLoginId);
             }

        var userFullName =
            new UserFullName(
                PrefferedName.FromOptional(result.PrefferedName),
            BornName.FromOptional(result.BornName),
            SurName.FromOptional(result.SurName),
            FatherName.FromOptional(result.FatherName));
        return new UserInfo(
            new UserIdentification(result.UserId),
            new UserSocialNetworks(telegram, LiveJournalId.FromOptional(result.Livejournal), result.AllRpgInfoId, vk, result.SocialNetworksAccess),
            result.IsAdmin,
            result.SelectedAvatarId is int avatarId
                ? new UserAvatarSource(new AvatarIdentification(avatarId), result.SelectedAvatarCachedUri, result.SelectedAvatarOriginalUri)
                : null,
            new Email(result.Email),
            result.EmailConfirmed,
            userFullName,
            result.VerifiedProfileFlag,
            result.PhoneNumber,
            result.HasPassword,
            // Дальше идут опциональные параметры — передаём их по имени, чтобы случайно не сдвинуть позиционно.
            BirthDate: result.BirthDate is DateTime birthDate ? DateOnly.FromDateTime(birthDate) : null,
            PassportData: result.PassportData,
            RegistrationAddress: result.RegistrationAddress,
            IsBastiliaMember: result.IsBastiliaMember
            );
        })];
    }

    public async Task<IReadOnlyCollection<UserInfoHeader>> GetAdminUserInfoHeaders() => await GetUserInfoHeadersByPredicate(user => user.Auth.IsAdmin);

    public Task<UserIdentification?> FindByVk(string vkId)
        => FindFirstUserId(u => u.Extra.Vk == vkId);

    public Task<UserIdentification?> FindByTelegram(string telegramUsername)
        => FindFirstUserId(u => u.Extra.Telegram == telegramUsername);

    public async Task<UserIdentification?> FindByEmail(string email)
    {
        var normalizedEmail = email.ToUpperInvariant();
        // EF6 не поддерживает StringComparison в LINQ; .ToUpper() транслируется в SQL UPPER() и даёт нужное case-insensitive сравнение
#pragma warning disable CA1862
        return await FindFirstUserId(u => u.Email.ToUpper() == normalizedEmail);
#pragma warning restore CA1862
    }

    private async Task<UserIdentification?> FindFirstUserId(Expression<Func<User, bool>> predicate)
    {
        var userId = await ctx.Set<User>()
            .AsNoTracking()
            .Where(predicate)
            .Select(u => (int?)u.UserId)
            .FirstOrDefaultAsync();
        return userId.HasValue ? new UserIdentification(userId.Value) : null;
    }
    public async Task<IReadOnlyCollection<UserSubscribe>> GetDirect(IReadOnlyCollection<ClaimIdentification> claimIds)
    {
        var builder = UserInfoHeaderDtoBuilder();
        var options = SubscriptionOptionsBuilder();
        var (projectId, ids) = claimIds.ToIntListSameProject();
        var query =
            from x in ctx.Set<UserSubscription>().AsExpandable()
            where x.ProjectId == projectId && ids.Contains(x.ClaimId!.Value)
            select
            new
            {
                Options = options.Invoke(x),
                User = builder.Invoke(x.User),
            };
        var result = await query.ToArrayAsync();
        return [.. result.Select(x => new UserSubscribe(x.User.ToUserInfoHeader(), x.Options))];
    }
    public async Task<IReadOnlyCollection<UserSubscribe>> GetForCharAndGroups(IReadOnlyCollection<CharacterGroupIdentification> characterGroupIdentifications, IReadOnlyCollection<CharacterIdentification> characterIds)
    {
        var builder = UserInfoHeaderDtoBuilder();
        var options = SubscriptionOptionsBuilder();
        var (p2, groupIds) = characterGroupIdentifications.ToIntListSameProject();
        var (projectId, charIds) = characterIds.ToIntListSameProject();

        if (projectId != p2)
        {
            throw new InvalidOperationException();
        }

        var query =
            from x in ctx.Set<UserSubscription>().AsExpandable()
            where x.ProjectId == projectId && (groupIds.Contains(x.CharacterGroupId!.Value) || charIds.Contains(x.CharacterId!.Value))
            select
            new
            {
                Options = options.Invoke(x),
                User = builder.Invoke(x.User),
            };
        var result = await query.ToArrayAsync();
        return [.. result.Select(x => new UserSubscribe(x.User.ToUserInfoHeader(), x.Options))];
    }

    private async Task<UserSubscriptionDto[]> GetSubscriptionsByPredicate(Expression<Func<UserSubscription, bool>> predicate)
    {
        return await ctx.Set<UserSubscription>().AsExpandable()
            .Where(predicate)
            .Select(SubscriptionDtoBuilder())
            .ToArrayAsync();
    }

    private static Expression<Func<UserSubscription, UserSubscriptionDto>> SubscriptionDtoBuilder()
    {
        var inner = SubscriptionOptionsBuilder();
        return x =>
                new UserSubscriptionDto()
                {
                    UserSubscriptionId = x.UserSubscriptionId,
                    ProjectId = x.ProjectId,
                    CharacterGroupId = x.CharacterGroupId,
                    CharacterGroupName = x.CharacterGroup.CharacterGroupName,
                    CharacterId = x.CharacterId,
                    CharacterNames = x.Character.CharacterName,
                    ClaimId = x.ClaimId,
                    ClaimName = x.Claim.Character.CharacterName,
                    Options = inner.Invoke(x),
                };
    }

    private static Expression<Func<UserSubscription, SubscriptionOptions>> SubscriptionOptionsBuilder()
    {
        return x =>
                 new SubscriptionOptions
                 {
                     AccommodationChange = x.AccommodationChange,
                     ClaimStatusChange = x.ClaimStatusChange,
                     Comments = x.Comments,
                     FieldChange = x.FieldChange,
                     MoneyOperation = x.MoneyOperation,
                     AccommodationInvitesChange = x.AccommodationChange, // В базе мы пока на это не умеем подписываться
                 };
    }

    private static Expression<Func<User, UserInfoHeaderDto>> UserInfoHeaderDtoBuilder()
    {
        return user => new UserInfoHeaderDto
        {
            UserId = user.UserId,
            PrefferedName1 = user.PrefferedName,
            FatherName1 = user.FatherName,
            SurName1 = user.SurName,
            BornName1 = user.BornName,
            Email = user.Email,
            SelectedAvatarId = user.SelectedAvatarId,
        };
    }

    private class UserInfoHeaderDto
    {
        public required int UserId { get; internal set; }
        public required string? PrefferedName1 { get; internal set; }
        public required string? FatherName1 { get; internal set; }
        public required string? SurName1 { get; internal set; }
        public required string? BornName1 { get; internal set; }
        public required string Email { get; internal set; }
        public required int? SelectedAvatarId { get; internal set; }

        internal UserInfoHeader ToUserInfoHeader()
        {
            return new UserInfoHeader(
                            new UserIdentification(UserId),
                            new UserDisplayName(
                                new UserFullName(
                                PrefferedName.FromOptional(PrefferedName1),
                            BornName.FromOptional(BornName1),
                            SurName.FromOptional(SurName1),
                            FatherName.FromOptional(FatherName1)),
                                new Email(Email)),
                            AvatarIdentification.FromOptional(SelectedAvatarId)
                            );
        }
    }
}
