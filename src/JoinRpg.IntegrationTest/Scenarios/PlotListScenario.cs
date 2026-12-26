using System.Net;
using System.Text;
using System.Text.Json;
using HtmlAgilityPack;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Dal.Impl;
using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Characters;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces;
using JoinRpg.Services.Interfaces.Characters;
using JoinRpg.Services.Interfaces.Projects;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// Списки сюжетов: порядок, счётчики, отбор по тегу и группе — и что не-мастер, когда опубликован
/// сюжет всей игры, получает мастерские тексты, но не черновики и TODO, даже в исходнике страницы.
/// </summary>
/// <remarks>
/// Счётчики и отбор считает SQL, поэтому проверяется настоящая база, а не юнит-тест.
/// </remarks>
public class PlotListScenario(JoinApplicationFactory factory) : IClassFixture<JoinApplicationFactory>
{
    [Fact]
    public async Task Repository_ReturnsFoldersInStoredOrderWithCounts()
    {
        var seed = await GetSeedAsync();

        var folders = await QueryAsync(repository => repository.GetPlots(seed.ProjectId));

        // Second переставлен в начало, Late создан уже после перестановки и потому последний.
        folders.Select(f => f.MasterTitle).ShouldBe([seed.Second, seed.First, seed.Hidden, seed.Deleted, seed.Late]);

        var second = folders[0];
        second.TodoField.ShouldBe(seed.SecondTodo);
        second.Tags.ShouldBe([seed.ExtraTag, seed.Tag]);
        second.ActiveElementsCount.ShouldBe(2);
        second.ElementsVisibleToAllCount.ShouldBe(1);
        second.HasIncompleteElements.ShouldBeTrue();
        second.InWork.ShouldBeTrue();

        var first = folders[1];
        first.ActiveElementsCount.ShouldBe(1);
        first.ElementsVisibleToAllCount.ShouldBe(1);
        first.HasIncompleteElements.ShouldBeFalse();
        first.Completed.ShouldBeTrue();

        // Мастерский текст не опубликован игрокам, но со всем сюжетом игры откроется.
        folders[2].ElementsVisibleToAllCount.ShouldBe(1);

        var deleted = folders[3];
        deleted.IsActive.ShouldBeFalse();
        deleted.ActiveElementsCount.ShouldBe(0);
    }

    [Fact]
    public async Task Repository_FiltersByTagAndTargets()
    {
        var seed = await GetSeedAsync();

        (await QueryAsync(repository => repository.GetPlotsByTag(seed.ProjectId, seed.Tag)))
            .Select(f => f.MasterTitle).ShouldBe([seed.Second, seed.First, seed.Hidden]);

        // Отбор идёт по id, имена адресатов на него не влияют.
        var character = new CharacterTarget(seed.CharacterId, "");
        var group = new GroupTarget(seed.GroupId, "");

        (await QueryAsync(repository => repository.GetPlotsForTargets(seed.ProjectId, new TargetsInfo([character], [group]))))
            .Select(f => f.MasterTitle).ShouldBe([seed.Second, seed.First]);

        // Пустой набор персонажей или групп не должен ни ронять запрос, ни отбирать всё подряд.
        (await QueryAsync(repository => repository.GetPlotsForTargets(seed.ProjectId, new TargetsInfo([], [group]))))
            .Select(f => f.MasterTitle).ShouldBe([seed.First]);
        (await QueryAsync(repository => repository.GetPlotsForTargets(seed.ProjectId, new TargetsInfo([character], []))))
            .Select(f => f.MasterTitle).ShouldBe([seed.Second]);
        (await QueryAsync(repository => repository.GetPlotsForTargets(seed.ProjectId, new TargetsInfo([], []))))
            .ShouldBeEmpty();
    }

    [Fact]
    public async Task Repository_DetailsBatch_KeepsRequestedOrder_AndRejectsMixedProjects()
    {
        var seed = await GetSeedAsync();
        var ids = (await QueryAsync(repository => repository.GetPlots(seed.ProjectId))).ToDictionary(f => f.MasterTitle, f => f.Id);
        var (first, second, deleted) = (ids[seed.First], ids[seed.Second], ids[seed.Deleted]);
        // Папка настоящая, а проект чужой.
        var foreign = new PlotFolderIdentification(new ProjectIdentification(seed.ProjectId.Value + 100_000), first.PlotFolderId);

        (await QueryAsync(repository => repository.GetPlotFolderDetails([first, deleted, second, first])))
            .Select(f => f.Id).ShouldBe([first, deleted, second]);
        (await QueryAsync(repository => repository.GetPlotFolderDetails([second])))
            .ShouldHaveSingleItem().Elements.Count(e => e.IsActive).ShouldBe(2);
        (await QueryAsync(repository => repository.GetPlotFolderDetails([foreign]))).ShouldBeEmpty();
        (await QueryAsync(repository => repository.GetPlotFolderDetails([]))).ShouldBeEmpty();
        _ = await Should.ThrowAsync<ArgumentException>(() => QueryAsync(repository => repository.GetPlotFolderDetails([foreign, second])));
    }

    [Fact]
    public async Task Repository_HeadersIncludeDeletedFolders()
    {
        var seed = await GetSeedAsync();

        (await QueryAsync(repository => repository.GetPlotFolderHeaders(seed.ProjectId)))
            .Select(f => f.MasterTitle)
            .ShouldBe([seed.First, seed.Second, seed.Hidden, seed.Deleted, seed.Late], ignoreOrder: true);
    }

    /// <summary>Страницы со списком сюжетов.</summary>
    public enum ListPage
    {
        Index,
        InWork,
        Ready,
        ByTag,
        ForGroup,
    }

    [Theory]
    [InlineData(ListPage.Index)]
    [InlineData(ListPage.InWork)]
    [InlineData(ListPage.Ready)]
    [InlineData(ListPage.ByTag)]
    [InlineData(ListPage.ForGroup)]
    public async Task Master_SeesFoldersWithActiveCounts(ListPage page)
    {
        var seed = await GetSeedAsync();

        var (rows, source) = await OpenListAsync(seed.MasterClient, seed, page);

        (string, string)[] expected = page switch
        {
            // Удалённые сюжеты панель показывает после живых.
            ListPage.Index => [(seed.Second, "2 вводные"), (seed.First, "1 вводная"), (seed.Hidden, "3 вводные"), (seed.Late, "1 вводная"), (seed.Deleted, "0 вводных")],
            ListPage.InWork => [(seed.Second, "2 вводные"), (seed.Hidden, "3 вводные")],
            ListPage.Ready => [(seed.First, "1 вводная"), (seed.Late, "1 вводная")],
            ListPage.ByTag => [(seed.Second, "2 вводные"), (seed.First, "1 вводная"), (seed.Hidden, "3 вводные")],
            ListPage.ForGroup => [(seed.Second, "2 вводные"), (seed.First, "1 вводная")],
            _ => throw new ArgumentOutOfRangeException(nameof(page)),
        };
        rows.ShouldBe(expected);

        if (page != ListPage.Ready)
        {
            // Заодно доказывает, что проверка на отсутствие TODO у не-мастера смотрит туда, куда надо.
            source.ShouldContain(seed.SecondTodo);
        }
    }

    [Theory]
    [InlineData(ListPage.Index)]
    [InlineData(ListPage.InWork)]
    [InlineData(ListPage.Ready)]
    [InlineData(ListPage.ByTag)]
    [InlineData(ListPage.ForGroup)]
    public async Task NonMaster_GamePlotPublished_SeesAllFolders_AndNoTodoOrDeletedInSource(ListPage page)
    {
        var seed = await GetSeedAsync();

        var (rows, source) = await OpenListAsync(factory.CreateClient(), seed, page);

        (string, string)[] expected = page switch
        {
            ListPage.Index => [(seed.Second, "1 вводная"), (seed.First, "1 вводная"), (seed.Hidden, "1 вводная"), (seed.Late, "1 вводная")],
            ListPage.InWork => [(seed.Second, "1 вводная"), (seed.Hidden, "1 вводная")],
            ListPage.Ready => [(seed.First, "1 вводная"), (seed.Late, "1 вводная")],
            ListPage.ByTag => [(seed.Second, "1 вводная"), (seed.First, "1 вводная"), (seed.Hidden, "1 вводная")],
            ListPage.ForGroup => [(seed.Second, "1 вводная"), (seed.First, "1 вводная")],
            _ => throw new ArgumentOutOfRangeException(nameof(page)),
        };
        rows.ShouldBe(expected);

        source.ShouldNotContain(seed.SecondTodo);
        source.ShouldNotContain(seed.HiddenTodo);
        source.ShouldNotContain(seed.Deleted);
        source.ShouldNotContain(seed.DeletedSummary);
    }

    [Fact]
    public async Task Repository_ReturnsSummary()
    {
        var seed = await GetSeedAsync();

        var folders = await QueryAsync(repository => repository.GetPlots(seed.ProjectId));

        folders.Single(f => f.MasterTitle == seed.Hidden).MasterSummary.ShouldNotBeNull().Value.ShouldBe(seed.HiddenSummary);
        folders.Single(f => f.MasterTitle == seed.Late).MasterSummary.ShouldBeNull();
    }

    /// <summary>
    /// Когда опубликован сюжет всей игры, краткое содержание видно постороннему в списке, на странице сюжета и в плоском
    /// списке: markdown отрендерен, директива развёрнута, скрипт вырезан.
    /// </summary>
    [Fact]
    public async Task NonMaster_GamePlotPublished_SeesRenderedSummary()
    {
        var seed = await GetSeedAsync();
        var client = factory.CreateClient();
        var firstId = await GetFolderIdAsync(seed, seed.First);

        var list = await OpenPageAsync(client, $"{seed.ProjectId.Value}/plots");
        var page = await OpenPageAsync(client, FolderUrl(firstId));
        var flatList = await OpenPageAsync(client, $"{seed.ProjectId.Value}/plots/FlatList");

        foreach (var document in new[] { list, page, flatList })
        {
            _ = document.DocumentNode.SelectSingleNode($"//strong[text()='{seed.FirstSummary}']").ShouldNotBeNull();
            // На страницу сюжета и в плоский список ссылку на персонажа ставит ещё и адресат вводной, но другую — /details.
            _ = document.DocumentNode
                .SelectSingleNode($"//a[contains(@href, '/character/{seed.CharacterId.CharacterId}') and not(contains(@href, 'details'))]")
                .ShouldNotBeNull("Директива %персонаж в кратком содержании не развернулась в ссылку");
            document.DocumentNode.OuterHtml.ShouldNotContain(seed.Script);
        }

        var islands = DecodeIslandParameters(list);
        islands.ShouldContain(seed.FirstSummary);
        islands.ShouldNotContain(seed.Script);
        // Пустое поле разметки не оставляет: у Late содержания нет, у First, Second и Hidden есть.
        list.DocumentNode.SelectNodes("//join-collapsible-text").ShouldNotBeNull().Count.ShouldBe(3);
    }

    /// <summary>
    /// В сюжете игрокам не опубликовано ничего, но опубликован сюжет всей игры: содержание видно всем.
    /// </summary>
    [Fact]
    public async Task NonMaster_SeesSummaryOfFolderWithoutPublishedElements()
    {
        var seed = await GetSeedAsync();
        var client = factory.CreateClient();

        foreach (var url in new[] { $"{seed.ProjectId.Value}/plots", $"{seed.ProjectId.Value}/plots/FlatList", FolderUrl(seed.HiddenId!) })
        {
            (await OpenPageAsync(client, url)).DocumentNode.OuterHtml.ShouldContain(seed.HiddenSummary);
        }
    }

    [Fact]
    public async Task DeletedFolder_SummaryOnlyForMaster()
    {
        var seed = await GetSeedAsync();
        var client = factory.CreateClient();

        var list = await OpenPageAsync(client, $"{seed.ProjectId.Value}/plots");
        (list.DocumentNode.OuterHtml + DecodeIslandParameters(list)).ShouldNotContain(seed.DeletedSummary);
        // Островов в плоском списке у постороннего нет, проверять в нём нечего, кроме разметки.
        (await OpenPageAsync(client, $"{seed.ProjectId.Value}/plots/FlatList")).DocumentNode.OuterHtml.ShouldNotContain(seed.DeletedSummary);
        // По прямой ссылке постороннему — 404, см. DeletedFolder_IsNotFoundForStranger.
        (await OpenPageAsync(seed.MasterClient, FolderUrl(seed.DeletedId!))).DocumentNode.OuterHtml.ShouldContain(seed.DeletedSummary);
    }

    private static string FolderUrl(PlotFolderIdentification folderId)
        => $"{folderId.ProjectId.Value}/plots/edit?plotFolderId={folderId.PlotFolderId}";

    private async Task<PlotFolderIdentification> GetFolderIdAsync(Seed seed, string title)
        => (await QueryAsync(repository => repository.GetPlotFolderHeaders(seed.ProjectId))).Single(f => f.MasterTitle == title).Id;

    private static async Task<HtmlDocument> OpenPageAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, $"Страница {url} не открылась");
        return await response.AsHtmlDocument();
    }

    /// <summary>
    /// Мастерский текст игрокам не публиковался, но виден всем, когда опубликован сюжет всей игры.
    /// </summary>
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task GamePlotPublished_StrangerSeesMasterText(bool flatList)
    {
        var seed = await GetSeedAsync();
        var url = flatList
            ? $"{seed.ProjectId.Value}/plots/FlatList"
            : $"{seed.ProjectId.Value}/plots/Edit?plotFolderId={seed.HiddenId!.PlotFolderId}";

        var response = await factory.CreateClient().GetAsync(url);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.Content.ReadAsStringAsync()).ShouldContain(seed.MasterText);
    }

    [Fact]
    public async Task DeletedFolder_IsNotFoundForStranger()
    {
        var seed = await GetSeedAsync();
        var url = $"{seed.ProjectId.Value}/plots/Edit?plotFolderId={seed.DeletedId!.PlotFolderId}";

        (await factory.CreateClient().GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.NotFound);
        (await seed.MasterClient.GetAsync(url)).StatusCode.ShouldBe(HttpStatusCode.OK);
    }

    /// <summary>Вводная опубликована игрокам, сюжет игры — нет: страницы сюжетов посторонним закрыты.</summary>
    [Fact]
    public async Task ElementPublishedToPlayers_DoesNotOpenPlotPages()
    {
        const string title = "PublishedToPlayersOnly";
        var (projectId, folderId, _, masterClient) = await SeedOpenProjectAsync(title);

        foreach (var url in new[] { $"{projectId.Value}/plots", $"{projectId.Value}/plots/FlatList", $"{projectId.Value}/plots/Edit?plotFolderId={folderId.PlotFolderId}" })
        {
            var response = await factory.CreateClient().GetAsync(url);
            (await response.Content.ReadAsStringAsync()).ShouldNotContain(title);
            // Мастеру тот же адрес сюжет показывает — значит, проверка выше не пустая.
            (await masterClient.GetStringAsync(url)).ShouldContain(title);
        }
    }

    /// <summary>
    /// «Опубликованный» мастерский текст всего лишь готов. Сняли признак мастерского — игрокам он не уходит,
    /// пока его не опубликуют явно.
    /// </summary>
    [Fact]
    public async Task MasterTextBecomesRegular_IsNotPublishedToPlayers()
    {
        var (_, folderId, masterId, _) = await SeedOpenProjectAsync("MasterTextToRegular");

        await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var plotService = sp.GetRequiredService<IPlotService>();
            var version = await plotService.CreatePlotElement(
                folderId, "Секрет", todoField: "", targetGroups: [], targetChars: [], PlotElementType.RegularPlot, isMasterOnly: true);
            await plotService.PublishElementVersion(version, sendNotification: false, commentText: null);
            await plotService.EditPlotElement(
                version.PlotElementId, "Для игроков", todoField: "", targetGroups: [], targetChars: [], isMasterOnly: false);
        });

        using var scope = factory.Services.CreateScope();
        var folder = (await scope.ServiceProvider.GetRequiredService<IPlotRepository>().GetPlotFolderDetails(folderId)).ShouldNotBeNull();
        var element = folder.Elements.Single(e => e.CurrentVersion.Content?.Value == "Для игроков");
        element.IsMasterOnly.ShouldBeFalse();
        element.PublishedVersion.ShouldBeNull();
        element.IsCompleted.ShouldBeFalse();
    }

    /// <summary>Действующий проект с сюжетом, где одна вводная опубликована игрокам.</summary>
    private async Task<(ProjectIdentification ProjectId, PlotFolderIdentification FolderId, UserIdentification MasterId, HttpClient MasterClient)> SeedOpenProjectAsync(string title)
    {
        const string password = "Password123!";
        UserIdentification masterId;
        string email;
        ProjectIdentification projectId;
        using (var scope = factory.Services.CreateScope())
        {
            (masterId, email) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(scope.ServiceProvider, password: password);
            projectId = await TestUserProjectHelpers.CreateProjectAsync(scope.ServiceProvider, masterId, "Проект до игры");
        }

        var folderId = await factory.Services.RunAsAsync(masterId, async sp =>
        {
            var plotService = sp.GetRequiredService<IPlotService>();
            var folderId = await plotService.CreatePlotFolder(projectId, title, todo: "", summary: title);
            _ = await AddElement(plotService, folderId, publish: true);
            return folderId;
        });

        return (projectId, folderId, masterId, await TestUserProjectHelpers.CreateAuthenticatedClientAsync(factory.CreateClient(), email, password));
    }

    /// <summary>Страница сюжета отдаёт черновики вводных только мастеру, даже в исходнике.</summary>
    [Fact]
    public async Task PlotPage_DraftsOnlyForMaster()
    {
        var seed = await GetSeedAsync();
        var url = $"{seed.ProjectId.Value}/plots/Edit?plotFolderId={seed.SecondId!.PlotFolderId}";

        var masterSource = await OpenAsync(seed.MasterClient);
        masterSource.ShouldContain(seed.Draft);
        masterSource.ShouldContain(seed.DraftTodo);

        var strangerSource = await OpenAsync(factory.CreateClient());
        strangerSource.ShouldContain(seed.Second);
        strangerSource.ShouldNotContain(seed.Draft);
        strangerSource.ShouldNotContain(seed.DraftTodo);

        async Task<string> OpenAsync(HttpClient client)
        {
            var response = await client.GetAsync(url);
            response.StatusCode.ShouldBe(HttpStatusCode.OK);
            return await response.Content.ReadAsStringAsync() + DecodeIslandParameters(await response.AsHtmlDocument());
        }
    }

    /// <summary>
    /// Открывает список и возвращает его строки (название и число вводных) и весь исходник страницы
    /// вместе с раскодированными параметрами островов.
    /// </summary>
    private static async Task<(IReadOnlyList<(string Title, string Count)> Rows, string Source)> OpenListAsync(
        HttpClient client, Seed seed, ListPage page)
    {
        var projectId = seed.ProjectId.Value;
        var url = page switch
        {
            ListPage.Index => $"{projectId}/plots",
            ListPage.InWork => $"{projectId}/plots/InWork",
            ListPage.Ready => $"{projectId}/plots/Ready",
            ListPage.ByTag => $"{projectId}/plots/ByTag?tagName={seed.Tag}",
            ListPage.ForGroup => $"{projectId}/roles/{seed.GroupId.CharacterGroupId}/plots",
            _ => throw new ArgumentOutOfRangeException(nameof(page)),
        };

        var response = await client.GetAsync(url);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, $"Страница {url} не открылась");

        var html = await response.Content.ReadAsStringAsync();
        var document = await response.AsHtmlDocument();

        var rows = (document.DocumentNode.SelectNodes("//th[contains(., 'Название сюжета')]/ancestor::table[1]/tbody/tr")
                ?? throw new InvalidOperationException($"На странице {url} нет списка сюжетов"))
            .Select(row => row.SelectNodes("td").ShouldNotBeNull())
            .Select(cells => (
                Title: WebUtility.HtmlDecode(cells[0].SelectSingleNode(".//a").ShouldNotBeNull().InnerText).Trim(),
                // Последняя колонка — кнопки, количество вводных перед ней.
                Count: WebUtility.HtmlDecode(cells[^2].InnerText).Trim()))
            .ToList();

        return (rows, html + DecodeIslandParameters(document));
    }

    /// <summary>
    /// Параметры WebAssembly-островов: в разметке они лежат в base64, поэтому поиск по сырому HTML
    /// утечку через них не увидит.
    /// </summary>
    private static string DecodeIslandParameters(HtmlDocument document)
    {
        const string prefix = "<!--Blazor:";
        const string suffix = "-->";

        var parameters = (document.DocumentNode.SelectNodes("//comment()") ?? Enumerable.Empty<HtmlNode>())
            .Select(comment => comment.OuterHtml)
            .Where(comment => comment.StartsWith(prefix, StringComparison.Ordinal))
            .Select(comment => JsonDocument.Parse(comment[prefix.Length..^suffix.Length]).RootElement)
            .Where(marker => marker.TryGetProperty("parameterValues", out _))
            .Select(marker => Encoding.UTF8.GetString(Convert.FromBase64String(marker.GetProperty("parameterValues").GetString()!)))
            .ToList();

        parameters.ShouldNotBeEmpty("На странице нет островов с параметрами — проверка исходника ничего не проверяет");
        return string.Join('\n', parameters);
    }

    /// <summary>Выполняет запрос к репозиторию и проверяет, что обошлось без ленивых загрузок.</summary>
    private async Task<IReadOnlyList<T>> QueryAsync<T>(Func<IPlotRepository, Task<IReadOnlyList<T>>> query)
    {
        using var scope = factory.Services.CreateScope();
        using var counter = LazyLoadCounter.BeginScope();
        var result = await query(scope.ServiceProvider.GetRequiredService<IPlotRepository>());
        counter.Count.ShouldBe(0);
        return result;
    }

    // Названия — латиницей: в JSON параметров острова кириллица экранируется, и поиск подстроки
    // по нему молча ничего бы не нашёл.
    private sealed record Seed(ProjectIdentification ProjectId, HttpClient MasterClient, string Suffix)
    {
        public required CharacterIdentification CharacterId { get; init; }
        public required CharacterGroupIdentification GroupId { get; init; }

        public PlotFolderIdentification? SecondId { get; init; }
        public PlotFolderIdentification? HiddenId { get; init; }
        public PlotFolderIdentification? DeletedId { get; init; }

        public string MasterText => $"MasterText{Suffix}";

        public string Draft => $"DraftText{Suffix}";
        public string DraftTodo => $"DraftTodo{Suffix}";
        public string First => $"First{Suffix}";
        public string Second => $"Second{Suffix}";
        public string SecondTodo => $"SecondTodo{Suffix}";
        public string Hidden => $"Hidden{Suffix}";
        public string HiddenTodo => $"TodoOfUnpublished{Suffix}";
        public string Deleted => $"Deleted{Suffix}";
        public string Late => $"Late{Suffix}";
        public string FirstSummary => $"PlotOne{Suffix}";
        public string SecondSummary => $"PlotTwo{Suffix}";
        public string HiddenSummary => $"SummaryOfUnpublished{Suffix}";
        public string DeletedSummary => $"SummaryOfRemoved{Suffix}";
        public string Script => $"evil{Suffix}";
        public string Tag => $"tag{Suffix}";
        public string ExtraTag => $"extra{Suffix}";
    }

    // Тесты только читают, а xUnit создаёт экземпляр класса на каждый кейс — сид общий на класс.
    private static Task<Seed>? seedTask;
    private static readonly SemaphoreSlim SeedLock = new(1, 1);

    private async Task<Seed> GetSeedAsync()
    {
        await SeedLock.WaitAsync();
        try
        {
            seedTask ??= SeedAsync();
        }
        finally
        {
            _ = SeedLock.Release();
        }

        return await seedTask;
    }

    private async Task<Seed> SeedAsync()
    {
        const string password = "Password123!";

        UserIdentification masterId;
        string email;
        ProjectIdentification projectId;
        using (var scope = factory.Services.CreateScope())
        {
            (masterId, email) = await TestUserProjectHelpers.CreateTestUserWithEmailAsync(scope.ServiceProvider, password: password);
            projectId = await TestUserProjectHelpers.CreateProjectAsync(scope.ServiceProvider, masterId, "Проект со списком сюжетов");
        }

        var masterClient = await TestUserProjectHelpers.CreateAuthenticatedClientAsync(factory.CreateClient(), email, password);

        var (seed, second) = await factory.Services.RunAsAsync(masterId, sp => SeedPlotsAsync(sp, projectId, masterClient));

        // Каждый шаг — в своём скоупе, как отдельный запрос: перестановка идёт по навигациям папки,
        // а у только что созданной в том же контексте сущности они не догружаются.
        _ = await factory.Services.RunAsAsync(
            masterId,
            sp => sp.GetRequiredService<IPlotService>().ReorderPlots(second, afterPlotFolderId: null));

        await factory.Services.RunAsAsync(
            masterId,
            async sp =>
            {
                var plotService = sp.GetRequiredService<IPlotService>();
                var late = await plotService.CreatePlotFolder(projectId, seed.Late, todo: "", summary: null);
                _ = await AddElement(plotService, late, publish: true);
            });

        // Опубликовать сюжеты можно только у закрытого проекта.
        await factory.Services.RunAsAsync(
            masterId,
            sp => sp.GetRequiredService<IProjectService>().CloseProject(projectId, publishPlot: true));

        return seed;
    }

    private static async Task<(Seed Seed, PlotFolderIdentification Second)> SeedPlotsAsync(IServiceProvider sp, ProjectIdentification projectId, HttpClient masterClient)
    {
        var plotService = sp.GetRequiredService<IPlotService>();
        var projectInfo = await sp.GetRequiredService<IProjectMetadataRepository>().GetProjectMetadata(projectId);

        var groupId = await sp.GetRequiredService<ICharacterGroupService>().AddCharacterGroup(
            projectId, "Группа", isPublic: true, parentCharacterGroupIds: [projectInfo.GroupTree.RootGroupId], description: "");
        var characterId = await sp.GetRequiredService<ICharacterService>().AddCharacter(
            new AddCharacterRequest(
                projectId,
                ParentCharacterGroupIds: [groupId],
                new CharacterTypeInfo(CharacterType.Player, IsHot: false, SlotLimit: null, SlotName: null, CharacterVisibility.Public),
                FieldValues: new FieldLayerContainer(
                    projectInfo,
                    new Dictionary<int, string?> { [projectInfo.CharacterNameField!.Id.ProjectFieldId] = "Персонаж" })));

        var seed = new Seed(projectId, masterClient, Guid.NewGuid().ToString("N")[..8])
        {
            CharacterId = characterId,
            GroupId = groupId,
        };

        var first = await plotService.CreatePlotFolder(projectId, $"{seed.First} #{seed.Tag}", todo: "",
            summary: $"**{seed.FirstSummary}** %персонаж{characterId.CharacterId}\n\n<script>{seed.Script}</script>");
        _ = await AddElement(plotService, first, publish: true, groups: [groupId]);
        // Удалённый недоделанный черновик не мешает сюжету считаться готовым.
        await plotService.DeleteElement(await AddElement(plotService, first, publish: false));

        var second = await plotService.CreatePlotFolder(projectId, $"{seed.Second} #{seed.Tag} #{seed.ExtraTag}", seed.SecondTodo,
            summary: string.Join("\n\n", Enumerable.Repeat(seed.SecondSummary, 5)));
        _ = await AddElement(plotService, second, publish: true, characters: [characterId]);
        _ = await plotService.CreatePlotElement(
            second, seed.Draft, seed.DraftTodo, targetGroups: [], targetChars: [], PlotElementType.RegularPlot, isMasterOnly: false);
        await plotService.DeleteElement(await AddElement(plotService, second, publish: true));

        var hidden = await plotService.CreatePlotFolder(projectId, $"{seed.Hidden} #{seed.Tag}", seed.HiddenTodo, seed.HiddenSummary);
        _ = await AddElement(plotService, hidden, publish: false);
        // Опубликована старая версия, есть новее: посторонним такая вводная не видна и в счётчик не входит.
        await plotService.EditPlotElement(
            await AddElement(plotService, hidden, publish: true), "Новая версия", todoField: "",
            targetGroups: [], targetChars: [], isMasterOnly: false, projectRolesListId: null);
        _ = await plotService.CreatePlotElement(
            hidden, seed.MasterText, todoField: "", targetGroups: [], targetChars: [], PlotElementType.RegularPlot, isMasterOnly: true);

        var deleted = await plotService.CreatePlotFolder(projectId, seed.Deleted, todo: "", seed.DeletedSummary);
        _ = await AddElement(plotService, deleted, publish: true);
        await plotService.DeleteFolder(projectId.Value, deleted.PlotFolderId);

        return (seed with { SecondId = second, HiddenId = hidden, DeletedId = deleted }, second);
    }

    private static async Task<PlotElementIdentification> AddElement(
        IPlotService plotService,
        PlotFolderIdentification folderId,
        bool publish,
        IReadOnlyCollection<CharacterGroupIdentification>? groups = null,
        IReadOnlyCollection<CharacterIdentification>? characters = null)
    {
        var version = await plotService.CreatePlotElement(
            folderId, "Текст вводной", todoField: "", groups ?? [], characters ?? [], PlotElementType.RegularPlot, isMasterOnly: false);
        if (publish)
        {
            await plotService.PublishElementVersion(version, sendNotification: false, commentText: null);
        }
        return version.PlotElementId;
    }
}
