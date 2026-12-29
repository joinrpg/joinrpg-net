using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Claims;
using JoinRpg.DataModel;
using JoinRpg.Domain;
using JoinRpg.Domain.Problems;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.Interfaces;
using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Web.Claims.UnifiedGrid;
using JoinRpg.Web.Models.ClaimList;
using JoinRpg.Web.Models.Exporters;
using JoinRpg.WebPortal.Managers.UnifiedGrid;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers;

/// <summary>
/// Старые списки заявок. Почти все переехали на грид <c>/{projectId}/claims</c> и остались
/// редиректами (ADR027 §6); своими страницами живут только те, чьих фильтров в гриде ещё нет.
/// </summary>
[Route("{ProjectId}/claims/[action]")]
public class ClaimListController(
    IClaimsRepository claimsRepository,
    IClaimProblemValidator claimValidator,
    IProjectMetadataRepository projectMetadataRepository,
    ICurrentUserAccessor currentUserAccessor,
    ClaimListExportService claimListExportService,
    IClaimsGridUriLocator claimsGridUriLocator
        ) : Common.JoinControllerGameBase
{

    #region implementation

    /// <param name="claimInfos">
    /// Уже загруженные <see cref="ClaimInfo"/>, если вызывающий строил их для отбора заявок. Иначе
    /// собираются здесь. Передавать стоит: иначе персонажи и профили грузились бы дважды.
    /// </param>
    private async Task<ActionResult> ShowMasterClaimList(
        ProjectIdentification projectId,
        string export,
        string title,
        IReadOnlyCollection<Claim> claims,
        ClaimStatusSpec claimStatusSpec,
        IReadOnlyDictionary<ClaimIdentification, ClaimInfo>? claimInfos = null)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(projectId);
        var exportType = ExportTypeNameParserHelper.ToExportType(export);
        claimInfos ??= await claimListExportService.LoadClaimInfos(claims);

        IReadOnlyList<ClaimInfo> claimsList = [.. claims.Select(c => claimInfos[c.GetId()])];

        if (exportType == null)
        {
            var unreadComments = await claimsRepository.GetUnreadDiscussionsForClaims(projectId, claimStatusSpec, currentUserAccessor.UserId, hasMasterAccess: true);

            var view = new ClaimListViewModel(currentUserAccessor, claimsList, unreadComments, title, projectInfo, claimValidator);
            return View("Index", view);
        }
        else
        {
            return await claimListExportService.ExportClaimList(projectId, claimsList, title, exportType.Value);
        }
    }

    /// <summary>
    /// 301, а не 302: на списки и их выгрузки бывают внешние закладки. По той же причине
    /// пробрасывается <paramref name="export"/>.
    /// </summary>
    private RedirectResult RedirectToGrid(ProjectIdentification projectId, UgFilterView filter, string? export)
        => RedirectPermanent(claimsGridUriLocator.GetGridUri(projectId, filter, export).AbsoluteUri);

    // Без id группы или мастера (не указан, не разобрался) — 404: иначе фильтр молча пропал бы, и
    // браузер закешировал бы редирект на список всего проекта. То же для мастера ниже.
    private ActionResult RedirectToGroupGrid(ProjectIdentification projectId, UgStatusFilterView status, CharacterGroupIdentification? group, string? export)
        => group is null ? NotFound() : RedirectToGrid(projectId, new UgFilterView(status, Group: group), export);

    private ActionResult RedirectToMasterGrid(
        ProjectIdentification projectId,
        UgStatusFilterView status,
        UserIdentification? responsible,
        string? export,
        UgProblemFilterView problems = UgProblemFilterView.None)
        => responsible is null ? NotFound() : RedirectToGrid(projectId, new UgFilterView(status, problems, Responsible: responsible), export);

    #endregion

    #region Редиректы на грид (ADR027 §6)

    // Список заявок игрока удалён: заявки перечисляются прямо на странице заявки (#6089).
    // Фильтра «по игроку» в гриде нет, поэтому редирект просто на общий список заявок.
    [HttpGet, MasterAuthorize()]
    public ActionResult ForPlayer(ProjectIdentification projectId)
        => RedirectToPage("/GamePages/Claims", new { projectId = projectId.Value });

    [HttpGet("~/{ProjectId}/roles/{CharacterGroupId}/discussing")]
    [MasterAuthorize()]
    public ActionResult ListForGroupDirect(int projectId, int characterGroupId, string export)
    {
        return RedirectToActionPermanent("Details", "Game", new { ProjectId = projectId });
    }

    [HttpGet("~/{ProjectId}/roles/{CharacterGroupId}/claims")]
    [MasterAuthorize()]
    public ActionResult ListForGroup(ProjectIdentification projectId, CharacterGroupIdentification? characterGroupId, string? export)
        => RedirectToGroupGrid(projectId, UgStatusFilterView.Active, characterGroupId, export);

    [HttpGet, MasterAuthorize()]
    public ActionResult DiscussingForGroup(ProjectIdentification projectId, CharacterGroupIdentification? characterGroupId, string? export)
        => RedirectToGroupGrid(projectId, UgStatusFilterView.Discussion, characterGroupId, export);

    [HttpGet, MasterAuthorize()]
    public ActionResult ResponsibleDiscussing(ProjectIdentification projectId, UserIdentification? responsibleMasterId, string? export)
        => RedirectToMasterGrid(projectId, UgStatusFilterView.Discussion, responsibleMasterId, export);

    [HttpGet, MasterAuthorize()]
    public ActionResult ResponsibleOnHold(ProjectIdentification projectId, UserIdentification? responsibleMasterId, string? export)
        => RedirectToMasterGrid(projectId, UgStatusFilterView.OnHold, responsibleMasterId, export);

    [HttpGet("~/{ProjectId}/claims/for-master/{ResponsibleMasterId}")]
    [MasterAuthorize()]
    public ActionResult Responsible(ProjectIdentification projectId, UserIdentification? responsibleMasterId, string? export)
        => RedirectToMasterGrid(projectId, UgStatusFilterView.Active, responsibleMasterId, export);

    // Проблемы — среди заявок любого статуса: у отклонённых и у удалённых персонажей они тоже бывают.
    [HttpGet("~/{ProjectId}/claims/problems-for-master/{ResponsibleMasterId}")]
    [MasterAuthorize()]
    public ActionResult ResponsibleProblems(ProjectIdentification projectId, UserIdentification? responsibleMasterId, string? export)
        => RedirectToMasterGrid(projectId, UgStatusFilterView.All, responsibleMasterId, export, UgProblemFilterView.WithProblems);

    [HttpGet, MasterAuthorize()]
    public ActionResult Problems(ProjectIdentification projectId, string? export)
        => RedirectToGrid(projectId, new UgFilterView(UgStatusFilterView.All, UgProblemFilterView.WithProblems), export);

    [HttpGet, MasterAuthorize()]
    public ActionResult ActiveList(ProjectIdentification projectId, string? export)
        => RedirectToGrid(projectId, new UgFilterView(UgStatusFilterView.Active), export);

    [HttpGet, MasterAuthorize()]
    public ActionResult DeclinedList(ProjectIdentification projectId, string? export)
        => RedirectToGrid(projectId, new UgFilterView(UgStatusFilterView.Archive), export);

    [HttpGet, MasterAuthorize()]
    public ActionResult Discussing(ProjectIdentification projectId, string? export)
        => RedirectToGrid(projectId, new UgFilterView(UgStatusFilterView.Discussion), export);

    [HttpGet, MasterAuthorize()]
    public ActionResult OnHoldList(ProjectIdentification projectId, string? export)
        => RedirectToGrid(projectId, new UgFilterView(UgStatusFilterView.OnHold), export);

    [HttpGet, MasterAuthorize()]
    public ActionResult WaitingForFee(ProjectIdentification projectId, string? export)
        => RedirectToGrid(projectId, new UgFilterView(UgStatusFilterView.Approved, UgProblemFilterView.Finance), export);

    [HttpGet, MasterAuthorize()]
    public ActionResult SomeFieldsToFill(ProjectIdentification projectId, string? export)
        => RedirectToGrid(projectId, new UgFilterView(UgStatusFilterView.Approved, UgProblemFilterView.PlayerToFill), export);

    #endregion

    [HttpGet("~/{ProjectId}/claims/without-roomtype")]
    [MasterAuthorize()]
    public Task<ActionResult> ListWithoutRoomType(ProjectIdentification projectId, string export) =>
        ListForRoomType(projectId, null, export);

    [HttpGet("~/{ProjectId}/claims/by-roomtype/{roomTypeId?}")]
    [MasterAuthorize()]
    public async Task<ActionResult> ListForRoomType(ProjectIdentification projectId, int? roomTypeId, string export)
    {
        var claims = await claimsRepository.GetClaimsForRoomType(projectId, ClaimStatusSpec.Active, roomTypeId);

        string title;
        if (roomTypeId == null)
        {
            title = "Заявки без поселения";
        }
        else
        {
            var projectMetadata = await projectMetadataRepository.GetProjectMetadata(projectId);
            // OrDefault, а не GetTypeById: id приходит параметром фильтра, и промах — это 404,
            // а не исключение. Раньше запрос за типом вообще не учитывал проект и падал 500-й.
            var roomType = projectMetadata.AccommodationSettings.GetTypeByIdOrDefault(
                new AccommodationTypeIdentification(projectId, roomTypeId.Value));
            if (roomType is null)
            {
                return NotFound();
            }

            title = "Заявки с поселением:" + roomType.Name;
        }

        return await ShowMasterClaimList(projectId, export, title, claims, ClaimStatusSpec.Active);
    }

    // Точной замены в гриде нет (ADR027 §6): фильтр «Финансы» смешивает эти заявки с долгами принятых.
    [HttpGet, MasterAuthorize()]
    public async Task<ActionResult> PaidDeclined(ProjectIdentification projectid, string export)
    {
        var loadedClaims = await claimsRepository.GetClaims(projectid, ClaimStatusSpec.InActive);
        var claimInfos = await claimListExportService.LoadClaimInfos(loadedClaims);
        var claims =
            loadedClaims
            .Where(claim => claimInfos[claim.GetId()].ClaimInCharacter.Claim.Finance.FeePaid > 0)
            .ToList();

        return await ShowMasterClaimList(projectid, export, "Оплаченные отклоненные заявки", claims, ClaimStatusSpec.InActive, claimInfos);
    }

    [HttpGet, MasterAuthorize()]
    public async Task<ActionResult> ByAssignedField(int projectfieldid, ProjectIdentification projectid, string export)
    {
        var claims = await claimsRepository.GetClaims(projectid, ClaimStatusSpec.Active);
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(new(projectid));
        var fieldId = new ProjectFieldIdentification(projectid, projectfieldid);
        var field = projectInfo.GetFieldById(fieldId);

        return await ShowMasterClaimList(projectid, export, "Поле (проставлено): " + field.Name, claims.Where(c => c.GetSingleField(projectInfo, fieldId)!.HasEditableValue)
                .ToList(),
                ClaimStatusSpec.Active
        );
    }

    [HttpGet, MasterAuthorize()]
    public async Task<ActionResult> ByUnAssignedField(int projectfieldid, ProjectIdentification projectid, string export)
    {
        var claims = await claimsRepository.GetClaims(projectid, ClaimStatusSpec.Active);
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(new(projectid));
        var fieldId = new ProjectFieldIdentification(projectid, projectfieldid);
        var field = projectInfo.GetFieldById(fieldId);

        return await ShowMasterClaimList(projectid, export, "Поле (непроставлено): " + field.Name, claims.Where(c => !c.GetSingleField(projectInfo, fieldId)!.HasEditableValue)
                .ToList(),
                ClaimStatusSpec.Active
        );
    }
}
