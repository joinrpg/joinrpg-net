using System.Net;
using System.Text.Json;
using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces;
using JoinRpg.Services.Interfaces.ProjectAccess;
using JoinRpg.Services.Interfaces.Projects;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.IntegrationTest.Scenarios.XApi;

/// <summary>
/// Чтение и правка сюжетов через x-game-api (ADR035): маршруты, параметры и коды ответов.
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

    [Fact]
    public async Task Update_ChangesOnlyPassedFields_AndReturnsSavedPlot()
    {
        var seed = await SeedAsync();

        var updated = await Update(new { title = "Переименован", tags = new[] { "#Интрига", "двор" }, todo = "Дописать" });
        updated.Title.ShouldBe("Переименован");
        updated.Tags.ShouldBe(["интрига", "двор"], ignoreOrder: true);
        updated.Todo.ShouldBe("Дописать");
        updated.Summary.ShouldBe("Про заговор");
        updated.Elements.Length.ShouldBe(2);

        // Один тег остаётся, другой уходит, третий добавляется; null — то же, что не передать.
        updated = await Update(new UpdatePlotRequest { Tags = ["двор", "бал"], Summary = "Про **бал**" });
        updated.Tags.ShouldBe(["двор", "бал"], ignoreOrder: true);
        updated.Summary.ShouldBe("Про **бал**");
        updated.Title.ShouldBe("Переименован");
        updated.Todo.ShouldBe("Дописать");

        updated = await Update(new { tags = Array.Empty<string>(), summary = "", todo = "" });
        updated.Tags.ShouldBeEmpty();
        updated.Summary.ShouldBeNull();
        updated.Todo.ShouldBeNull();

        (await Get<PlotInfo>(seed, $"plots/{seed.First.PlotFolderId}")).ShouldBeEquivalentTo(updated);

        async Task<PlotInfo> Update(object body)
        {
            var response = await fixture.MasterClient.UpdatePlotMessageAsync(seed.ProjectId, seed.First.PlotFolderId, body);
            response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
            return (await response.Content.ReadFromJsonAsync<PlotInfo>()).ShouldNotBeNull();
        }
    }

    [Fact]
    public async Task Update_Errors()
    {
        var seed = await SeedAsync();
        var other = await SeedAsync();
        var valid = new { title = "Новое" };

        object[] badRequest = [
            new { },
            new { title = " " },
            new { title = "Заговор #двор" },
            new { title = "Новое", tags = new[] { "два слова" } },
            new { title = "Новое", tags = new string?[] { null } },
            new { title = "Новое", tags = "двор" },
        ];
        foreach (var body in badRequest)
        {
            (await Status(fixture.MasterClient, body)).ShouldBe(HttpStatusCode.BadRequest, JsonSerializer.Serialize(body));
        }

        const string password = "Password123!";
        var (restrictedId, restrictedEmail) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(fixture.Factory.Services, password: password);
        await fixture.Factory.Services.RunAsAsync(fixture.MasterUserId, sp =>
            sp.GetRequiredService<IProjectAccessService>().GrantAccess(new GrantAccessRequest
            {
                ProjectId = seed.ProjectId,
                UserId = restrictedId,
                Role = new("Мастер без сюжетов"),
                Permissions = [],
            }));
        var restricted = await XApiClient.CreateXApiClient(fixture.Factory.CreateClient(), restrictedEmail, password);
        (await restricted.GetRawAsync(Url(seed.ProjectId, $"plots/{seed.First.PlotFolderId}"))).StatusCode.ShouldBe(HttpStatusCode.OK);
        (await Status(restricted, valid)).ShouldBe(HttpStatusCode.Forbidden);
        (await Status(fixture.AnonymousXApiClient, valid)).ShouldBe(HttpStatusCode.Unauthorized);

        (await Status(fixture.MasterClient, valid, other.First)).ShouldBe(HttpStatusCode.NotFound);

        await fixture.Factory.Services.RunAsAsync(fixture.MasterUserId, sp =>
            sp.GetRequiredService<IPlotService>().DeleteFolder(seed.ProjectId, seed.Second.PlotFolderId));
        (await Status(fixture.MasterClient, valid, seed.Second)).ShouldBe(HttpStatusCode.NotFound);
        // Правка не восстановила сюжет.
        (await fixture.MasterClient.GetRawAsync(Url(seed.ProjectId, $"plots/{seed.Second.PlotFolderId}"))).StatusCode.ShouldBe(HttpStatusCode.NotFound);

        await fixture.Factory.Services.RunAsAsync(fixture.MasterUserId, sp =>
            sp.GetRequiredService<IProjectService>().CloseProject(seed.ProjectId, publishPlot: false));
        (await Status(fixture.MasterClient, valid)).ShouldBe(HttpStatusCode.Conflict);

        (await Get<PlotInfo>(seed, $"plots/{seed.First.PlotFolderId}")).Title.ShouldBe("Первый");

        async Task<HttpStatusCode> Status(XApiClient client, object body, PlotFolderIdentification? plot = null)
            => (await client.UpdatePlotMessageAsync(seed.ProjectId, (plot ?? seed.First).PlotFolderId, body)).StatusCode;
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
