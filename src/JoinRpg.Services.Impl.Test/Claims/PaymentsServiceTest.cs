using JoinRpg.DataModel.Finances;
using JoinRpg.DomainTypes.Characters.Claims.Finances;
using JoinRpg.Services.Impl.Claims;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Services.Impl.Test.Claims;

/// <summary>Кто может вручную списать деньги по подписке.</summary>
public class PaymentsServiceTest : ClaimServiceTestBase
{
    // Банк, ссылки и HTTP до проверки прав и статуса подписки не нужны, поэтому не подделываются.
    private PaymentsService CreateService(int currentUserId)
    {
        var currentUser = CreateCurrentUser(currentUserId);
        return new PaymentsService(
            unitOfWork,
            uriService: null!,
            bankSecrets: null!,
            currentUser,
            new Lazy<IClaimNotificationService>(claimNotifications),
            NullLogger<PaymentsService>.Instance,
            metadataRepository,
            new FakeClaimInfoRepository(mock),
            new CommentHelper(currentUser),
            clientFactory: null!);
    }

    private RecurrentPayment CreateInactiveRecurrentPayment()
    {
        var claim = mock.CreateClaim(mock.CreateCharacter("Вася"), mock.Player);
        var paymentType = mock.CreateCashPaymentType();
        mock.ReInitProjectInfo();
        return new RecurrentPayment
        {
            ProjectId = claim.ProjectId,
            Project = mock.Project,
            ClaimId = claim.ClaimId,
            Claim = claim,
            PaymentTypeId = paymentType.PaymentTypeId,
            PaymentType = paymentType,
            PaymentAmount = 100,
            Status = RecurrentPaymentStatus.Created,
        };
    }

    [Fact]
    public async Task PerformRecurrentPayment_WithoutManageMoney_Throws()
    {
        var payment = CreateInactiveRecurrentPayment();
        var master = mock.CreateMaster("Безденежный");
        mock.Project.ProjectAcls.Single(acl => acl.UserId == master.UserId).CanManageMoney = false;
        mock.ReInitProjectInfo();

        _ = await Should.ThrowAsync<JoinRpgInvalidUserException>(
            () => CreateService(master.UserId).PerformRecurrentPaymentAsync(payment, amount: null));
    }

    /// <summary>Мастер с правом на деньги проверку проходит: неактивная подписка просто не списывается.</summary>
    [Fact]
    public async Task PerformRecurrentPayment_WithManageMoney_PassesAccessCheck()
    {
        var payment = CreateInactiveRecurrentPayment();

        (await CreateService(mock.Master.UserId).PerformRecurrentPaymentAsync(payment, amount: null)).ShouldBeNull();
    }
}
