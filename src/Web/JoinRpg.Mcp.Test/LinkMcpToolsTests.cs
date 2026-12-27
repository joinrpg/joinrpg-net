using JoinRpg.Web.UriLocators;
using ModelContextProtocol;

namespace JoinRpg.Mcp.Test;

/// <summary>Что адреса ведут на живые страницы, проверяет <c>UriLocatorRouteTests</c>, здесь — какие ссылки у какого id.</summary>
public class LinkMcpToolsTests
{
    internal static UriLocator Locator { get; } = new(new FakeBaseUriProvider());

    private static LinkMcpTools Tools { get; } = new(
        Locator, Locator, Locator, Locator, Locator, Locator, Locator, McpPersonalDataTests.CreateAuthContext("1,3"));

    [Theory]
    [InlineData("CharacterId(1-2)", "/1/character/2/details", "/1/character/2/edit", null)]
    [InlineData("CharacterGroupId(1-2)", "/1/roles/2/details", "/1/roles/2/edit", null)]
    [InlineData("ProjectRolesListId(1-2)", "/1/roleslist/2", "/1/tools/roleslist/edit/2", null)]
    [InlineData("AccommodationTypeId(1-2)", "/1/rooms", "/1/rooms/2/edit", null)]
    [InlineData("ProjectFieldId(1-2)", "/1/fields/edit?projectFieldId=2", null, "/1/fields/createvalue?projectFieldId=2")]
    [InlineData("ProjectFieldVariantId(1-2-3)", "/1/fields/editvalue?projectFieldId=2&valueId=3", null, null)]
    [InlineData("ClaimId(1-2)", "/1/claim/2", null, null)]
    [InlineData("PlotFolderId(1-2)", "/1/plots/edit?plotFolderId=2", null, null)]
    [InlineData("Project(1)", "/1/home", null, null)]
    [InlineData("UserId(2)", "/user/2", null, null)]
    public void Links_DependOnIdType(string id, string url, string? editUrl, string? createVariantUrl)
    {
        var links = Tools.GetLinks([id]).ShouldHaveSingleItem();

        links.Id.ShouldBe(id);
        links.Url.ShouldBe(Absolute(url));
        links.EditUrl.ShouldBe(Absolute(editUrl));
        links.CreateVariantUrl.ShouldBe(Absolute(createVariantUrl));
    }

    /// <summary>Данных инструмент не читает, поэтому правила «один проект на вызов» здесь нет.</summary>
    [Fact]
    public void DifferentTypesAndProjects_KeepOrder()
        => Tools.GetLinks(["ClaimId(3-2)", "UserId(5)", "CharacterId(1-2)"]).Select(links => links.Id)
            .ShouldBe(["ClaimId(3-2)", "UserId(5)", "CharacterId(1-2)"]);

    [Fact]
    public void ProjectOutsideConsent_IsRefused()
        => Should.Throw<McpException>(() => Tools.GetLinks(["CharacterId(1-2)", "ClaimId(2-7)"]))
            .Message.ShouldContain("Доступ к проекту Project(2) не предоставлен");

    [Theory]
    [InlineData("123")]
    [InlineData("1-2")]
    [InlineData("Claim(1-2)")]
    [InlineData(" ClaimId(1-2)")]
    [InlineData("NoSuchId(1-2)")]
    [InlineData("")]
    public void MalformedId_IsNamedInError(string id)
        => Should.Throw<McpException>(() => Tools.GetLinks(["CharacterId(1-2)", id]))
            .Message.ShouldContain($"Не удалось понять id «{id}»");

    [Fact]
    public void NullId_IsRefused()
        => Should.Throw<McpException>(() => Tools.GetLinks([null!])).Message.ShouldContain("Не удалось понять id null");

    [Theory]
    [InlineData(0)]
    [InlineData(51)]
    public void CountOutOfRange_IsRefused(int count)
        => Should.Throw<McpException>(() => Tools.GetLinks([.. Enumerable.Repeat("ClaimId(1-2)", count)]))
            .Message.ShouldContain($"от 1 до 50 id, а передано {count}");

    private static string? Absolute(string? path) => path is null ? null : "https://joinrpg.example" + path;

    private sealed class FakeBaseUriProvider : IBaseUriProvider
    {
        public Uri BaseUri { get; } = new("https://joinrpg.example/");
    }
}
