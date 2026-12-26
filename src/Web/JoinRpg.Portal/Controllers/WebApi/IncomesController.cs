using JoinRpg.Data.Interfaces;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.Finances;
using JoinRpg.Helpers;
using JoinRpg.Interfaces;
using JoinRpg.Portal.Helpers;
using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Finances.BudgetItems;
using JoinRpg.Web.Finances.Incomes;
using JoinRpg.Web.Models.Exporters;
using Microsoft.AspNetCore.Mvc;
using static JoinRpg.Portal.Controllers.WebApi.BudgetItemWebMapping;

namespace JoinRpg.Portal.Controllers.WebApi;

/// <summary>
/// Прочие доходы проекта (ADR033). Смотреть может любой мастер. Права на изменения проверяет сервис:
/// без <see cref="Permission.CanManageMoney"/> — только создать доход на себя и один раз записать факт
/// своего дохода; правка и удаление — только с <see cref="Permission.CanManageMoney"/>. Согласования
/// у доходов нет: доход создаётся сразу одобренным.
/// </summary>
[Route("/webapi/{projectId}/incomes/[action]")]
[RequireMaster]
[ApiController]
public class IncomesController(
    IBudgetItemRepository budgetItemRepository,
    IBudgetItemService budgetItemService,
    ICurrentUserAccessor currentUserAccessor,
    IProjectMetadataRepository projectMetadataRepository,
    IExportDataService exportDataService,
    IUriService uriService) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BudgetItemViewModel>>> List(ProjectIdentification projectId)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        return Ok(ToDtos(projectInfo, await budgetItemRepository.GetBudgetItems(projectId, BudgetItemKind.Income)));
    }

    /// <summary>
    /// Доходы, деньги по которым на руках у одного мастера (<c>MasterId</c>): <paramref name="masterId"/> —
    /// мастер страницы «Мои деньги» (<c>Finances/ByMaster/{masterId}</c>), без него — текущий пользователь.
    /// Отдельного права на чужие доходы нет: любой мастер и так видит все доходы проекта
    /// (<see cref="List"/>), и страницу чужого мастера открывает любой мастер.
    /// </summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyList<BudgetItemViewModel>>> My(ProjectIdentification projectId, [FromQuery] UserIdentification? masterId = null)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        return Ok(ToDtos(projectInfo, await budgetItemRepository.GetBudgetItemsByMaster(projectId, masterId ?? currentUserAccessor.UserIdentification, BudgetItemKind.Income)));
    }

    /// <summary>Полные пути категорий доходов с неудалёнными доходами и их предков — подсказки поля «Категория».</summary>
    [HttpGet]
    public async Task<ActionResult<IReadOnlyCollection<string>>> CategoryPathSuggestions(ProjectIdentification projectId)
        => Ok(await budgetItemService.LoadCategoryPathSuggestions(projectId, BudgetItemKind.Income));

    /// <summary>Выгрузка доходов проекта в Excel/CSV — зеркало грида страницы «Доходы».</summary>
    [HttpGet]
    public async Task<ActionResult> Export(ProjectIdentification projectId, string? export)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        var incomes = await budgetItemRepository.GetBudgetItems(projectId, BudgetItemKind.Income);
        var exportType = ExportTypeNameParserHelper.ToExportType(export) ?? ExportType.ExcelXml;
        var masterNames = MasterNames(projectInfo);
        var items = incomes.Select(income => new IncomeExportItem(
            income.BudgetItemId.BudgetItemId,
            CategoryPathText(income),
            income.Name,
            masterNames[income.MasterId],
            income.PlannedQuantity,
            income.PlannedPrice,
            income.ActualQuantity,
            income.ActualPrice,
            income.State.ToView().ToIncomeStatus(income.ActualCost is not null).GetDisplayName(),
            income.OccurredAt,
            income.Description)).ToArray();
        var generator = exportDataService.GetGenerator(exportType, items, new IncomeExporter(uriService));
        return GeneratorResultHelper.Result(projectInfo.ProjectName.Value + ": Доходы", generator);
    }

    [HttpPost]
    public async Task<ActionResult<BudgetItemIdentification>> Create(ProjectIdentification projectId, BudgetItemEditViewModel model)
        => Ok(await budgetItemService.CreateIncome(projectId, ToFields(model)));

    // incomeId биндится типизированным: голое число смёрживается биндером с projectId маршрута
    // и проверяется на совпадение проекта (ProjectEntityIdModelBinder).
    [HttpPost]
    public async Task<ActionResult> Edit(ProjectIdentification projectId, [FromQuery] BudgetItemIdentification incomeId, BudgetItemEditViewModel model)
    {
        if (model.BudgetItemId != incomeId)
        {
            return BadRequest(OtherItemInBody);
        }
        await budgetItemService.EditIncome(incomeId, ToFields(model));
        return Ok();
    }

    /// <summary>«Получил»: запись факта дохода.</summary>
    [HttpPost]
    public async Task<ActionResult> SetActual(ProjectIdentification projectId, [FromQuery] BudgetItemIdentification incomeId, IncomeActualDto model)
    {
        await budgetItemService.SetIncomeActual(incomeId, new BudgetItemActual(model.ActualQuantity, model.ActualPrice, model.OccurredAt));
        return Ok();
    }

    /// <summary>Мягкое удаление дохода (ADR033 §4).</summary>
    [HttpPost]
    public async Task<ActionResult> Delete(ProjectIdentification projectId, [FromQuery] BudgetItemIdentification incomeId)
    {
        await budgetItemService.DeleteIncome(incomeId);
        return Ok();
    }
}
