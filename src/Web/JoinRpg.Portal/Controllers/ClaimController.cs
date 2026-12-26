using Joinrpg.AspNetCore.Helpers;
using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Accommodation;
using JoinRpg.Data.Interfaces.Characters;
using JoinRpg.Data.Interfaces.Claims;
using JoinRpg.DataModel;
using JoinRpg.Domain;
using JoinRpg.Domain.Problems;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.Interfaces;
using JoinRpg.Portal.Controllers.Common;
using JoinRpg.Portal.Infrastructure.Authorization;
using JoinRpg.Services.Interfaces;
using JoinRpg.Web.Models;
using JoinRpg.Web.Models.Accommodation;
using JoinRpg.Web.Models.Helpers;
using JoinRpg.Web.UserProfile;
using JoinRpg.WebPortal.Managers.Comments;
using JoinRpg.WebPortal.Managers.Plots;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;

namespace JoinRpg.Portal.Controllers;

[Route("{ProjectId}/claim/{ClaimId}/[action]")]
public class ClaimController(
    IClaimService claimService,
    IClaimsRepository claimsRepository,
    IFinanceService financeService,
    ICharacterInfoRepository characterInfoRepository,
    IClaimInfoRepository claimInfoRepository,
    IUserRepository UserRepository,
    IPaymentsService paymentsService,
    IProjectMetadataRepository projectMetadataRepository,
    IClaimProblemValidator claimValidator,
    ICurrentUserAccessor currentUserAccessor,
    CharacterPlotViewService characterPlotViewService,
    JoinrpgMarkdownLinkRendererFactory linkRendererFactory,
    IRoomCategoryPlanRepository roomCategoryPlanRepository,
    UserProfileDetailsBuilder cardBuilder,
    DiscussionViewService discussionViewService
    ) : JoinControllerGameBase
{
    [HttpGet("/{projectid}/character/{CharacterId}/apply")]
    [Authorize]
    public async Task<ActionResult> AddForCharacter(CharacterIdentification characterId)
    {
        var character = await characterInfoRepository.GetCharacterInfoOrDefault(characterId);
        if (character == null)
        {
            return NotFound();
        }

        var userInfo = await UserRepository.GetRequiredUserInfoExtended(currentUserAccessor.UserIdentification);
        var projectDetails = await projectMetadataRepository.GetProjectDetails(characterId.ProjectId);

        return View("Add", AddClaimViewModel.Create(
            character,
            userInfo,
            projectDetails,
            await UserRepository.LoadFieldUserLinks(character)));
    }

    [HttpGet("/{projectid}/apply")]
    [Authorize]
    public async Task<ActionResult> AddForGroup(int projectid) => await RedirectToDefaultTemplate(projectid);

    [HttpGet("/{projectid}/roles/{characterGroupId}/apply")]
    [Authorize]
    public async Task<ActionResult> AddForGroup(int projectId, int characterGroupId) => await RedirectToDefaultTemplate(projectId);

    [HttpPost("~/{ProjectId}/claim/add")]
    [Authorize]
    public async Task<ActionResult> Add(AddClaimViewModel viewModel)
    {
        // Вне try: для несуществующего проекта ProjectNotFoundException должна дойти до PortalExceptionHandling (404).
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(new ProjectIdentification(viewModel.ProjectId));

        try
        {
            await claimService.AddClaimFromUser(new CharacterIdentification(viewModel.ProjectId, viewModel.CharacterId),
                viewModel.ClaimText ?? "", Request.GetFieldsToSetFromPost(projectInfo, FieldValueViewModel.HtmlIdPrefix), viewModel.SensitiveDataAllowed);

            return RedirectToAction(
              "SetupProfile",
              "Manage",
              new { checkContactsMessage = true });
        }
        catch (Exception exception)
        {
            AddModelException(exception);
            var projectId = new ProjectIdentification(viewModel.ProjectId);
            var userInfo = await UserRepository.GetRequiredUserInfoExtended(currentUserAccessor.UserIdentification);
            var source = await characterInfoRepository.GetCharacterInfo(
                new CharacterIdentification(projectId, viewModel.CharacterId));
            var projectDetails = await projectMetadataRepository.GetProjectDetails(projectId);
            var postedValues = Request.GetDynamicValuesFromPost(FieldValueViewModel.HtmlIdPrefix);
            viewModel.Fill(
                source,
                userInfo,
                projectDetails,
                await UserRepository.LoadFieldUserLinks(source, postedValues),
                postedValues);
            return base.View(viewModel);
        }
    }

    // Каноничный адрес заявки — короткий. Прежний …/edit работает для старых ссылок; Order = 1 нужен,
    // чтобы Url.Action и RedirectToAction строили короткий.
    [HttpGet("~/{ProjectId}/claim/{ClaimId}")]
    [HttpGet(Order = 1)]
    [Authorize]
    public async Task<ActionResult> Edit(int projectId, int claimId)
    {
        var claim = await claimsRepository.GetClaimWithDetails(new ClaimIdentification(projectId, claimId));
        if (claim is null)
        {
            return NotFound();
        }
        return await ShowClaim(claim);
    }

    private async Task<ActionResult> ShowClaim(Claim claim)
    {
        var error = await WithClaim(claim);
        if (error != null)
        {
            return error;
        }

        var plots = await characterPlotViewService.GetPlotsForCharacter(new CharacterIdentification(claim.ProjectId, claim.CharacterId));


        // Заявка уже найдена через EF, так что промах здесь — рассинхрон, а не 404.
        var claimInfo = await claimInfoRepository.GetClaimInfoOrDefault(claim.GetId())
            ?? throw new InvalidOperationException($"Claim {claim.GetId()} is not found in character aggregate");
        var projectInfo = claimInfo.ProjectInfo;

        // ClaimInfo.Player — лёгкий профиль без связей (#6350), а блоку «другие заявки игрока»
        // и карточке нужны его активные заявки — догружаем полный профиль одиночным запросом.
        var playerInfo = await UserRepository.GetRequiredUserInfoExtended(claimInfo.Player.UserId);

        // Модель строится при любом статусе и даже при выключенном поселении, если тип выбран:
        // панель рисуется только у утверждённой заявки (Edit.cshtml), но тип и комната из неё нужны
        // и строке взноса за проживание, которая от флага поселения не зависит.
        var accommodationModel = projectInfo.AccommodationSettings.Enabled || claimInfo.Claim.AccommodationTypeId is not null
            ? await ShowAccommodationModel(claimInfo.Claim, projectInfo)
            : null;

        // Обсуждение — доменным снимком, а не графом EF-заявки (ADR026, шаг 8). Доступ к заявке проверил
        // WithClaim; снимок, модель и отметка прочтения — в сервисе.
        var discussionModel = await discussionViewService.ShowDiscussion(claimInfo.Claim.CommentDiscussionId, projectInfo)
            ?? throw new InvalidOperationException($"Discussion {claimInfo.Claim.CommentDiscussionId} of claim {claimInfo.ClaimId} is not found");

        // Условия льготы — большой текст, в ProjectInfo их нет (#5112), а способы оплаты со
        // ссылкой/описанием — тоже большие поля ProjectDetails (#5993). Грузим безусловно —
        // довольно частый случай.
        var projectDetails = await projectMetadataRepository.GetProjectDetails(projectInfo);
        var preferentialFeeConditions = projectInfo.ProjectFinanceSettings.PreferentialFeeEnabled
            ? projectDetails.PreferentialFeeConditions
            : null;

        // Кнопка «Как оплатить…» есть только у игрока этой заявки, поэтому способы оплаты
        // показываем только ему.
        var playerPaymentTypes = claimInfo.Claim.PlayerId == currentUserAccessor.UserIdentification
            ? projectDetails.PlayerPaymentTypes
            : null;

        // Разбивка взноса — по снимку заявки; тип и комната — из модели панели «Проживание»,
        // построенной по снимку заявки и плану (ADR022).
        var claimFee = new ClaimFeeViewModel(claim, claimInfo.ClaimInCharacter, currentUserAccessor.UserIdentification,
            paymentsService.GetExternalPaymentUrl, accommodationModel, preferentialFeeConditions, playerPaymentTypes);

        // Предупреждения о других заявках игрока перечисляют их ссылками, а не ссылкой на список
        // ForPlayer (#6089). Имена берём из заголовков. Запрос нужен только для неутверждённой
        // заявки: оба предупреждения (при принятии и при восстановлении) рисуются только в ней.
        IReadOnlyCollection<ClaimWithPlayer> otherClaimsHeaders = claimInfo.Claim.IsApproved
            ? []
            : await claimsRepository.GetClaimsHeadersForPlayer(
                projectInfo.ProjectId, ClaimStatusSpec.Active, claimInfo.Claim.PlayerId);

        var claimViewModel = new ClaimViewModel(currentUserAccessor,
            claim,
            claimInfo,
            playerInfo,
            otherClaimsHeaders,
            discussionModel,
            plots,
            claimValidator,
            claimFee,
            accommodationModel,
            await linkRendererFactory.Load(new ProjectIdentification(claim.ProjectId), plots),
            await UserRepository.LoadFieldUserLinks(claim, projectInfo),
            cardBuilder);

        return View("Edit", claimViewModel);
    }

    /// <summary>
    /// Панель «Проживание»: тип — из метаданных, комната, места и соседи — из плана поселения
    /// (ADR022), имена соседей — одним запросом заголовков.
    /// </summary>
    private async Task<ClaimAccommodationViewModel> ShowAccommodationModel(CharacterClaimInfo claim, ProjectInfo projectInfo)
    {
        if (claim.AccommodationTypeId is not { } typeId)
        {
            return new(claim, projectInfo, plan: null, neighbours: []);
        }

        var plan = await roomCategoryPlanRepository.GetPlanForTypeOrDefault(typeId)
            ?? throw new AccommodationTypeNotFoundException(typeId);
        // Соседи нужны только панели, а она рисуется у утверждённой заявки.
        IReadOnlyCollection<ClaimIdentification> neighbourIds = claim.IsApproved ? plan.GetNeighbours(claim.ClaimId) : [];
        var neighbours = neighbourIds.Count == 0
            ? []
            : (await claimsRepository.GetClaimHeadersWithPlayer(neighbourIds)).Select(header => header.Player).ToArray();

        return new(claim, projectInfo, plan, neighbours);
    }

    // Форма полей отправляется на адрес открытой страницы, поэтому маршруты те же, что у GET.
    [HttpPost("~/{ProjectId}/claim/{ClaimId}")]
    [HttpPost(Order = 1)]
    [Authorize, ValidateAntiForgeryToken]
    public async Task<ActionResult> Edit(int projectId, int claimId, string ignoreMe)
    {
        var claimIdentification = new ClaimIdentification(projectId, claimId);
        var claim = await claimsRepository.GetClaim(claimIdentification);
        if (claim is null)
        {
            return NotFound();
        }
        var error = await WithClaim(claim);
        if (error != null)
        {
            return error;
        }
        try
        {
            var projectInfo = await projectMetadataRepository.GetProjectMetadata(claimIdentification.ProjectId);
            await
              claimService.SaveFieldsFromClaim(claimIdentification, Request.GetFieldsToSetFromPost(projectInfo, FieldValueViewModel.HtmlIdPrefix));
            return RedirectToAction("Edit", "Claim", new { projectId, claimId });
        }
        catch (Exception exception)
        {
            AddModelException(exception);
            return await Edit(projectId, claimId);
        }
    }

    [HttpPost, MasterAuthorize(), ValidateAntiForgeryToken]
    public async Task<ActionResult> ApproveByMaster(int projectId, int claimId, ClaimOperationViewModel viewModel)
    {
        var claim = await claimsRepository.GetClaim(new ClaimIdentification(projectId, claimId));
        if (claim == null)
        {
            return NotFound();
        }

        try
        {
            await
              claimService.ApproveByMaster(claim.GetId(), viewModel.CommentText ?? "");

            return ReturnToClaim(projectId, claimId);
        }
        catch (Exception exception)
        {
            AddModelException(exception);
            return await ShowClaim(claim);
        }
    }

    [HttpPost, MasterAuthorize(), ValidateAntiForgeryToken]
    public async Task<ActionResult> OnHoldByMaster(int projectId, int claimId, ClaimOperationViewModel viewModel)
    {
        var claim = await claimsRepository.GetClaim(new ClaimIdentification(projectId, claimId));
        if (claim == null)
        {
            return NotFound();
        }

        try
        {
            await
              claimService.OnHoldByMaster(claim.GetId(), viewModel.CommentText ?? "");

            return ReturnToClaim(projectId, claimId);
        }
        catch (Exception exception)
        {
            AddModelException(exception);
            return await ShowClaim(claim);
        }
    }

    [HttpPost]
    [MasterAuthorize()]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> DeclineByMaster(int projectId, int claimId, MasterDenialOperationViewModel viewModel)
    {
        var claim = await claimsRepository.GetClaim(new ClaimIdentification(projectId, claimId));
        if (claim == null)
        {
            return NotFound();
        }

        try
        {
            if (!ModelState.IsValid)
            {
                return await ShowClaim(claim);
            }

            await
                claimService.DeclineByMaster(
                    claim.GetId(),
                    (ClaimDenialReason)viewModel.DenialStatus,
                    viewModel.CommentText ?? "",
                    viewModel.DeleteCharacter == MasterDenialExtraActionViewModel.DeleteCharacter);

            return ReturnToClaim(projectId, claimId);
        }
        catch (Exception exception)
        {
            AddModelException(exception);
            return await ShowClaim(claim);
        }
    }

    [HttpPost]
    [MasterAuthorize]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> RestoreByMaster(int projectId, ClaimIdentification claimId, ClaimOperationViewModel viewModel, CharacterIdentification? characterId)
    {
        var claim = await claimsRepository.GetClaim(claimId);
        if (claim == null)
        {
            return NotFound();
        }

        try
        {
            if (characterId is null)
            {
                ModelState.AddModelError("", "Выберите персонажа");
            }
            if (!ModelState.IsValid || characterId is null)
            {
                return await ShowClaim(claim);
            }
            await
              claimService.RestoreByMaster(claimId, viewModel.CommentText ?? "", characterId);

            return ReturnToClaim(claimId);
        }
        catch (Exception exception)
        {
            AddModelException(exception);
            return await ShowClaim(claim);
        }
    }

    [HttpPost]
    [Authorize()]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> DeclineByPlayer(int projectId, int claimId, ClaimOperationViewModel viewModel)
    {
        var claim = await claimsRepository.GetClaim(new ClaimIdentification(projectId, claimId));
        if (claim == null)
        {
            return NotFound();
        }
        if (claim.PlayerUserId != currentUserAccessor.UserId)
        {
            var projectInfo = await projectMetadataRepository.GetProjectMetadata(claim.GetId().ProjectId);
            return NoAccesToProjectView(projectInfo, currentUserAccessor);
        }

        try
        {
            if (!ModelState.IsValid)
            {
                return await ShowClaim(claim);
            }
            await
              claimService.DeclineByPlayer(claim.GetId(), viewModel.CommentText ?? "");

            return ReturnToClaim(projectId, claimId);
        }
        catch (Exception exception)
        {
            AddModelException(exception);
            return await ShowClaim(claim);
        }
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    [MasterAuthorize()]
    public async Task<ActionResult> ChangeResponsible(int projectId, int claimId, UserIdentification responsibleMasterId)
    {
        var claim = await claimsRepository.GetClaim(new ClaimIdentification(projectId, claimId));
        if (claim == null)
        {
            return NotFound();
        }
        try
        {
            await claimService.SetResponsible(claim.GetId(), responsibleMasterId);
            return ReturnToClaim(projectId, claimId);
        }
        catch (Exception exception)
        {
            AddModelException(exception);
            return await ShowClaim(claim);
        }

    }

    [MasterAuthorize()]
    [HttpPost]
    public async Task<ActionResult> Move(int projectId, ClaimIdentification claimId, MoveClaimOperationViewModel viewModel, CharacterIdentification? characterId)
    {
        var claim = await claimsRepository.GetClaim(claimId);
        if (claim == null)
        {
            return NotFound();
        }

        try
        {
            if (characterId is null)
            {
                ModelState.AddModelError("", "Выберите персонажа");
            }
            if (!ModelState.IsValid || characterId is null)
            {
                return await ShowClaim(claim);
            }

            // Перенести в исчерпанный шаблон мастер вправе (#4743), а принять там заявку нельзя.
            // Проверяем до переноса: иначе заявка переедет, а мастер увидит только ошибку принятия.
            if (viewModel.AcceptAfterMove
                && await characterInfoRepository.GetCharacterInfoOrDefault(characterId) is { CharacterTypeInfo: { IsSlot: true, SlotLimit: 0 } } target)
            {
                ModelState.AddModelError("",
                    $"В шаблоне «{target.CharacterName}» не осталось мест: перенести заявку можно, а принять — нет. Снимите отметку «Принять заявку» или увеличьте лимит шаблона.");
                return await ShowClaim(claim);
            }

            await claimService.MoveByMaster(claimId, viewModel.CommentText ?? "", characterId);

            if (viewModel.AcceptAfterMove)
            {
                await claimService.ApproveByMaster(claimId, "");
            }

            return ReturnToClaim(claimId);
        }
        catch (Exception exception)
        {
            AddModelException(exception);
            return await ShowClaim(claim);
        }
    }

    [HttpGet("/{projectId}/myclaim")]
    [Authorize, HttpGet]
    public async Task<ActionResult> MyClaim(ProjectIdentification projectId)
    {
        var claims = await claimsRepository.GetClaimsForPlayer(projectId, currentUserAccessor.UserIdentification, ClaimStatusSpec.Any);

        if (claims.Count == 0)
        {
            return await RedirectToDefaultTemplate(projectId.Value);
        }

        var claimId = claims.TrySelectSingleClaim()?.ClaimId;

        // Если однозначно выбрать заявку нельзя (например, их две), отправляем игрока в список своих заявок
        return claimId != null
            ? ReturnToClaim(projectId.Value, (int)claimId)
            : RedirectToAction(nameof(MyClaimListController.My), "MyClaimList");
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<ActionResult> FinanceOperation(int projectId, int claimId, SubmitPaymentViewModel viewModel)
    {
        var claim = await claimsRepository.GetClaim(new ClaimIdentification(projectId, claimId));
        if (claim == null)
        {
            return NotFound();
        }
        var error = await WithClaim(claim);
        if (error != null)
        {
            return error;
        }
        try
        {
            if (!ModelState.IsValid)
            {
                return await Edit(viewModel.ProjectId, viewModel.ClaimId);
            }


            await
                financeService.FeeAcceptedOperation(new FeeAcceptedOperationRequest()
                {
                    ClaimId = claim.ClaimId,
                    Contents = viewModel.CommentText ?? "",
                    Money = viewModel.Money,
                    OperationDate = viewModel.OperationDate.ToDateTime(TimeOnly.MinValue),
                    PaymentTypeId = new DomainTypes.ProjectMetadata.Payments.PaymentTypeIdentification(viewModel.ProjectId, viewModel.PaymentTypeId),
                });

            return RedirectToAction("Edit", "Claim", new { viewModel.ClaimId, viewModel.ProjectId });
        }
        catch
        {
            return await Edit(viewModel.ProjectId, viewModel.ClaimId);
        }
    }

    [HttpPost]
    [Authorize]
    [ValidateAntiForgeryToken]
    public async Task<ActionResult> TransferClaimPayment(PaymentTransferViewModel data)
    {
        // Заявку-получателя могли не выбрать — [Required] на RecipientClaimId кладёт ошибку в ModelState.
        if (!ModelState.IsValid || data.RecipientClaimId is null)
        {
            return await ShowTransferClaimPayment(data.ProjectId, data.ClaimId);
        }

        try
        {
            await financeService.TransferPaymentAsync(
                new ClaimPaymentTransferRequest
                {
                    ProjectId = data.ProjectId,
                    ClaimId = data.ClaimId,
                    ToClaimId = data.RecipientClaimId.ClaimId,
                    CommentText = data.CommentText,
                    OperationDate = data.OperationDate,
                    Money = data.Money,
                });
            return RedirectToAction(
                "Edit",
                "Claim",
                new { projectId = data.ProjectId, claimId = data.ClaimId });
        }
        catch (Exception e)
        {
            return View(
                "~/Views/Payments/Error.cshtml",
                new ErrorViewModel
                {
                    Title = "Перевод между заявками",
                    Message = $"Ошибка выполнения перевода {data.Money} от заявки {data.ClaimId} к заявке {data.RecipientClaimId}",
                    Description = e.Message,
                    Data = e,
                    ReturnLink = Url.Action("Edit", "Claim", new { projectId = data.ProjectId, claimId = data.ClaimId }),
                    ReturnText = "Вернуться к заявке"
                });
        }
    }

    private async Task<ActionResult?> WithClaim(Claim claim)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(claim.GetId().ProjectId);
        if (!IsPlayerOrMaster(claim, currentUserAccessor.UserIdentification, projectInfo))
        {
            return NoAccesToProjectView(projectInfo, currentUserAccessor);
        }

        return null;
    }

    internal static bool IsPlayerOrMaster(Claim claim, UserIdentification userId, ProjectInfo projectInfo)
        => claim.PlayerUserId == userId.Value || projectInfo.HasMasterAccess(userId);

    [MasterAuthorize(Permission.CanManageMoney), ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<ActionResult> MarkPreferential(int claimid,
        int projectid,
        bool preferential)
    {
        try
        {
            if (!ModelState.IsValid)
            {
                return await Edit(projectid, claimid);
            }

            await
                financeService.MarkPreferential(new MarkPreferentialRequest
                {
                    ProjectId = projectid,
                    ClaimId = claimid,
                    Preferential = preferential,
                });

            return RedirectToAction("Edit", "Claim", new { claimid, projectid });
        }
        catch
        {
            return await Edit(projectid, claimid);
        }
    }

    [ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<ActionResult> RequestPreferentialFee(int projectId, int claimId,
        MarkMeAsPreferentialViewModel viewModel)
    {
        var claim = await claimsRepository.GetClaim(new ClaimIdentification(projectId, claimId));
        if (claim == null)
        {
            return NotFound();
        }
        var error = await WithClaim(claim);
        if (error != null)
        {
            return error;
        }
        try
        {
            if (!ModelState.IsValid)
            {
                return await Edit(viewModel.ProjectId, viewModel.ClaimId);
            }


            await
                financeService.RequestPreferentialFee(new MarkMeAsPreferentialFeeOperationRequest()
                {
                    ProjectId = claim.ProjectId,
                    ClaimId = claim.ClaimId,
                    Contents = viewModel.CommentText ?? "",
                    OperationDate = viewModel.OperationDate.ToDateTime(TimeOnly.MinValue),
                })
                    .ConfigureAwait(false);

            return RedirectToAction("Edit", "Claim", new { viewModel.ClaimId, viewModel.ProjectId });
        }
        catch
        {
            return await Edit(viewModel.ProjectId, viewModel.ClaimId);
        }

    }

    [ValidateAntiForgeryToken]
    [HttpPost]
    public async Task<IActionResult> LeaveGroupAsync(int projectId, int claimId)
    {
        var claim = await claimsRepository.GetClaim(new ClaimIdentification(projectId, claimId));
        if (claim is null)
        {
            return NotFound();
        }
        var error = await WithClaim(claim);
        if (error is not null)
        {
            return error;
        }
        try
        {
            if (!ModelState.IsValid)
            {
                return await Edit(projectId, claimId);
            }

            await claimService.LeaveAccommodationGroupAsync(projectId, claimId);
            return RedirectToAction("Edit", "Claim", new { projectId, claimId });
        }
        catch
        {
            return await Edit(projectId, claimId);
        }
    }

    [HttpGet]
    [Authorize]
    public async Task<ActionResult> TransferClaimPayment(int projectId, int claimId) => await ShowTransferClaimPayment(projectId, claimId);

    /// <summary>
    /// Форма перевода. При повторном показе после ошибки введённые значения берутся из ModelState.
    /// </summary>
    private async Task<ActionResult> ShowTransferClaimPayment(int projectId, int claimId)
    {
        var claim = await claimsRepository.GetClaim(new ClaimIdentification(projectId, claimId));
        if (claim == null)
        {
            return NotFound();
        }
        var error = await WithClaim(claim);
        if (error != null)
        {
            return error;
        }


        var claims = await claimsRepository.GetClaimHeadersWithPlayer(
            new ProjectIdentification(projectId),
            ClaimStatusSpec.ActiveOrOnHold);
        if (!claims.Any(c => c.ClaimId.ClaimId != claimId))
        {
            return View(
                "~/Views/Payments/Error.cshtml",
                new ErrorViewModel
                {
                    Title = "Ошибка",
                    Message = "Невозможно выполнить перевод, так как нет активных или отложенных заявок",
                    ReturnLink = Url.Action("Edit", "Claim", new { projectId, claimId }),
                    ReturnText = "Вернуться к заявке"
                });
        }

        // Заявка уже найдена через EF, так что промах здесь — рассинхрон, а не 404.
        var snapshot = await claimInfoRepository.GetClaimInCharacterOrDefault(claim.GetId())
            ?? throw new InvalidOperationException($"Claim {claim.GetId()} is not found in character aggregate");

        return View("PaymentTransfer", new PaymentTransferViewModel(snapshot));
    }

    private async Task<ActionResult> RedirectToDefaultTemplate(int projectid)
    {
        var projectInfo = await projectMetadataRepository.GetProjectMetadata(new ProjectIdentification(projectid));

        if (projectInfo.ClaimSettings.DefaultTemplate is CharacterIdentification defaultId)
        {
            return RedirectToAction("AddForCharacter", new { projectid, defaultId.CharacterId });
        }

        return Redirect($"/{projectInfo.ProjectId.Value}/default-slot-not-set");
    }

    private RedirectToActionResult ReturnToClaim(int projectId, int claimId) => RedirectToAction("Edit", "Claim", new { claimId, projectId });

    private RedirectToActionResult ReturnToClaim(ClaimIdentification claimId) => RedirectToAction("Edit", "Claim", new { claimId.ClaimId, ProjectId = claimId.ProjectId.Id });
}
