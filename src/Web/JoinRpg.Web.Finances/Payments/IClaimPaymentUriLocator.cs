using JoinRpg.DomainTypes;

namespace JoinRpg.Web.Finances.Payments;

/// <summary>
/// Адреса возврата из банка после онлайн-оплаты взноса по заявке (<c>PaymentsController</c>).
/// </summary>
/// <remarks>
/// Эти адреса уходят в банк, и ошибку в них увидят только плательщики, — каждый закреплён тестом маршрутов.
/// </remarks>
public interface IClaimPaymentUriLocator
{
    /// <summary>Куда банк возвращает плательщика после успешной оплаты.</summary>
    Uri GetPaymentSuccessUri(ClaimIdentification claimId);

    /// <summary>Куда банк возвращает плательщика после неудавшейся оплаты.</summary>
    Uri GetPaymentFailUri(ClaimIdentification claimId);

    /// <summary>Куда банк возвращает плательщика после оплаты через СБП: обновить статус платежа и вернуться к заявке.</summary>
    Uri GetUpdatePaymentUri(FinanceOperationIdentification operationId);
}
