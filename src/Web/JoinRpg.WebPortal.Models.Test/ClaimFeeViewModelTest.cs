using JoinRpg.DataModel;
using JoinRpg.DataModel.Extensions;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters.Claims;
using JoinRpg.DomainTypes.ProjectMetadata.Payments;
using JoinRpg.Web.Claims.Finance;

namespace JoinRpg.WebPortal.Models.Test;

/// <summary>
/// Когда в заявке виден блок взноса — а с ним и кнопки «Отметить оплату…» и «Изменить взнос».
/// </summary>
public class ClaimFeeViewModelTest
{
    private readonly MockedProject mock = new();

    private ClaimFeeViewModel Build(Claim claim, User? currentUser = null,
        IReadOnlyCollection<PaymentTypePlayerInfo>? playerPaymentTypes = null)
    {
        var claimInCharacter = new ClaimInCharacter(mock.GetCharacterInfo(claim.Character), claim.GetId());
        return new ClaimFeeViewModel(
            claim,
            claimInCharacter,
            new UserIdentification((currentUser ?? mock.Master).UserId),
            _ => null,
            accommodation: null,
            preferentialFeeConditions: null,
            playerPaymentTypes);
    }

    [Fact]
    public void NoFee_PaidAccommodationNotSelected_FeeShown()
    {
        // #5646: взноса в проекте нет, поселение платное, а проживание в заявке не выбрано —
        // мастер всё равно должен иметь возможность отметить оплату.
        mock.Project.Details.EnableAccommodation = true;
        _ = mock.CreateAccommodationType("Домик", cost: 1000);
        mock.ReInitProjectInfo();
        var claim = mock.CreateApprovedClaim(mock.CreateCharacter("Бездомный"), mock.Player);

        var model = Build(claim);

        model.AccommodationFee.ShouldBe(0);
        model.ShowFee.ShouldBeTrue();
    }

    [Fact]
    public void NoFee_AccommodationDisabled_FeeHidden()
    {
        _ = mock.CreateAccommodationType("Домик", cost: 1000);
        mock.ReInitProjectInfo();
        var claim = mock.CreateApprovedClaim(mock.CreateCharacter("Бесплатный"), mock.Player);

        Build(claim).ShowFee.ShouldBeFalse();
    }

    [Fact]
    public void NoFee_OnlyFreeAccommodation_FeeHidden()
    {
        mock.Project.Details.EnableAccommodation = true;
        _ = mock.CreateAccommodationType("Своя палатка", cost: 0);
        mock.ReInitProjectInfo();
        var claim = mock.CreateApprovedClaim(mock.CreateCharacter("Турист"), mock.Player);

        Build(claim).ShowFee.ShouldBeFalse();
    }

    /// <summary>
    /// Операция игрока на кассу <paramref name="cashOwner"/> в состоянии <paramref name="state"/>.
    /// </summary>
    private FinanceOperation AddPayment(Claim claim, User cashOwner, FinanceOperationState state)
    {
        var cash = mock.CreateCashPaymentType(cashOwner);
        var operation = new FinanceOperation
        {
            CommentId = 1000 + claim.FinanceOperations.Count,
            Claim = claim,
            ClaimId = claim.ClaimId,
            ProjectId = mock.Project.ProjectId,
            OperationType = FinanceOperationType.Submit,
            State = state,
            MoneyAmount = 500,
            OperationDate = DateTime.UtcNow,
            PaymentTypeId = cash.PaymentTypeId,
            PaymentType = cash,
        };
        claim.FinanceOperations.Add(operation);
        return operation;
    }

    private static FinanceOperationViewModel Row(ClaimFeeViewModel model, FinanceOperation operation)
        => model.FinanceOperations.Single(fo => fo.Id == operation.CommentId);

    [Fact]
    public void ProposedPayment_MoneyMaster_GetsModerationButton()
    {
        var claim = mock.CreateApprovedClaim(mock.CreateCharacter("Платящий"), mock.Player);
        var operation = AddPayment(claim, mock.Master, FinanceOperationState.Proposed);

        Row(Build(claim), operation).FinanceModeration.ShouldNotBeNull()
            .OperationId.FinanceOperationId.ShouldBe(operation.CommentId);
    }

    [Fact]
    public void ApprovedPayment_HasNoModerationButton()
    {
        var claim = mock.CreateApprovedClaim(mock.CreateCharacter("Заплативший"), mock.Player);
        var operation = AddPayment(claim, mock.Master, FinanceOperationState.Approved);

        Row(Build(claim), operation).FinanceModeration.ShouldBeNull();
    }

    [Fact]
    public void ProposedPayment_PlayerAndForeignCashier_HaveNoModerationButton()
    {
        var cashier = mock.CreateMaster("Кассир");
        mock.Project.ProjectAcls.Single(acl => acl.UserId == cashier.UserId).CanManageMoney = false;
        var claim = mock.CreateApprovedClaim(mock.CreateCharacter("Платящий"), mock.Player);
        var operation = AddPayment(claim, mock.Master, FinanceOperationState.Proposed);

        Row(Build(claim, mock.Player), operation).FinanceModeration.ShouldBeNull();
        Row(Build(claim, cashier), operation).FinanceModeration.ShouldBeNull();
    }

    [Fact]
    public void HasModeratableFinanceOperations_OnlyForProposedPaymentThatUserCanModerate()
    {
        var claim = mock.CreateApprovedClaim(mock.CreateCharacter("Платящий"), mock.Player);
        _ = AddPayment(claim, mock.Master, FinanceOperationState.Approved);

        Build(claim).HasModeratableFinanceOperations.ShouldBeFalse();

        _ = AddPayment(claim, mock.Master, FinanceOperationState.Proposed);

        Build(claim).HasModeratableFinanceOperations.ShouldBeTrue();
        Build(claim, mock.Player).HasModeratableFinanceOperations.ShouldBeFalse();
    }

    private PaymentTypePlayerInfo Method(int id, string name, string? paymentLink = null, string? description = null,
        PaymentTypeKind typeKind = PaymentTypeKind.Custom, bool isDefault = false)
        => new(new PaymentTypeIdentification(new ProjectIdentification(mock.Project.ProjectId), id), name,
            paymentLink is null ? null : new Uri(paymentLink), PaymentLinkKind.Redirect, description, typeKind, isDefault);

    [Fact]
    public void PaymentMethodsDialog_Shown_WhenSomeMethodHasLinkOrDescription()
    {
        var claim = mock.CreateApprovedClaim(mock.CreateCharacter("Платящий"), mock.Player);

        // Порядок из БД не гарантирован — модель сортирует по названию
        var model = Build(claim, playerPaymentTypes:
        [
            Method(1, "Наличными", description: "Отдайте мастеру"),
            Method(2, "Карта", paymentLink: "https://pay.example.com/1"),
            Method(3, "Пустой"),
        ]);

        model.ShowPaymentMethodsDialog.ShouldBeTrue();
        // Пустой метод скрыт, остальные — по названию
        model.PlayerPaymentMethods.Select(m => m.Name).ShouldBe(["Карта", "Наличными"]);
    }

    [Fact]
    public void PaymentMethods_DefaultMethodGoesFirst_ThenByName()
    {
        // #6117: основной метод оплаты показываем первым, остальные — по алфавиту
        var claim = mock.CreateApprovedClaim(mock.CreateCharacter("Платящий"), mock.Player);

        var model = Build(claim, playerPaymentTypes:
        [
            Method(1, "Карта", paymentLink: "https://pay.example.com/1"),
            Method(2, "Банк", paymentLink: "https://pay.example.com/2"),
            Method(3, "СБП", paymentLink: "https://pay.example.com/3", isDefault: true),
            // Имя наличных в базе техническое («cash») — сортируются по отображаемому «Наличными»
            Method(4, "cash", paymentLink: "https://pay.example.com/4", typeKind: PaymentTypeKind.Cash),
        ]);

        model.PlayerPaymentMethods.Select(m => (m.Name, m.IsRecommended))
            .ShouldBe([("СБП", true), ("Банк", false), ("Карта", false), ("Наличными", false)]);
    }

    [Fact]
    public void PaymentMethods_LinkGetsClaimIdOfThisClaim()
    {
        var claim = mock.CreateApprovedClaim(mock.CreateCharacter("Платящий"), mock.Player);

        var model = Build(claim, playerPaymentTypes:
        [
            Method(1, "Карта", paymentLink: "https://pay.example.com/?order={claimId}"),
        ]);

        model.PlayerPaymentMethods.Single().PaymentLink!.AbsoluteUri
            .ShouldBe($"https://pay.example.com/?order=ClaimId%28{mock.Project.ProjectId}-{claim.ClaimId}%29");
    }

    [Fact]
    public void PaymentMethods_CashMethodNamedByKind()
    {
        // #6117: имя наличных в базе техническое («cash») — игроку показываем «Наличными»
        var claim = mock.CreateApprovedClaim(mock.CreateCharacter("Платящий"), mock.Player);

        var model = Build(claim, playerPaymentTypes:
        [
            Method(1, "cash", description: "Отдайте мастеру", typeKind: PaymentTypeKind.Cash),
        ]);

        model.PlayerPaymentMethods.Single().Name.ShouldBe("Наличными");
    }

    [Fact]
    public void PaymentMethods_SerializedToWasmIsland_AsPlainArray()
    {
        // Коллекция уходит параметром в WebAssembly-остров ClaimPaymentMethodsButton: Blazor
        // ищет параметр по имени конкретного типа, а компиляторный тип collection expression
        // (<>z__ReadOnlyList) в WASM-клиенте не находится — остров падает целиком. Падение
        // видно только в браузере (blazor-error-ui), этот тест фиксирует runtime-тип.
        var claim = mock.CreateApprovedClaim(mock.CreateCharacter("Платящий"), mock.Player);

        var model = Build(claim, playerPaymentTypes: [Method(1, "Карта", paymentLink: "https://pay.example.com/1")]);

        model.PlayerPaymentMethods.ShouldBeOfType<ClaimPaymentMethodView[]>();
    }

    [Fact]
    public void PaymentMethodsDialog_Hidden_WithoutMethods()
    {
        var claim = mock.CreateApprovedClaim(mock.CreateCharacter("Бесплатный"), mock.Player);

        // Контроллер передаёт методы только игроку заявки: мастер и игрок проекта без ссылок
        // получают одно и то же — пустой список
        Build(claim).ShowPaymentMethodsDialog.ShouldBeFalse();
        Build(claim, playerPaymentTypes: []).ShowPaymentMethodsDialog.ShouldBeFalse();
    }
}
