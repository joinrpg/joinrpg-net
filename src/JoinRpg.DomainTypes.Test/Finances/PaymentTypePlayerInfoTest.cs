using JoinRpg.DomainTypes.ProjectMetadata.Payments;

namespace JoinRpg.DomainTypes.Test.Finances;

public class PaymentTypePlayerInfoTest
{
    private static readonly ClaimIdentification ClaimId = new(1, 23);

    private static PaymentTypePlayerInfo Method(string? paymentLink)
        => new(new PaymentTypeIdentification(new ProjectIdentification(1), 1), "Карта",
            paymentLink is null ? null : new Uri(paymentLink), PaymentLinkKind.Redirect, null, PaymentTypeKind.Custom, false);

    [Theory]
    [InlineData("https://pay.example.com/?order={claimId}", "https://pay.example.com/?order=ClaimId%281-23%29")]
    [InlineData("https://pay.example.com/{claimId}/pay", "https://pay.example.com/ClaimId%281-23%29/pay")]
    [InlineData("https://pay.example.com/?order={ClaimId}", "https://pay.example.com/?order=ClaimId%281-23%29")]
    [InlineData("https://pay.example.com/?a={claimId}&b={claimId}", "https://pay.example.com/?a=ClaimId%281-23%29&b=ClaimId%281-23%29")]
    [InlineData("https://pay.example.com/#{claimId}", "https://pay.example.com/#ClaimId%281-23%29")]
    [InlineData("https://{claimId}@pay.example.com/", "https://ClaimId%281-23%29@pay.example.com/")]
    public void GetPaymentLinkFor_SubstitutesClaimId(string paymentLink, string expected)
        => Method(paymentLink).GetPaymentLinkFor(ClaimId)!.AbsoluteUri.ShouldBe(expected);

    [Fact]
    public void GetPaymentLinkFor_WithoutPlaceholder_ReturnsLinkAsIs()
    {
        var method = Method("https://pay.example.com/1");

        method.GetPaymentLinkFor(ClaimId).ShouldBeSameAs(method.PaymentLink);
    }

    [Fact]
    public void GetPaymentLinkFor_NoLink_ReturnsNull()
        => Method(null).GetPaymentLinkFor(ClaimId).ShouldBeNull();
}
