using Bunit;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Web.UriLocators;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Shouldly;
using Xunit;

namespace JoinRpg.Blazor.Client.Test;

public class NavigationManagerBaseUriProviderTest : BunitContext
{
    // Ссылки острова абсолютные и строятся от корня сайта, а не от страницы, на которой он открыт.
    [Fact]
    public void LinksAreAbsoluteFromSiteRootRegardlessOfCurrentPage()
    {
        var navigation = Services.GetRequiredService<NavigationManager>();
        navigation.NavigateTo("/1620/schedule/full");
        IUriLocator<ProjectIdentification> locator = new UriLocator(new NavigationManagerBaseUriProvider(navigation));

        locator.GetUri(new ProjectIdentification(1620)).AbsoluteUri.ShouldBe("http://localhost/1620/home");
    }
}
