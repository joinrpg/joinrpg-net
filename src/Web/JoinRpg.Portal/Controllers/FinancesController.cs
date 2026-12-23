using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Claims;
using JoinRpg.DataModel;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.Interfaces;
using JoinRpg.Portal.Controllers.Common;
using JoinRpg.Portal.Helpers;
using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Services.Interfaces;
using JoinRpg.Services.Interfaces.Projects;
using JoinRpg.Web.Models;
using JoinRpg.Web.Models.Exporters;
using JoinRpg.Web.Models.Money;
using JoinRpg.Web.UserProfile;
using JoinRpg.WebPortal.Managers.Finances;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers;

[Authorize]
[Route("{projectId}/money/[action]")]
public class FinancesController(
    IProjectRepository projectRepository,
    IExportDataService exportDataService,
    IProjectFinanceSettingsService financeSettingsService,
    IUriService uriService,
    IFinanceReportRepository financeReportRepository,
    IUserRepository userRepository,
    ICurrentUserAccessor currentUserAccessor,
    IProjectMetadataRepository projectMetadataRepository,
    IClaimsRepository claimsRepository,
    IBudgetItemRepository expenseRepository,
    UserProfileDetailsBuilder cardBuilder,
    FinanceReportViewService financeReportViewService
        ) : JoinControllerGameBase
{
    protected readonly IUserRepository UserRepository = userRepository;

    [HttpGet]
    [MasterAuthorize]
    // Панели страницы — острова и данные берут сами
    public ActionResult Setup(ProjectIdentification projectid) => View("Setup", projectid);

    [HttpGet]
    [RequireMaster]
    public async Task<ActionResult> Operations(ProjectIdentification projectid, string export)
  => await GetFinanceOperationsList(projectid, export, fo => fo.MoneyFlowOperation && fo.Approved);

    [HttpGet]
    [RequireMaster]
    public async Task<ActionResult> Moderation(ProjectIdentification projectid, string export)
  => await GetFinanceOperationsList(projectid, export, fo => fo.RequireModeration || (fo.State == FinanceOperationState.Proposed && fo.OperationType == FinanceOperationType.Online));

    private async Task<ActionResult> GetFinanceOperationsList(ProjectIdentification projectid, string export, Func<FinanceOperation, bool> predicate)
    {
        var project = await projectRepository.GetProjectWithFinances(projectid);
        var metadata = await projectMetadataRepository.GetProjectMetadata(new(projectid));
        var operations = project.FinanceOperations.Where(predicate).ToArray();
        var exportType = ExportTypeNameParserHelper.ToExportType(export);
        var viewModel = new FinOperationListViewModel(metadata, uriService,
            operations,
            await LoadOperationListData(operations, withPlayerProfiles: exportType is not null),
            currentUserAccessor.UserIdentificationOrDefault);

        if (exportType == null)
        {
            return View("Operations", viewModel);
        }
        else
        {
            var frontend = new FinanceOperationExporter(uriService, metadata);

            var generator = exportDataService.GetGenerator(exportType.Value, viewModel.Items, frontend);

            return GeneratorResultHelper.Result(project.ProjectName + ": Финансы", generator);
        }
    }

    [MasterAuthorize()]
    [HttpGet]
    public async Task<ActionResult> MoneySummary(ProjectIdentification projectId)
    {
        var viewModel = await financeReportViewService.GetMoneySummaryViewModel(projectId);

        return viewModel is null ? NotFound() : View(viewModel);
    }

    [HttpGet, AllowAnonymous]
    public async Task<ActionResult> SummaryByMaster(string token, ProjectIdentification projectId)
    {
        var guid = new Guid(Convert.FromHexString(token));

        // Токен снятого мастера больше не открывает сводку (ADR019, §1).
        // Проверяем запросом, а не по project.ProjectAcls: GetProjectWithFinances их не включает — была ленивая загрузка.
        if (!await projectRepository.IsActiveMasterExportToken(projectId, guid))
        {
            return Content("Unauthorized");
        }

        var report = await financeReportViewService.GetMasterBalancesReport(projectId);
        if (report is null)
        {
            return NotFound();
        }

        var generator = exportDataService.GetGenerator(ExportType.Csv, report.Balances,
            new MoneySummaryByMasterExporter(uriService));

        return GeneratorResultHelper.Result(report.ProjectName + ": Финансы", generator);
    }

    [MasterAuthorize()]
#pragma warning disable ASP0023 // Route conflict detected between controller actions. There is no one because of [action]
    [HttpGet("{masterId:int}")]
#pragma warning restore ASP0023 // Route conflict detected between controller actions
    public async Task<ActionResult> ByMaster(ProjectIdentification projectId, int masterId)
    {
        var project = await projectRepository.GetProjectWithFinances(projectId);
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        var transfers =
            await financeReportRepository.GetMoneyTransfersForMaster(projectId, masterId);
        var user = await UserRepository.GetRequiredUserInfoExtended(new UserIdentification(masterId));

        var operations = project.FinanceOperations
            .Where(fo => fo.State == FinanceOperationState.Approved)
            .Where(fo => fo.GetPaymentMasterId(projectInfo) == user.UserId)
            .ToArray();

        var payments = projectInfo.ProjectFinanceSettings.PaymentTypes
            .Where(pt => pt.User.UserId == user.UserId)
            .Select(pt => new PaymentTypeSummaryViewModel(pt, project.FinanceOperations))
            .Where(m => m.Total != 0)
            .OrderByDescending(m => m.Total)
            .ToArray();


        var expenses = await expenseRepository.GetBudgetItemsByMaster(projectId, user.UserId, BudgetItemKind.Expense);
        var incomes = await expenseRepository.GetBudgetItemsByMaster(projectId, user.UserId, BudgetItemKind.Income);

        var viewModel = new MoneyInfoForUserViewModel(transfers,
            user,
            uriService,
            operations,
            await LoadOperationListData(operations, withPlayerProfiles: false),
            payments,
            currentUserAccessor,
            projectInfo,
            cardBuilder,
            expenses,
            incomes);
        return View(viewModel);
    }

    /// <summary>
    /// Заголовки заявок с игроками и авторы операций — пачкой на весь список, а не навигациями каждой операции (#5852).
    /// Полные профили игроков с контактами — только для выгрузки.
    /// </summary>
    private async Task<FinOperationListData> LoadOperationListData(IReadOnlyCollection<FinanceOperation> operations, bool withPlayerProfiles)
    {
        var claims = await claimsRepository.GetClaimHeadersWithPlayer(
            [.. operations.Select(fo => new ClaimIdentification(fo.ProjectId, fo.ClaimId)).Distinct()]);
        var authors = await UserRepository.GetRequiredUserInfoHeaders(
            [.. operations.Select(fo => new UserIdentification(fo.Comment.AuthorUserId)).Distinct()]);
        var playerProfiles = withPlayerProfiles
            ? (await UserRepository.GetRequiredUserInfos([.. claims.Select(c => c.Player.UserId).Distinct()])).ToDictionary(u => u.UserId)
            : null;
        return new FinOperationListData(
            claims.ToDictionary(c => c.ClaimId),
            authors.ToDictionary(u => u.UserId),
            playerProfiles);
    }
}
