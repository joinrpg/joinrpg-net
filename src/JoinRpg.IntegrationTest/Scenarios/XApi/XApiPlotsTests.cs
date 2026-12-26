using System.Net;
using System.Text.Json;
using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.IntegrationTest.Scenarios.XApi;

/// <summary>
/// Чтение сюжетов через x-game-api (ADR035): маршруты, параметры и коды ответов.
/// Сам отбор проверяют PlotApiReadScenario и тесты PlotApiViewService.
/// </summary>
[Collection("XApi")]
public class XApiPlotsTests(XApiMasterFixture fixture)
{
    [Fact]
    public async Task Search_FiltersAndPages()
    {
        var seed = await SeedAsync();

        (await Get<PlotSearchResult>(seed, "plots")).Plots.Select(plot => plot.PlotFolderId)
            .ShouldBe([seed.First.PlotFolderId, seed.Second.PlotFolderId]);
        (await Get<PlotSearchResult>(seed, $"plots?query={Uri.EscapeDataString("заговор")}")).Plots
            .ShouldHaveSingleItem().PlotFolderId.ShouldBe(seed.First.PlotFolderId);
        // Статус понимается и именем, и числом.
        (await Get<PlotSearchResult>(seed, "plots?status=Completed")).TotalCount.ShouldBe(0);
        (await Get<PlotSearchResult>(seed, "plots?status=1")).TotalCount.ShouldBe(2);

        var second = await Get<PlotSearchResult>(seed, $"plots?afterPlotFolderId={seed.First.PlotFolderId}");
        second.Plots.ShouldHaveSingleItem().PlotFolderId.ShouldBe(seed.Second.PlotFolderId);
        second.TotalCount.ShouldBe(2);
        second.HasMore.ShouldBeFalse();
    }

    [Fact]
    public async Task GetPlots_ReturnsElementsWithTexts()
    {
        var seed = await SeedAsync();

        var plot = await Get<PlotInfo>(seed, $"plots/{seed.First.PlotFolderId}");
        plot.Title.ShouldBe("Первый");
        plot.Summary.ShouldBe("Про заговор");
        plot.Elements.Select(element => element.Text).ShouldBe(["Новый текст", $"Тайна про %персонаж{seed.Character.CharacterId}"]);
        plot.Elements[1].IsMasterOnly.ShouldBeTrue();

        // Порядок — как в запросе, ненайденное пропускается.
        (await Get<PlotInfo[]>(seed, $"plots/by-ids?ids={seed.Second.PlotFolderId}&ids={int.MaxValue}&ids={seed.First.PlotFolderId}"))
            .Select(found => found.PlotFolderId).ShouldBe([seed.Second.PlotFolderId, seed.First.PlotFolderId]);
    }

    [Fact]
    public async Task GetElement_ReturnsRequestedVersion_AndEnumsAsNumbers()
    {
        var seed = await SeedAsync();
        var path = $"plots/{seed.First.PlotFolderId}/elements/{seed.Published.PlotElementId}";

        var last = await Get<PlotElementInfo>(seed, path);
        last.Text.ShouldBe("Новый текст");
        last.LastVersion.ShouldBe(1);
        last.PublishedVersion.ShouldBe(0);

        var published = await Get<PlotElementInfo>(seed, $"{path}?version={last.PublishedVersion}");
        published.Text.ShouldBe("Старый текст");
        published.Version.ShouldBe(0);

        using var json = JsonDocument.Parse(await (await fixture.MasterClient.GetRawAsync(Url(seed.ProjectId, path))).Content.ReadAsStringAsync());
        json.RootElement.GetProperty("elementType").GetInt32().ShouldBe((int)PlotElementTypeEnum.RegularPlot);
    }

    [Fact]
    public async Task SearchElements_ByWordAndMention()
    {
        var seed = await SeedAsync();

        (await Get<PlotElementSearchResult>(seed, $"plots/elements?query={Uri.EscapeDataString("новый")}")).Elements
            .ShouldHaveSingleItem().PlotElementId.ShouldBe(seed.Published.PlotElementId);
        (await Get<PlotElementSearchResult>(seed, $"plots/elements?mentionedCharacterId={seed.Character.CharacterId}")).Elements
            .ShouldHaveSingleItem().PlotElementId.ShouldBe(seed.Secret.PlotElementId);

        var all = await Get<PlotElementSearchResult>(seed, $"plots/elements?query={Uri.EscapeDataString("т")}");
        all.TotalCount.ShouldBe(3);
        var next = await Get<PlotElementSearchResult>(seed,
            $"plots/elements?query={Uri.EscapeDataString("т")}&afterPlotFolderId={all.Elements[0].PlotFolderId}&afterPlotElementId={all.Elements[0].PlotElementId}");
        next.Elements.Select(element => element.PlotElementId).ShouldBe(all.Elements.Skip(1).Select(element => element.PlotElementId));
    }

    [Fact]
    public async Task PlotsOfCharacterAndGroup()
    {
        var seed = await SeedAsync();

        var ofCharacter = await Get<PlotsForTarget>(seed, $"characters/{seed.Character.CharacterId}/plots");
        ofCharacter.Plots.Select(plot => plot.PlotFolderId).ShouldBe([seed.First.PlotFolderId, seed.Second.PlotFolderId]);
        ofCharacter.Plots.Select(plot => plot.TargetedElements.ShouldHaveSingleItem().Relation)
            .ShouldBe([PlotTargetRelationEnum.Direct, PlotTargetRelationEnum.ViaGroup]);
        (await Get<PlotsForTarget>(seed, $"characters/{seed.Character.CharacterId}/plots?afterPlotFolderId={seed.First.PlotFolderId}")).Plots
            .ShouldHaveSingleItem().PlotFolderId.ShouldBe(seed.Second.PlotFolderId);

        (await Get<PlotsForTarget>(seed, $"groups/{seed.RootGroup.CharacterGroupId}/plots")).Plots
            .ShouldHaveSingleItem().PlotFolderId.ShouldBe(seed.Second.PlotFolderId);
    }

    [Fact]
    public async Task Errors()
    {
        var seed = await SeedAsync();
        var other = await SeedAsync();
        var element = $"plots/{seed.First.PlotFolderId}/elements/{seed.Published.PlotElementId}";

        // Чужие id: мастер — тот же, проект — другой.
        string[] notFound = [
            $"plots/{other.First.PlotFolderId}",
            $"plots?afterPlotFolderId={other.First.PlotFolderId}",
            $"plots/{seed.Second.PlotFolderId}/elements/{seed.Published.PlotElementId}",
            $"plots/{other.First.PlotFolderId}/elements/{other.Published.PlotElementId}",
            $"{element}?version=2",
            $"{element}?version=-1",
            $"characters/{other.Character.CharacterId}/plots",
            $"characters/{seed.Character.CharacterId}/plots?afterPlotFolderId={other.First.PlotFolderId}",
            $"groups/{other.RootGroup.CharacterGroupId}/plots",
            $"plots/elements?mentionedCharacterId={other.Character.CharacterId}",
            $"plots/elements?query=a&afterPlotFolderId={other.First.PlotFolderId}&afterPlotElementId={other.Published.PlotElementId}",
        ];
        foreach (var path in notFound)
        {
            (await Status(fixture.MasterClient, path)).ShouldBe(HttpStatusCode.NotFound, path);
        }

        string[] badRequest = [
            "plots?status=Unknown",
            "plots?status=7",
            "plots/by-ids",
            $"plots/by-ids?{string.Join('&', Enumerable.Range(1, 21).Select(id => $"ids={id}"))}",
            "plots/elements",
            "plots/elements?query=%20",
            $"plots/elements?query={new string('a', 201)}",
            $"plots/elements?query={string.Join('+', Enumerable.Range(1, 11))}",
            $"plots/elements?query=a&afterPlotElementId={seed.Published.PlotElementId}",
        ];
        foreach (var path in badRequest)
        {
            (await Status(fixture.MasterClient, path)).ShouldBe(HttpStatusCode.BadRequest, path);
        }

        const string password = "Password123!";
        var (_, email) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(fixture.Factory.Services, password: password);
        var stranger = await XApiClient.CreateXApiClient(fixture.Factory.CreateClient(), email, password);
        string[] allRoutes = [
            "plots",
            $"plots/{seed.First.PlotFolderId}",
            $"plots/by-ids?ids={seed.First.PlotFolderId}",
            "plots/elements?query=a",
            element,
            $"characters/{seed.Character.CharacterId}/plots",
            $"groups/{seed.RootGroup.CharacterGroupId}/plots",
        ];
        foreach (var path in allRoutes)
        {
            (await Status(fixture.MasterClient, path)).ShouldBe(HttpStatusCode.OK, path);
            (await Status(fixture.AnonymousXApiClient, path)).ShouldBe(HttpStatusCode.Unauthorized, path);
            (await Status(stranger, path)).ShouldBe(HttpStatusCode.Forbidden, path);
        }

        async Task<HttpStatusCode> Status(XApiClient client, string path)
            => (await client.GetRawAsync(Url(seed.ProjectId, path))).StatusCode;
    }

    private static string Url(ProjectIdentification projectId, string path) => $"/x-game-api/{projectId.Value}/{path}";

    private async Task<T> Get<T>(Seed seed, string path)
        where T : class
    {
        var response = await fixture.MasterClient.GetRawAsync(Url(seed.ProjectId, path));
        response.StatusCode.ShouldBe(HttpStatusCode.OK, path);
        return (await response.Content.ReadFromJsonAsync<T>()).ShouldNotBeNull();
    }

    private async Task<Seed> SeedAsync()
    {
        var projectId = await fixture.CreateNewProject(fixture.MasterUserId);
        var header = await fixture.MasterClient.CreateCharacterAsync(projectId, new CreateCharacterRequest());
        var character = new CharacterIdentification(projectId, header.CharacterId);

        return await fixture.Factory.Services.RunAsAsync(fixture.MasterUserId, async sp =>
        {
            var plotService = sp.GetRequiredService<IPlotService>();
            var rootGroup = (await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId)).GroupTree.RootGroupId;

            var first = await plotService.CreatePlotFolder(projectId, "Первый", todo: "", summary: "Про заговор");
            var published = await plotService.CreatePlotElement(
                first, "Старый текст", todoField: "", targetGroups: [], targetChars: [character], PlotElementType.RegularPlot, isMasterOnly: false);
            await plotService.PublishElementVersion(published, sendNotification: false, commentText: null);
            await plotService.EditPlotElement(
                published.PlotElementId, "Новый текст", todoField: "", targetGroups: [], targetChars: [character], isMasterOnly: false);
            var secret = await plotService.CreatePlotElement(
                first, $"Тайна про %персонаж{character.CharacterId}", todoField: "", targetGroups: [], targetChars: [], PlotElementType.RegularPlot, isMasterOnly: true);

            var second = await plotService.CreatePlotFolder(projectId, "Второй", todo: "", summary: "");
            _ = await plotService.CreatePlotElement(
                second, "Текст для всех", todoField: "", targetGroups: [rootGroup], targetChars: [], PlotElementType.RegularPlot, isMasterOnly: false);

            return new Seed(projectId, character, rootGroup, first, second, published.PlotElementId, secret.PlotElementId);
        });
    }

    private sealed record Seed(
        ProjectIdentification ProjectId,
        CharacterIdentification Character,
        CharacterGroupIdentification RootGroup,
        PlotFolderIdentification First,
        PlotFolderIdentification Second,
        PlotElementIdentification Published,
        PlotElementIdentification Secret);
}
