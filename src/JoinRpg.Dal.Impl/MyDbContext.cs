using System.ComponentModel.DataAnnotations.Schema;
using System.Data.Entity.Core.Objects;
using System.Data.Entity.Infrastructure.Annotations;
using System.Data.Entity.ModelConfiguration;
using System.Data.Entity.Validation;
using JoinRpg.Dal.Impl.Repositories;
using JoinRpg.Dal.Impl.Repositories.Accommodation;
using JoinRpg.Dal.Impl.Repositories.Characters;
using JoinRpg.Data.Interfaces.Accommodation;
using JoinRpg.Data.Interfaces.AdminTools;
using JoinRpg.Data.Interfaces.Characters;
using JoinRpg.Data.Interfaces.Claims;
using JoinRpg.Data.Write.Interfaces;
using JoinRpg.DataModel.Finances;
using JoinRpg.DataModel.Projects;
using Microsoft.Extensions.Logging;

namespace JoinRpg.Dal.Impl;

[DbConfigurationType(typeof(MyDbConfiguration))]
public class MyDbContext : DbContext, IUnitOfWork
{
    public DbSet<Project> ProjectsSet => Set<Project>();

    public DbSet<JoinRpg.DataModel.ProjectRolesList> ProjectRolesListsSet => Set<JoinRpg.DataModel.ProjectRolesList>();

    public DbSet<JoinRpg.DataModel.AdvertisementLogEntryEntity> AdvertisementLogEntriesSet => Set<JoinRpg.DataModel.AdvertisementLogEntryEntity>();

    public DbSet<JoinRpg.DataModel.AdvertisementChannelEntity> AdvertisementChannelsSet => Set<JoinRpg.DataModel.AdvertisementChannelEntity>();

    public DbSet<JoinRpg.DataModel.AdvertisementScheduleEntity> AdvertisementSchedulesSet => Set<JoinRpg.DataModel.AdvertisementScheduleEntity>();

    public DbSet<User> UserSet => Set<User>();

    public DbSet<Claim> ClaimSet => Set<Claim>();

    public DbSet<BudgetItem> BudgetItemsSet => Set<BudgetItem>();

    public DbSet<BudgetCategory> BudgetCategoriesSet => Set<BudgetCategory>();

    public DbSet<BudgetItemApproval> BudgetItemApprovalsSet => Set<BudgetItemApproval>();

    internal ILogger<MyDbContext>? Logger { get; }

    public MyDbContext(IJoinDbContextConfiguration configuration, ILogger<MyDbContext>? logger) : base(configuration.ConnectionString)
    {
        Logger = logger;
        if (logger is not null)
        {
            // На самом деле EF6LoggerToMSExtLogging перехватывает эти вызовы и сам пишет в логгер структурно, но если не вызвать Database.set_Log, то он не активируется
            Database.Log = (message) => logger.LogDebug("{message}", message);
        }
        Database.SetInitializer(new NullDatabaseInitializer<MyDbContext>());
    }

    DbSet<T> IUnitOfWork.GetDbSet<T>() => Set<T>();

    Task IUnitOfWork.SaveChangesAsync() => SaveChangesAsync();

    public override int SaveChanges()
    {
        try
        {
            return base.SaveChanges();
        }
        catch (DbEntityValidationException exception)
        {
            LogValidationErrors(exception);
            throw;
        }
    }

    public override async Task<int> SaveChangesAsync(CancellationToken cancellationToken)
    {
        try
        {
            return await base.SaveChangesAsync(cancellationToken);
        }
        catch (DbEntityValidationException exception)
        {
            LogValidationErrors(exception);
            throw;
        }
    }

    /// <summary>
    /// Сам <see cref="DbEntityValidationException"/> не говорит, что именно не прошло валидацию —
    /// подробности лежат в <see cref="DbEntityValidationException.EntityValidationErrors"/>, которые
    /// в лог исключения не попадают. Пишем их отдельно, иначе по логу причину не найти.
    /// Удаляется вместе с EF6 (ADR016): в EF Core валидации при сохранении нет.
    /// </summary>
    private void LogValidationErrors(DbEntityValidationException exception)
    {
        foreach (var entityErrors in exception.EntityValidationErrors)
        {
            foreach (var error in entityErrors.ValidationErrors)
            {
                Logger?.LogError(
                    "Сущность {EntityType} (состояние {EntityState}) не прошла валидацию EF: {PropertyName}: {ValidationError}",
                    ObjectContext.GetObjectType(entityErrors.Entry.Entity.GetType()).Name,
                    entityErrors.Entry.State,
                    error.PropertyName,
                    error.ErrorMessage);
            }
        }
    }

    Task<int> IUnitOfWork.ExecuteSqlCommandAsync(string sql) => Database.ExecuteSqlCommandAsync(sql);

    public IUserRepository GetUsersRepository() => new UserInfoRepository(this);
    public IProjectRepository GetProjectRepository() => new ProjectRepository(this);
    public IProjectMetadataWriteRepository GetProjectMetadataWriteRepository() => new ProjectMetadataWriteRepository(this);

    public ICharacterAggregateWriteRepository GetCharacterAggregateWriteRepository() => new CharacterAggregateWriteRepository(this);

    public IRoomCategoryPlanWriteRepository GetRoomCategoryPlanWriteRepository() => new RoomCategoryPlanWriteRepository(this);

    public IUserMergeWriteRepository GetUserMergeWriteRepository() => new UserMergeWriteRepository(this);

    public IPostingChannelWriteRepository GetPostingChannelWriteRepository() => new PostingChannelWriteRepository(this);

    public ISiteBannerWriteRepository GetSiteBannerWriteRepository() => new SiteBannerWriteRepository(this);

    public IClaimsRepository GetClaimsRepository() => new ClaimsRepositoryImpl(this);
    public IPlotRepository GetPlotRepository() => new PlotRepositoryImpl(this);
    public IForumRepository GetForumRepository() => new ForumRepositoryImpl(this);
    public ICharacterRepository GetCharactersRepository() => new CharacterRepositoryImpl(this);

    public IAccommodationRepository GetAccomodationRepository() =>
        new AccommodationRepositoryImpl(this);

    protected override void OnModelCreating(DbModelBuilder modelBuilder)
    {
        ConfigureProjectDetails(modelBuilder);
        ConfigureCascadeDeleteOff(modelBuilder);

        _ = modelBuilder.Entity<ProjectAcl>().HasKey(c => new { c.UserId, c.ProjectId });
        _ = modelBuilder.Entity<ProjectAcl>().HasKey(acl => acl.ProjectAclId);
        // Снятый мастер остаётся строкой со статусом (ADR019), повторная выдача доступа реактивирует ту же строку.
        _ = modelBuilder.Entity<ProjectAcl>().Property(acl => acl.ProjectId).HasColumnAnnotation(
            IndexAnnotation.AnnotationName,
            new IndexAnnotation(new IndexAttribute("IX_ProjectAcl_ProjectId_UserId", 0) { IsUnique = true }));
        // IX_UserId — прежний индекс по внешнему ключу: явная аннотация отключает его автосоздание,
        // а поиск проектов мастера идёт именно по UserId. По ProjectId хватает первой колонки уникального.
        _ = modelBuilder.Entity<ProjectAcl>().Property(acl => acl.UserId).HasColumnAnnotation(
            IndexAnnotation.AnnotationName,
            new IndexAnnotation([
                new IndexAttribute("IX_UserId"),
                new IndexAttribute("IX_ProjectAcl_ProjectId_UserId", 1) { IsUnique = true },
            ]));

        _ = modelBuilder.Entity<CharacterGroup>()
            .HasOptional(c => c.ResponsibleMasterUser)
            .WithMany()
            .HasForeignKey(c => c.ResponsibleMasterUserId);


        modelBuilder.Entity<Project>().HasMany(p => p.Characters).WithRequired(c => c.Project)
            .WillCascadeOnDelete(false);

        modelBuilder.Entity<Claim>().HasRequired(c => c.Character).WithMany(c => c.Claims)
            .HasForeignKey(c => c.CharacterId).WillCascadeOnDelete(false);
        modelBuilder.Entity<Claim>().HasRequired(c => c.Player).WithMany(p => p.Claims)
            .WillCascadeOnDelete(false);
        modelBuilder.Entity<Claim>().HasRequired(c => c.Project).WithMany(p => p.Claims)
            .WillCascadeOnDelete(false);

        modelBuilder.Entity<Character>().HasOptional(c => c.ApprovedClaim).WithMany()
            .HasForeignKey(c => c.ApprovedClaimId).WillCascadeOnDelete(false);

        modelBuilder.Entity<CommentDiscussion>().HasMany(c => c.Comments)
            .WithRequired(c => c.Discussion).WillCascadeOnDelete(false);

        modelBuilder.Entity<Claim>()
            .HasRequired(c => c.CommentDiscussion)
            .WithMany()
            .HasForeignKey(c => c.CommentDiscussionId)
            .WillCascadeOnDelete(false);
        modelBuilder.Entity<ForumThread>()
            .HasRequired(c => c.CommentDiscussion)
            .WithMany()
            .HasForeignKey(ft => ft.CommentDiscussionId)
            .WillCascadeOnDelete(false);

        // Каскад выключен явно, как и у остальных связей Claim (Player, Project, Character).
        // Ответственный мастер — это «кто ведёт заявку», а не владелец: удаление пользователя
        // не должно уносить заявки игроков. Бизнес-правило уже реализовано в
        // ProjectAccessService.RemoveAccess — мастера нельзя убрать, пока его заявки не переданы.
        // В БД этот FK и так NO_ACTION; каскад здесь включился побочным эффектом конвенции EF6
        // для HasRequired, когда связь перевели с HasOptional на HasRequired.
        modelBuilder.Entity<Claim>()
            .HasRequired(c => c.ResponsibleMasterUser)
            .WithMany()
            .HasForeignKey(c => c.ResponsibleMasterUserId)
            .WillCascadeOnDelete(false);

        _ = modelBuilder.Entity<Claim>()
            .HasMany(c => c.FinanceOperations)
            .WithRequired(fo => fo.Claim)
            .HasForeignKey(fo => fo.ClaimId);

        _ = modelBuilder.Entity<AccommodationRequest>().HasMany(c => c.Subjects)
            .WithOptional(c => c.AccommodationRequest!);


        modelBuilder.Entity<Comment>().HasOptional(c => c.Parent).WithMany()
            .WillCascadeOnDelete(false);
        _ = modelBuilder.Entity<Comment>().HasRequired(comment => comment.CommentText)
            .WithRequiredPrincipal();
        _ = modelBuilder.Entity<CommentText>().HasKey(pd => pd.CommentId);
        modelBuilder.Entity<Comment>().HasRequired(comment => comment.Project).WithMany()
            .WillCascadeOnDelete(false);
        modelBuilder.Entity<Comment>().HasRequired(comment => comment.Author).WithMany()
            .WillCascadeOnDelete(false);
        _ = modelBuilder.Entity<Comment>().HasRequired(c => c.Finance)
            .WithRequiredPrincipal(fo => fo.Comment);

        ConfigureFinanceOperation(modelBuilder);
        ConfigureRecurrentPayments(modelBuilder);

        modelBuilder.Entity<PlotFolder>().HasRequired(pf => pf.Project)
            .WithMany(p => p.PlotFolders).WillCascadeOnDelete(false);

        _ = modelBuilder.Entity<PlotElement>().HasMany(pe => pe.TargetCharacters)
            .WithMany(c => c.DirectlyRelatedPlotElements);
        _ = modelBuilder.Entity<PlotElement>().HasMany(pe => pe.TargetGroups)
            .WithMany(c => c.DirectlyRelatedPlotElements);
        modelBuilder.Entity<PlotElement>().HasRequired(pf => pf.Project).WithMany()
            .WillCascadeOnDelete(false);

        _ = modelBuilder.Entity<PlotElement>().HasMany(plotElement => plotElement.Texts)
            .WithRequired(text => text.PlotElement);
        _ = modelBuilder.Entity<PlotElementTexts>()
            .HasKey(text => new { text.PlotElementId, text.Version });

        _ = modelBuilder.Entity<PlotElementTexts>()
            .HasOptional(text => text.AuthorUser)
            .WithMany()
            .HasForeignKey(text => text.AuthorUserId);
        ConfigureUser(modelBuilder);

        ConfigureOptionalDependPropertyFor<ProjectFieldDropdownValue, CharacterGroup>(modelBuilder, v => v.CharacterGroup, v => v.CharacterGroupId);
        ConfigureOptionalDependPropertyFor<ProjectField, CharacterGroup>(modelBuilder, v => v.CharacterGroup, v => v.CharacterGroupId);

        // ProjectRolesList configuration
        modelBuilder.Entity<JoinRpg.DataModel.ProjectRolesList>()
            .HasRequired(prl => prl.Project)
            .WithMany(p => p.ProjectRolesLists)
            .HasForeignKey(prl => prl.ProjectId)
            .WillCascadeOnDelete(true);

        modelBuilder.Entity<JoinRpg.DataModel.ProjectRolesList>()
            .HasIndex(prl => prl.ProjectId);

        modelBuilder.Entity<ProjectBadgeTemplate>()
            .HasRequired(t => t.Project)
            .WithMany(p => p.ProjectBadgeTemplates)
            .HasForeignKey(t => t.ProjectId)
            .WillCascadeOnDelete(true);
        modelBuilder.Entity<ProjectBadgeTemplate>().HasRequired(t => t.CreatedBy)
            .WithMany().HasForeignKey(t => t.CreatedById).WillCascadeOnDelete(false);
        modelBuilder.Entity<ProjectBadgeTemplate>().HasRequired(t => t.UpdatedBy)
            .WithMany().HasForeignKey(t => t.UpdatedById).WillCascadeOnDelete(false);

        // BudgetItem configuration (ADR030, ADR033)
        modelBuilder.Entity<BudgetItem>()
            .HasRequired(e => e.Project)
            .WithMany(p => p.BudgetItems)
            .HasForeignKey(e => e.ProjectId)
            .WillCascadeOnDelete(true);
        modelBuilder.Entity<BudgetItem>().HasIndex(e => e.ProjectId);
        modelBuilder.Entity<BudgetItem>().HasRequired(e => e.Master)
            .WithMany().HasForeignKey(e => e.MasterId).WillCascadeOnDelete(false);
        modelBuilder.Entity<BudgetItem>().HasRequired(e => e.Category)
            .WithMany().HasForeignKey(e => e.CategoryId).WillCascadeOnDelete(false);
        modelBuilder.Entity<BudgetItem>().HasRequired(e => e.CreatedBy)
            .WithMany().HasForeignKey(e => e.CreatedById).WillCascadeOnDelete(false);
        modelBuilder.Entity<BudgetItem>().HasRequired(e => e.UpdatedBy)
            .WithMany().HasForeignKey(e => e.UpdatedById).WillCascadeOnDelete(false);

        modelBuilder.Entity<BudgetCategory>()
            .HasRequired(c => c.Project)
            .WithMany(p => p.BudgetCategories)
            .HasForeignKey(c => c.ProjectId)
            .WillCascadeOnDelete(true);
        modelBuilder.Entity<BudgetCategory>().HasIndex(c => c.ProjectId);
        modelBuilder.Entity<BudgetCategory>().HasOptional(c => c.ParentCategory)
            .WithMany().HasForeignKey(c => c.ParentCategoryId).WillCascadeOnDelete(false);

        modelBuilder.Entity<BudgetItemApproval>()
            .HasRequired(a => a.BudgetItem)
            .WithMany().HasForeignKey(a => a.BudgetItemId)
            .WillCascadeOnDelete(true);
        modelBuilder.Entity<BudgetItemApproval>().HasRequired(a => a.ApprovedBy)
            .WithMany().HasForeignKey(a => a.ApprovedById).WillCascadeOnDelete(false);

        modelBuilder.Entity<ProjectField>().HasRequired(f => f.CreatedBy)
            .WithMany().HasForeignKey(f => f.CreatedById).WillCascadeOnDelete(false);
        modelBuilder.Entity<ProjectField>().HasRequired(f => f.UpdatedBy)
            .WithMany().HasForeignKey(f => f.UpdatedById).WillCascadeOnDelete(false);

        // AdvertisementLogEntry configuration
        modelBuilder.Entity<JoinRpg.DataModel.AdvertisementLogEntryEntity>()
            .ToTable("AdvertisementLogEntries");

        modelBuilder.Entity<JoinRpg.DataModel.AdvertisementLogEntryEntity>()
            .HasRequired(e => e.Project)
            .WithMany()
            .HasForeignKey(e => e.ProjectId)
            .WillCascadeOnDelete(false);

        modelBuilder.Entity<JoinRpg.DataModel.AdvertisementLogEntryEntity>()
            .HasOptional(e => e.Character)
            .WithMany()
            .HasForeignKey(e => e.CharacterId)
            .WillCascadeOnDelete(false);

        modelBuilder.Entity<JoinRpg.DataModel.AdvertisementLogEntryEntity>()
            .HasRequired(e => e.Schedule)
            .WithMany()
            .HasForeignKey(e => e.ScheduleId)
            .WillCascadeOnDelete(false);

        modelBuilder.Entity<JoinRpg.DataModel.AdvertisementLogEntryEntity>()
            .HasIndex(e => e.ProjectId);

        modelBuilder.Entity<JoinRpg.DataModel.AdvertisementLogEntryEntity>()
            .HasIndex(e => e.CharacterId);

        modelBuilder.Entity<JoinRpg.DataModel.AdvertisementLogEntryEntity>()
            .HasIndex(e => e.ScheduleId);

        // AdvertisementChannel configuration
        modelBuilder.Entity<JoinRpg.DataModel.AdvertisementChannelEntity>()
            .ToTable("AdvertisementChannels");

        modelBuilder.Entity<JoinRpg.DataModel.AdvertisementChannelEntity>()
            .HasOptional(e => e.Project)
            .WithMany()
            .HasForeignKey(e => e.ProjectId)
            .WillCascadeOnDelete(false);

        modelBuilder.Entity<JoinRpg.DataModel.AdvertisementChannelEntity>()
            .Property(e => e.Name)
            .HasMaxLength(256)
            .IsRequired();

        modelBuilder.Entity<JoinRpg.DataModel.AdvertisementChannelEntity>()
            .Property(e => e.SettingsJson)
            .HasMaxLength(int.MaxValue)
            .IsRequired();

        // AdvertisementSchedule configuration
        modelBuilder.Entity<JoinRpg.DataModel.AdvertisementScheduleEntity>()
            .ToTable("AdvertisementSchedules");

        modelBuilder.Entity<JoinRpg.DataModel.AdvertisementScheduleEntity>()
            .HasRequired(e => e.Channel)
            .WithMany()
            .HasForeignKey(e => e.AdvertisementChannelId)
            .WillCascadeOnDelete(false);

        modelBuilder.Entity<JoinRpg.DataModel.AdvertisementScheduleEntity>()
            .HasIndex(e => e.AdvertisementChannelId);

        // SiteBanner configuration (ADR034)
        modelBuilder.Entity<SiteBannerEntity>().HasRequired(b => b.CreatedBy)
            .WithMany().HasForeignKey(b => b.CreatedById).WillCascadeOnDelete(false);

        modelBuilder.Entity<UserForumSubscription>().HasRequired(ufs => ufs.User).WithMany()
            .WillCascadeOnDelete(false);

        modelBuilder.Entity<ProjectItemTag>().Property(tag => tag.TagName).IsUnique();
        _ = modelBuilder.Entity<PlotFolder>().HasMany(tag => tag.PlotTags).WithMany();

        _ = modelBuilder.Entity<ProjectAccommodationType>();
        _ = modelBuilder.Entity<ProjectAccommodation>();
        _ = modelBuilder.Entity<AccommodationRequest>();
        _ = modelBuilder.Entity<AccommodationInvite>();

        ConfigureMoneyTransfer(modelBuilder);

        ConfigureCaptainAccessRuleEntity(modelBuilder);

        modelBuilder.Configurations.Add(new UserExternalLoginConfiguration());

        base.OnModelCreating(modelBuilder);
    }

    private static void ConfigureCaptainAccessRuleEntity(DbModelBuilder modelBuilder)
    {
        modelBuilder.Entity<CaptainAccessRuleEntity>()
            .HasRequired(x => x.CharacterGroup)
            .WithMany()
            .HasForeignKey(x => x.CharacterGroupId)
            .WillCascadeOnDelete(false);

        modelBuilder.Entity<CaptainAccessRuleEntity>()
            .HasRequired(x => x.Project)
            .WithMany()
            .HasForeignKey(x => x.ProjectId)
            .WillCascadeOnDelete(false);

        modelBuilder.Entity<CaptainAccessRuleEntity>()
            .HasRequired(x => x.CaptainUser)
            .WithMany()
            .HasForeignKey(x => x.CaptainUserId)
            .WillCascadeOnDelete(false);
    }

    private void ConfigureOptionalDependPropertyFor<TEntityType, TTargetEntity>(
        DbModelBuilder modelBuilder,
        Expression<Func<TEntityType, TTargetEntity?>> navigation,
        Expression<Func<TEntityType, int?>> key
        )
        where TEntityType : class
        where TTargetEntity : class
    {
        modelBuilder.Entity<TEntityType>()
            .HasOptional(navigation)
            .WithMany() //Это ограничение EF, иначе не получится XXXId нормально сделать.
                        // https://stackoverflow.com/questions/32313842/mapping-foreign-key-in-hasoptional-withoptionaldependent-relation-in-entity
            .HasForeignKey(key)
            .WillCascadeOnDelete(false);

        _ = modelBuilder.Entity<TEntityType>()
            .HasIndex(key);
    }

    private void ConfigureRecurrentPayments(DbModelBuilder modelBuilder)
    {
        ConfigureProjectSubEntity<RecurrentPayment>(modelBuilder);

        modelBuilder.Entity<RecurrentPayment>()
            .HasRequired(rp => rp.Claim)
            .WithMany(e => e.RecurrentPayments)
            .HasForeignKey(rp => rp.ClaimId)
            .WillCascadeOnDelete(false);

        modelBuilder.Entity<RecurrentPayment>()
            .HasRequired(rp => rp.PaymentType)
            .WithMany()
            .HasForeignKey(rp => rp.PaymentTypeId)
            .WillCascadeOnDelete(false);
    }

    private static void ConfigureProjectSubEntity<TEntity>(DbModelBuilder modelBuilder)
        where TEntity : class, IProjectEntity
    {
        modelBuilder.Entity<TEntity>()
                    .HasRequired(rp => rp.Project)
                    .WithMany()
                    .HasForeignKey(rp => rp.ProjectId)
                    .WillCascadeOnDelete(false);
    }

    private static void ConfigureFinanceOperation(DbModelBuilder modelBuilder)
    {
        _ = modelBuilder.Entity<FinanceOperation>().HasKey(fo => fo.CommentId);

        _ = modelBuilder.Entity<FinanceOperation>()
            .HasOptional(fo => fo.LinkedClaim)
            .WithMany()
            .HasForeignKey(fo => fo.LinkedClaimId);

        _ = modelBuilder.Entity<FinanceOperation>()
            .HasOptional(fo => fo.RecurrentPayment)
            .WithMany()
            .HasForeignKey(fo => fo.RecurrentPaymentId);

        _ = modelBuilder.Entity<FinanceOperation>()
            .HasOptional(fo => fo.RefundedOperation)
            .WithMany()
            .HasForeignKey(fo => fo.RefundedOperationId);

        _ = modelBuilder.Entity<FinanceOperationBankDetails>()
            .HasKey(fobd => fobd.CommentId);

        _ = modelBuilder.Entity<FinanceOperation>()
            .HasOptional(fo => fo.BankDetails)
            .WithRequired();
    }

    private static void ConfigureUser(DbModelBuilder modelBuilder)
    {
        _ = modelBuilder.Entity<User>().HasRequired(u => u.Auth).WithRequiredPrincipal();
        _ = modelBuilder.Entity<UserAuthDetails>().HasKey(uad => uad.UserId);

        _ = modelBuilder.Entity<User>().HasRequired(u => u.Allrpg).WithRequiredPrincipal();
        _ = modelBuilder.Entity<AllrpgUserDetails>().HasKey(a => a.UserId);

        _ = modelBuilder.Entity<User>().HasRequired(u => u.Extra).WithRequiredPrincipal();
        _ = modelBuilder.Entity<UserExtra>().HasKey(a => a.UserId);

        _ = modelBuilder.Entity<User>()
            .HasMany(u => u.ExternalLogins)
            .WithRequired(uel => uel.User)
            .HasForeignKey(uel => uel.UserId);

        modelBuilder.Entity<User>().HasMany(u => u.Subscriptions).WithRequired(s => s.User)
            .WillCascadeOnDelete(true);
        modelBuilder.Entity<UserSubscription>().HasRequired(us => us.Project).WithMany()
            .WillCascadeOnDelete(false);
        modelBuilder.Entity<UserSubscription>()
            .HasOptional(us => us.Claim)
            .WithMany(c => c.Subscriptions)
            .HasForeignKey(us => us.ClaimId)
            .WillCascadeOnDelete(false);

        modelBuilder.Entity<User>()
            .HasMany(u => u.Avatars)
            .WithRequired(a => a.User)
            .HasForeignKey(a => a.UserId)
            .WillCascadeOnDelete(false);

        modelBuilder.Entity<User>()
            .HasOptional(c => c.SelectedAvatar)
            .WithMany()
            .WillCascadeOnDelete(false);
    }

    /// <summary>
    /// Связи, которым каскадное удаление досталось от конвенции EF6 для обязательных связей,
    /// хотя в схеме БД у соответствующих внешних ключей стоит NO ACTION.
    /// </summary>
    /// <remarks>
    /// Сверка схемы с моделью (ADR016, задача P5) нашла 20 таких расхождений. Приводим модель
    /// к схеме, а не наоборот: схема при этом не меняется вообще, а обратный вариант включил бы
    /// каскадное удаление пользователя вместе со всеми его персонажами, заявками и комментариями.
    /// Конвенцию целиком снимать нельзя — 32 внешних ключа получают от неё каскад законно
    /// (например дочерние сущности проекта и таблицы связей many-to-many).
    /// Связь Claim.ResponsibleMasterUser выключена отдельно, там же, где настраивается.
    /// </remarks>
    private static void ConfigureCascadeDeleteOff(DbModelBuilder modelBuilder)
    {
        // Аудит: кто создал и кто изменил. Удаление пользователя не должно уносить
        // созданные им сущности.
        modelBuilder.Entity<Character>().HasRequired(c => c.CreatedBy)
            .WithMany().HasForeignKey(c => c.CreatedById).WillCascadeOnDelete(false);
        modelBuilder.Entity<Character>().HasRequired(c => c.UpdatedBy)
            .WithMany().HasForeignKey(c => c.UpdatedById).WillCascadeOnDelete(false);
        modelBuilder.Entity<CharacterGroup>().HasRequired(g => g.CreatedBy)
            .WithMany().HasForeignKey(g => g.CreatedById).WillCascadeOnDelete(false);
        modelBuilder.Entity<CharacterGroup>().HasRequired(g => g.UpdatedBy)
            .WithMany().HasForeignKey(g => g.UpdatedById).WillCascadeOnDelete(false);
        modelBuilder.Entity<GameReport2DTemplate>().HasRequired(t => t.CreatedBy)
            .WithMany().HasForeignKey(t => t.CreatedById).WillCascadeOnDelete(false);
        modelBuilder.Entity<GameReport2DTemplate>().HasRequired(t => t.UpdatedBy)
            .WithMany().HasForeignKey(t => t.UpdatedById).WillCascadeOnDelete(false);

        // Поселение.
        modelBuilder.Entity<AccommodationInvite>().HasRequired(i => i.Project)
            .WithMany().HasForeignKey(i => i.ProjectId).WillCascadeOnDelete(false);
        // Только To: у From в схеме каскад есть, и модель с ней согласна.
        modelBuilder.Entity<AccommodationInvite>().HasRequired(i => i.To)
            .WithMany().HasForeignKey(i => i.ToClaimId).WillCascadeOnDelete(false);
        modelBuilder.Entity<AccommodationRequest>().HasRequired(r => r.Project)
            .WithMany().HasForeignKey(r => r.ProjectId).WillCascadeOnDelete(false);
        modelBuilder.Entity<ProjectAccommodation>().HasRequired(a => a.Project)
            .WithMany().HasForeignKey(a => a.ProjectId).WillCascadeOnDelete(false);
        // Категория комнат (ADR020): комнаты удаляются вместе с ней, тип проживания — нет, а от
        // проекта каскада нет, как и у соседних таблиц поселения.
        modelBuilder.Entity<ProjectRoomCategory>().HasRequired(c => c.Project)
            .WithMany(p => p.ProjectRoomCategories).HasForeignKey(c => c.ProjectId).WillCascadeOnDelete(false);
        modelBuilder.Entity<ProjectAccommodation>().HasRequired(a => a.RoomCategory)
            .WithMany(c => c.Rooms).HasForeignKey(a => a.RoomCategoryId).WillCascadeOnDelete(true);
        modelBuilder.Entity<ProjectAccommodationType>().HasRequired(t => t.RoomCategory)
            .WithMany(c => c.AccommodationTypes).HasForeignKey(t => t.RoomCategoryId).WillCascadeOnDelete(false);

        // Форум и отметки о прочтении.
        modelBuilder.Entity<ForumThread>().HasRequired(t => t.Project)
            .WithMany(p => p.ForumThreads).HasForeignKey(t => t.ProjectId)
            .WillCascadeOnDelete(false);
        modelBuilder.Entity<ReadCommentWatermark>().HasRequired(w => w.CommentDiscussion)
            .WithMany(d => d.Watermarks).HasForeignKey(w => w.CommentDiscussionId)
            .WillCascadeOnDelete(false);
        modelBuilder.Entity<ReadCommentWatermark>().HasRequired(w => w.Comment)
            .WithMany().HasForeignKey(w => w.CommentId).WillCascadeOnDelete(false);
        modelBuilder.Entity<ReadCommentWatermark>().HasRequired(w => w.User)
            .WithMany().HasForeignKey(w => w.UserId).WillCascadeOnDelete(false);

        // Прочее.
        modelBuilder.Entity<ProjectFieldDropdownValue>().HasRequired(v => v.Project)
            .WithMany().HasForeignKey(v => v.ProjectId).WillCascadeOnDelete(false);
        modelBuilder.Entity<GameReport2DTemplate>().HasRequired(t => t.Project)
            .WithMany(p => p.GameReport2DTemplates).HasForeignKey(t => t.ProjectId)
            .WillCascadeOnDelete(false);
        modelBuilder.Entity<GameReport2DTemplate>().HasRequired(t => t.FirstCharacterGroup)
            .WithMany().HasForeignKey(t => t.FirstCharacterGroupId).WillCascadeOnDelete(false);
        modelBuilder.Entity<GameReport2DTemplate>().HasRequired(t => t.SecondCharacterGroup)
            .WithMany().HasForeignKey(t => t.SecondCharacterGroupId).WillCascadeOnDelete(false);
    }

    private static void ConfigureProjectDetails(DbModelBuilder modelBuilder)
    {
        _ = modelBuilder.Entity<Project>().HasRequired(p => p.Details).WithRequiredPrincipal();
        _ = modelBuilder.Entity<DataModel.ProjectDetails>().HasKey(pd => pd.ProjectId);
        modelBuilder.Entity<KogdaIgraGame>()
            .HasMany(kig => kig.Projects)
            .WithMany(p => p.KogdaIgraGames);

        modelBuilder.Entity<DataModel.ProjectDetails>()
            .HasOptional(pd => pd.ClonedFromProject)
            .WithMany()
            .HasForeignKey(pd => pd.ClonedFromProjectId)
            .WillCascadeOnDelete(false);
    }

    private static void ConfigureMoneyTransfer(DbModelBuilder modelBuilder)
    {
        var entity = modelBuilder.Entity<MoneyTransfer>();
        entity.HasRequired(e => e.Sender).WithMany().WillCascadeOnDelete(false);
        entity.HasRequired(e => e.Receiver).WithMany().WillCascadeOnDelete(false);
        entity.HasRequired(e => e.CreatedBy).WithMany().WillCascadeOnDelete(false);
        entity.HasRequired(e => e.ChangedBy).WithMany().WillCascadeOnDelete(false);

        _ = entity.HasRequired(comment => comment.TransferText).WithRequiredPrincipal();
        _ = modelBuilder.Entity<TransferText>().HasKey(pd => pd.MoneyTransferId);
    }

    IKogdaIgraRepository IUnitOfWork.GetKogdaIgraRepository() => new KogdaIgraRepository(this);
}

public class UserExternalLoginConfiguration : EntityTypeConfiguration<UserExternalLogin>
{
    public UserExternalLoginConfiguration()
    {
        ToTable("UserExternalLogins");

        HasKey(e => e.UserExternalLoginId);

        Property(e => e.Provider)
            .HasMaxLength(450) // важно для уникального индекса
            .HasColumnAnnotation(
                IndexAnnotation.AnnotationName,
                new IndexAnnotation(
                    new IndexAttribute("IX_UserExternalLogin_UserId_Provider", 1) { IsUnique = true }
                )
            );

        Property(e => e.UserId)
            .HasColumnAnnotation(
                IndexAnnotation.AnnotationName,
                new IndexAnnotation(
                    new IndexAttribute("IX_UserExternalLogin_UserId_Provider", 0) { IsUnique = true }
                )
            );
    }
}
