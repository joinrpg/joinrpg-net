namespace JoinRpg.DomainTypes.ProjectMetadata.Payments;

/// <summary>
/// Что игрок видит о способе оплаты: название, ссылка на страницу оплаты и описание.
/// Большие поля — в <see cref="ProjectMetadata.ProjectDetails"/>, не в ProjectInfo (#5993).
/// </summary>
/// <param name="PaymentLink">
/// Ссылка оплаты. В EF-сущности хранится строкой (EF6 не мапит Uri), в доменный снимок попадает
/// типизированной: запись валидируется в <c>ProjectFinanceSettingsService</c> (абсолютный
/// http/https), а чтение через <c>Uri.TryCreate</c> переживает правку базы руками.
/// Может содержать шаблон <see cref="ClaimIdPlaceholder"/>: игроку отдавать ссылку через
/// <see cref="GetPaymentLinkFor"/>, а не напрямую.
/// </param>
/// <param name="TypeKind">Вид способа оплаты: у наличных <paramref name="Name"/> — техническое,
/// показывать игроку название по виду («Наличными»).</param>
/// <param name="IsDefault">Основной способ оплаты проекта — показываем игроку первым.</param>
public record PaymentTypePlayerInfo(
    PaymentTypeIdentification PaymentTypeId,
    string Name,
    Uri? PaymentLink,
    PaymentLinkKind LinkKind,
    string? Description,
    PaymentTypeKind TypeKind,
    bool IsDefault)
{
    /// <summary>Шаблон в ссылке оплаты, вместо которого подставляется идентификатор заявки.</summary>
    public const string ClaimIdPlaceholder = "{claimId}";

    /// <summary>
    /// Ссылка оплаты для конкретной заявки: <see cref="ClaimIdPlaceholder"/> (без учёта регистра)
    /// заменяется на <see cref="ClaimIdentification"/> в виде <c>ClaimId(1-1)</c>, экранированный для URL.
    /// </summary>
    /// <returns>Ссылку без шаблона — как есть; <c>null</c>, только если ссылки нет.</returns>
    public Uri? GetPaymentLinkFor(ClaimIdentification claimId)
    {
        ArgumentNullException.ThrowIfNull(claimId);
        if (PaymentLink is null)
        {
            return null;
        }

        // Шаблон ищем в исходной строке: в AbsoluteUri фигурные скобки уже экранированы (%7B…%7D)
        var original = PaymentLink.OriginalString;
        if (!original.Contains(ClaimIdPlaceholder, StringComparison.OrdinalIgnoreCase))
        {
            return PaymentLink;
        }

        var substituted = original.Replace(ClaimIdPlaceholder, Uri.EscapeDataString(claimId.ToString()),
            StringComparison.OrdinalIgnoreCase);
        // Подставляются только экранированные символы, а шаблон в хосте или порте не проходит
        // ни валидацию при сохранении, ни чтение — значит, адрес с подстановкой всегда валиден
        return new Uri(substituted, UriKind.Absolute);
    }
}
