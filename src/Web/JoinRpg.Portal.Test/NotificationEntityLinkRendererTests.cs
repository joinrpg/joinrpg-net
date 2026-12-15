using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters.Claims.Accommodation;
using JoinRpg.DomainTypes.Claims;
using JoinRpg.Interfaces.Notifications;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Portal.Test;

public class NotificationEntityLinkRendererTests(IntegrationTestPortalFactory factory)
    : IClassFixture<IntegrationTestPortalFactory>
{
    private INotificationEntityLinkRenderer Resolve(IServiceScope scope)
        => scope.ServiceProvider.GetRequiredService<INotificationEntityLinkRenderer>();

    [Fact]
    public void RendersLinkForClaimComment()
    {
        using var scope = factory.Services.CreateScope();
        var renderer = Resolve(scope);

        var link = renderer.RenderEntityLink(new ClaimCommentIdentification(new ClaimIdentification(1, 1), 42));

        link.ShouldNotBeNull();
        link.Markdown.Value.ShouldNotBeNull();
        link.Markdown.Value.ShouldStartWith("Подробнее: [комментарий](http");
        link.Markdown.Value.ShouldContain("#comment42");
        link.PlainText.ShouldStartWith("Подробнее: комментарий: http");
        link.PlainText.ShouldContain("#comment42");
    }

    [Fact]
    public void RendersLinkForProject()
    {
        using var scope = factory.Services.CreateScope();
        var renderer = Resolve(scope);

        var link = renderer.RenderEntityLink(new ProjectIdentification(1));

        link.ShouldNotBeNull();
        link.Markdown.Value.ShouldStartWith("Подробнее: [проект](http");
        link.PlainText.ShouldStartWith("Подробнее: проект: http");
    }

    [Fact]
    public void RendersLinkForMyClaimInProject()
    {
        using var scope = factory.Services.CreateScope();
        var renderer = Resolve(scope);

        var link = renderer.RenderEntityLink(new MyClaimInProjectIdentification(new ProjectIdentification(1)));

        link.ShouldNotBeNull();
        link.Markdown.Value.ShouldStartWith("Подробнее: [ваша заявка](http");
        link.Markdown.Value.ShouldEndWith("/1/myclaim)");
        link.PlainText.ShouldStartWith("Подробнее: ваша заявка: http");
    }

    [Fact]
    public void RendersLinkForFinanceOperation()
    {
        using var scope = factory.Services.CreateScope();
        var renderer = Resolve(scope);

        var link = renderer.RenderEntityLink(new FinanceOperationIdentification(new ClaimIdentification(1, 1), 5));

        link.ShouldNotBeNull();
        link.Markdown.Value.ShouldStartWith("Подробнее: [финансовая операция](http");
        link.Markdown.Value.ShouldEndWith("/1/goto/finance-operation/5)");
        link.PlainText.ShouldStartWith("Подробнее: финансовая операция: http");
    }

    [Fact]
    public void NoLinkForAccommodationRoom()
    {
        using var scope = factory.Services.CreateScope();
        var renderer = Resolve(scope);

        // Уведомление о комнате получают и игроки, а список комнат им недоступен.
        renderer.RenderEntityLink(new AccommodationRoomIdentification(new ProjectIdentification(1), 7)).ShouldBeNull();
    }

    [Fact]
    public void ReturnsNullForNullReference()
    {
        using var scope = factory.Services.CreateScope();
        var renderer = Resolve(scope);

        renderer.RenderEntityLink(null).ShouldBeNull();
    }
}
