using System.Reflection;
using JoinRpg.Services.Email;
using JoinRpg.Services.Impl.Accommodation;
using JoinRpg.Services.Impl.Characters;
using JoinRpg.Services.Impl.Claims;
using JoinRpg.Services.Impl.Comments;
using JoinRpg.Services.Impl.Finances;
using JoinRpg.Services.Impl.Posting;
using JoinRpg.Services.Impl.Projects;
using JoinRpg.Services.Impl.Projects.Create;
using JoinRpg.Services.Impl.Projects.Metadata;
using JoinRpg.Services.Impl.Projects.Stale;
using JoinRpg.Services.Impl.Search;
using JoinRpg.Services.Interfaces.Avatars;
using JoinRpg.Services.Interfaces.Drp;
using JoinRpg.Services.Interfaces.Notification;
using JoinRpg.Services.Interfaces.Posting;
using JoinRpg.Services.Interfaces.ProjectAccess;
using JoinRpg.Services.Interfaces.ProjectMetadata;
using JoinRpg.Services.Interfaces.Projects;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Services.Impl;

public static class Services
{
    public static IEnumerable<Type> GetTypes()
    {
        // Здесь — устаревший способ регистрации (Autofac AsImplementedInterfaces().AsSelf()).
        // НИЧЕГО НОВОГО СЮДА НЕ ДОБАВЛЯТЬ — регистрировать сервисы явно в AddJoinDomainServices
        // (TODO: постепенно перенести и существующие регистрации отсюда туда).
        yield return typeof(ProjectService);
        yield return typeof(CreateProjectService);
        yield return typeof(ClaimServiceImpl);
        yield return typeof(SearchServiceImpl);
        yield return typeof(PlotServiceImpl);
        yield return typeof(FinanceOperationsImpl);
        yield return typeof(ForumServiceImpl);
        yield return typeof(FieldSetupServiceImpl);
        yield return typeof(FieldDefaultValueGenerator);
        yield return typeof(AccommodationInviteServiceImpl);
        yield return typeof(AccommodationServiceImpl);
        yield return typeof(CharacterServiceImpl);
        yield return typeof(GameSubscribeService);

        yield return typeof(CloneProjectHelperFactory);

        foreach (var provider in Assembly.GetExecutingAssembly().DefinedTypes.Where(t => t.IsAssignableTo(typeof(ISearchProvider))).Select(t => t.AsType()))
        {
            yield return provider;
        }
    }

    public static IServiceCollection AddJoinDomainServices(this IJoinServiceCollection services)
    {
        return
            services
            .AddJob<ProjectPerformCloseJob>()
            .AddJob<BlockedProjectsReminderJob>()
            .AddJob<BudgetExpensesAlertJob>()
            .AddJob<BudgetMonthlyReportJob>()
            .AddJob<BastiliaGamesSyncDailyJob>()
            .AddJob<DefaultAvatarsBackfillJob>()
#pragma warning disable CS0618 // Разовые починки данных, возвращены для восстановления майского бекапа
            .AddJob<UnhotNpcJob>()
            .AddJob<HidePublicGroupsUnderPrivateJob>()
            .AddJob<FormerMastersBackfillJob>()
            .AddTransient<IPublicGroupVisibilityFixer, PublicGroupVisibilityFixer>()
#pragma warning restore CS0618
            .AddTransient<ICharacterGroupService, CharacterGroupService>()
            .AddTransient<IProjectPropsService, ProjectPropsService>()
            .AddTransient<ICharacterPropsService, CharacterPropsService>()
            .AddTransient<IAccommodationPropsService, AccommodationPropsService>()
            .AddTransient<ICaptainRuleService, CaptainRuleService>()
            .AddTransient<IProjectRolesListService, ProjectRolesListService>()
            .AddTransient<IProjectBadgeTemplateService, ProjectBadgeTemplateService>()
            .AddTransient<IProjectAccessService, ProjectAccessService>()
            .AddTransient<IRespMasterRuleService, RespMasterRuleService>()
            .AddTransient<BudgetCategoryResolver>()
            .AddTransient<IBudgetItemService, BudgetItemService>()
            .AddTransient<IBudgetWidgetService, BudgetWidgetService>()
            .AddTransient<IProjectFinanceSettingsService, ProjectFinanceSettingsService>()
            .AddTransient<IAccommodationTypeService, AccommodationTypeService>()
            .AddTransient<IPaymentsService, PaymentsService>()
            .AddTransient<ILostPaymentsRestoreService, LostPaymentsRestoreService>()
            .AddTransient<CommentHelper>()
            // Операции заявки и форума (IClaimCommentOperation, IForumCommentOperation) регистрируются
            // вместе с ClaimServiceImpl и ForumServiceImpl в GetTypes — как все их интерфейсы.
            .AddTransient<ICommentDiscussionService, CommentDiscussionServiceImpl>()
            .AddTransient<IMassProjectEmailService, MassProjectEmailService>()
            .AddTransient<IClaimNotificationService, ClaimNotificationService>()
            .AddTransient<IClaimRestoreService, ClaimRestoreService>()
            .AddTransient<IExportRestoreService, ExportRestoreService>()
            .AddTransient<IAccommodationNotificationService, AccommodationNotificationService>()
            .AddTransient<AccommodationNotificationTextBuilder>()
            .AddTransient<ForumNotificationService>()
            .AddTransient<MastersNotificationService>()
            .AddTransient<MasterEmailService>()
            .AddTransient<ClaimNotificationTextBuilder>()
            .AddTransient<SubscribeCalculator>()
            .AddTransient<IAdminNotificationService, AdminNotificationServiceImpl>()
            .AddTransient<UserFieldValidator>()
            .AddTransient<FieldSavePreparer>()
            .AddTransient<IUserMergeService, UserMergeService>()
            .AddTransient<UserMergeNotifier>()
            .AddTransient<IChannelControlServiceFactory, ChannelControlServiceFactory>()
            .AddTransient<ISiteBannerService, SiteBannerService>()
            .AddScoped<IJobImpersonator, RobotJobImpersonator>()
            ;
    }

    [Obsolete("После того, как IdPortal заработает, убрать отсюда UserService в отдельную сборку в принципе")]
    public static IServiceCollection AddUserServicesOnly(this IServiceCollection services)
    {
        return services
            .AddTransient<IUserService, UserServiceImpl>()
            .AddSingleton<IVirtualUsersService, VirtualUsersService>()
            .AddTransient<IAvatarService, UserServiceImpl>();
    }
}
