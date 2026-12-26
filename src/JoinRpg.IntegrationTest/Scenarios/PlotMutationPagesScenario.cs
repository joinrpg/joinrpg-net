using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using HtmlAgilityPack;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;
using JoinRpg.Data.Interfaces;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces.Projects;
using JoinRpg.Web.Plots.Folders;
using Microsoft.AspNetCore.Mvc.Testing;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// POST-ручки сюжетов под мастером: создание, правка и восстановление папки, удаление и восстановление
/// вводной через webapi, создание и правка вводной, удаление папки.
/// </summary>
/// <remarks>
/// Смоук по страницам (<see cref="AllGetPagesSmokeScenario"/>) ходит только по GET, поэтому
/// мутирующие ручки сюжетов не были покрыты вообще — а в прод-логах именно они были самой большой
/// группой ленивых догрузок <c>ProjectAcls</c>: права проверялись через
/// <c>folder.Project.ProjectAcls</c> (#4989).
///
/// Проверку ленивых загрузок делает не сам тест, а <c>LazyLoadAssertingHandler</c> на клиенте
/// фабрики: маршрута нет в <c>lazy-loads-baseline.json</c> — значит догрузок быть не должно
/// (см. docs/lazy-loads-baseline.md). Поэтому тест нарочно ходит через HTTP на реальную БД, а не
/// зовёт <c>IPlotService</c> напрямую: так маршрут попадает в снапшот и защищён от регрессий
/// вместе со всеми остальными.
/// </remarks>
public class PlotMutationPagesScenario(JoinApplicationFactory factory) : IClassFixture<JoinApplicationFactory>
{
    [Fact]
    public async Task PlotMutations_WorkUnderMaster()
    {
        var (masterId, email) = await CreateMasterAsync();
        ProjectIdentification projectId;
        PlotSeedResult seed;
        using (var scope = factory.Services.CreateScope())
        {
            projectId = await TestUserProjectHelpers.CreateProjectAsync(
                scope.ServiceProvider, masterId, "Проект для правки сюжетов через ручки");
        }

        // Папка наполняется «в ширину»: несколько вводных, у каждой несколько таргетов. На одной
        // вводной с одним таргетом N+1 по вводным и их таргетам не отличить от одиночного
        // запроса — так прод-долг по этим ручкам и мерился в ноль (#4988). Таргеты для ширины
        // берём из соседней папки.
        seed = await factory.Services.RunAsAsync(
            masterId,
            async sp =>
            {
                var neighbour = await TestPlotHelpers.SeedPlotFolderAsync(sp, projectId, elementCount: 1);
                return await TestPlotHelpers.SeedPlotFolderAsync(
                    sp,
                    projectId,
                    elementCount: 3,
                    extraTargetChars: [neighbour.TargetCharacterId],
                    extraTargetGroups: [neighbour.TargetGroupId]);
            });

        // Редиректы намеренно не проходим: успех мутации — это 302 на страницу сюжета, а
        // переход по нему замерил бы ленивые загрузки уже другого маршрута.
        var client = await TestUserProjectHelpers.CreateAuthenticatedClientAsync(
            factory.CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false }),
            email,
            followsRedirects: false);

        var project = projectId.Value;
        var folderId = seed.PlotFolderId.PlotFolderId;
        var elementId = seed.ElementIds[0].PlotElementId;

        // Папку создаёт и правит остров PlotFolderEditForm через webapi.
        (await GetPageTextAsync(client, $"{project}/plots/Create")).ShouldContain("Создать сюжет");
        var createdFolderId = await CreateFolderAsync(client, new PlotFolderFormViewModel
        {
            ProjectId = projectId,
            PlotFolderTitleAndTags = "Сюжет через ручку #тег",
            TodoField = "надо доделать",
        });
        var createdPage = await GetPageTextAsync(client, FolderPage(createdFolderId));
        createdPage.ShouldContain("Сюжет «Сюжет через ручку»");
        createdPage.ShouldContain("#тег");
        createdPage.ShouldContain("надо доделать");

        // null в TODO — то же, что пустое поле.
        await UpdateFolderAsync(client, new PlotFolderFormViewModel
        {
            ProjectId = projectId,
            PlotFolderId = seed.PlotFolderId,
            PlotFolderTitleAndTags = "Переименованный сюжет #другойтег",
            TodoField = null!,
        });
        var renamedPage = await GetPageTextAsync(client, FolderPage(seed.PlotFolderId));
        renamedPage.ShouldContain("Сюжет «Переименованный сюжет»");
        renamedPage.ShouldContain("#другойтег");

        await PostAsync(
            client,
            formUrl: $"{project}/plots/CreateElement?plotFolderId={folderId}",
            postUrl: $"{project}/plots/CreateElement",
            ["projectId", project.ToString()],
            ["plotFolderId", folderId.ToString()],
            ["content", "Текст новой вводной"],
            ["todoField", ""],
            ["elementType", "RegularPlot"],
            ["publishNow", "false"],
            ["isMasterOnly", "false"]);

        await PostAsync(
            client,
            // У страницы вводной в query лежит составной типизированный id, а не число.
            formUrl: $"{project}/plots/EditElement?elementId={Uri.EscapeDataString(seed.ElementIds[0].ToString())}",
            postUrl: $"{project}/plots/EditElement",
            ["projectId", project.ToString()],
            ["plotFolderId", folderId.ToString()],
            ["plotelementid", elementId.ToString()],
            ["content", "Исправленный текст вводной"],
            ["todoField", ""],
            ["isMasterOnly", "false"]);

        // Удаление и восстановление вводной — ajax-ручки острова, без antiforgery и с типизированными
        // id в query, как их шлёт клиент острова (PlotClient).
        var apiElementId = seed.ElementIds[1];
        foreach (var action in new[] { "DeleteElement", "UnDeleteElement" })
        {
            var apiResponse = await client.PostAsync(
                $"webapi/plots/{action}?projectId={Uri.EscapeDataString(apiElementId.ProjectId.ToString())}"
                + $"&elementId={Uri.EscapeDataString(apiElementId.ToString())}",
                new StringContent(""));
            apiResponse.StatusCode.ShouldBe(HttpStatusCode.OK, $"POST webapi/plots/{action}");
        }

        await PostAsync(
            client,
            formUrl: $"{project}/plots/Delete?plotFolderId={folderId}",
            postUrl: $"{project}/plots/Delete",
            ["projectId", project.ToString()],
            ["plotFolderId", folderId.ToString()]);

        // Папка действительно удалена: без этой проверки тест доказывал бы только то, что ручки
        // отвечают редиректом. Папка с вводными удаляется мягко, форма предлагает её восстановить.
        (await GetPageTextAsync(client, FolderPage(seed.PlotFolderId))).ShouldContain("Восстановить");

        await UpdateFolderAsync(client, new PlotFolderFormViewModel
        {
            ProjectId = projectId,
            PlotFolderId = seed.PlotFolderId,
            PlotFolderTitleAndTags = "Восстановленный",
        });
        var restoredPage = await GetPageTextAsync(client, FolderPage(seed.PlotFolderId));
        restoredPage.ShouldContain("Сюжет «Восстановленный»");
        restoredPage.ShouldContain("Сохранить");
        restoredPage.ShouldNotContain("#другойтег");
    }

    /// <summary>
    /// Вводную сохранить не удалось: мастер видит форму вводной с причиной и своим вводом, а в базе всё по-прежнему.
    /// </summary>
    [Theory]
    [InlineData("Новый текст", "не группа", "Не удалось распознать идентификатор")]
    [InlineData("Новый текст", "CharacterGroupId(999999-1)", "относится к другому проекту")]
    [InlineData("Новый текст", "999999999", "Группы не найдены в проекте")]
    [InlineData("", null, "Текст — обязательное поле")]
    [InlineData("  \n ", null, "Текст — обязательное поле")]
    public async Task EditElement_Failed_ShowsFormWithReasonAndInput(string content, string? targetGroup, string expectedError)
    {
        const string todo = "не потерять этот TODO";
        var (masterId, email) = await CreateMasterAsync();
        var (projectId, seed) = await CreateProjectWithPlotAsync(masterId);
        var client = await TestUserProjectHelpers.CreateAuthenticatedClientAsync(factory.CreateClient(), email);
        var elementId = seed.ElementIds[0];
        var formUrl = $"{projectId.Value}/plots/EditElement?elementId={Uri.EscapeDataString(elementId.ToString())}";

        List<(string, string)> fields =
        [
            ("projectId", projectId.Value.ToString()),
            ("plotFolderId", seed.PlotFolderId.PlotFolderId.ToString()),
            ("plotelementid", elementId.PlotElementId.ToString()),
            ("content", content),
            ("todoField", todo),
            ("isMasterOnly", "false"),
            ("targetCharacters", seed.TargetCharacterId.ToString()),
        ];
        if (targetGroup is not null)
        {
            fields.Add(("targetGroups", targetGroup));
        }

        var response = await client.PostFormAsync(
            $"{projectId.Value}/plots/EditElement", await client.GetAntiforgeryTokenAsync(formUrl), [.. fields]);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.DescribeValidationErrorsAsync()).ShouldContain(expectedError);
        var page = await response.AsHtmlDocument();
        PageText(page).ShouldContain("Редактирование вводной");
        PageText(page).ShouldContain(todo);
        // Для пустого текста содержательна вторая проверка: старый текст из базы вместо ввода не подставился.
        PageText(page).ShouldContain(content.Trim());
        PageText(page).ShouldNotContain(seed.ElementContents[0]);
        // Привязку к группе мастер в этой отправке снял, к персонажу — оставил.
        var model = IslandParameters(page).ShouldHaveSingleItem();
        model.ShouldContain($"\"TargetCharacters\":[\"{seed.TargetCharacterId}\"]", Case.Insensitive);
        model.ShouldNotContain($"\"TargetGroups\":[\"{seed.TargetGroupId}\"]", Case.Insensitive);

        using var scope = factory.Services.CreateScope();
        var element = (await scope.ServiceProvider.GetRequiredService<IPlotRepository>().GetPlotElementDetails(elementId)).ShouldNotBeNull();
        element.CurrentVersion.Content.ShouldNotBeNull().Value.ShouldBe(seed.ElementContents[0]);
        element.IsLastVersionPublished.ShouldBeTrue();
    }

    /// <summary>При создании отказ устроен так же: форма с причиной и вводом, вводная не появилась.</summary>
    [Theory]
    [InlineData("", null, "Текст — обязательное поле")]
    [InlineData("Новый текст", "не группа", "Не удалось распознать идентификатор")]
    public async Task CreateElement_Failed_ShowsFormWithReasonAndInput(string content, string? targetGroup, string expectedError)
    {
        const string todo = "не потерять этот TODO";
        var (masterId, email) = await CreateMasterAsync();
        var (projectId, seed) = await CreateProjectWithPlotAsync(masterId);
        var client = await TestUserProjectHelpers.CreateAuthenticatedClientAsync(factory.CreateClient(), email);
        var url = $"{projectId.Value}/plots/CreateElement";

        List<(string, string)> fields =
        [
            ("projectId", projectId.Value.ToString()),
            ("plotFolderId", seed.PlotFolderId.PlotFolderId.ToString()),
            ("content", content),
            ("todoField", todo),
            ("elementType", "RegularPlot"),
            ("publishNow", "false"),
            ("isMasterOnly", "false"),
        ];
        if (targetGroup is not null)
        {
            fields.Add(("targetGroups", targetGroup));
        }

        var response = await client.PostFormAsync(url, await client.GetAntiforgeryTokenAsync(url), [.. fields]);

        response.StatusCode.ShouldBe(HttpStatusCode.OK);
        (await response.DescribeValidationErrorsAsync()).ShouldContain(expectedError);
        PageText(await response.AsHtmlDocument()).ShouldContain(todo);

        using var scope = factory.Services.CreateScope();
        var folder = (await scope.ServiceProvider.GetRequiredService<IPlotRepository>().GetPlotFolderDetails(seed.PlotFolderId)).ShouldNotBeNull();
        folder.Elements.Count.ShouldBe(seed.ElementIds.Count);
    }

    /// <summary>Пустое название и название из одних тегов — отказ с текстом для формы, а не 500.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("#тег #другойтег")]
    public async Task FolderWithoutTitle_RefusedWithReason(string? title)
    {
        var (masterId, email) = await CreateMasterAsync();
        var (projectId, seed) = await CreateProjectWithPlotAsync(masterId);
        var client = await TestUserProjectHelpers.CreateAuthenticatedClientAsync(factory.CreateClient(), email);

        PlotFolderFormViewModel Form(PlotFolderIdentification? folderId) => new()
        {
            ProjectId = projectId,
            PlotFolderId = folderId,
            PlotFolderTitleAndTags = title!,
        };

        foreach (var response in new[]
        {
            await client.PostAsJsonAsync($"webapi/plots/CreatePlotFolder?projectId={projectId.Value}", Form(null)),
            await client.PostAsJsonAsync($"webapi/plots/UpdatePlotFolder?projectId={projectId.Value}", Form(seed.PlotFolderId)),
        })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
            // Так ответ разбирает клиент острова.
            (await Should.ThrowAsync<ServerProblemException>(response.EnsureSuccessOrThrowProblem))
                .Message.ShouldStartWith("Необходимо указать название сюжета");
        }
    }

    /// <summary>Краткое содержание сохраняется при создании и правке; пустое, из пробелов и null — это «не заполнено».</summary>
    [Fact]
    public async Task FolderSummary_SavedAndNormalized()
    {
        var (masterId, email) = await CreateMasterAsync();
        ProjectIdentification projectId;
        using (var scope = factory.Services.CreateScope())
        {
            projectId = await TestUserProjectHelpers.CreateProjectAsync(scope.ServiceProvider, masterId, "Проект с кратким содержанием");
        }
        var client = await TestUserProjectHelpers.CreateAuthenticatedClientAsync(factory.CreateClient(), email);

        PlotFolderFormViewModel Form(PlotFolderIdentification? folderId, string? summary) => new()
        {
            ProjectId = projectId,
            PlotFolderId = folderId,
            PlotFolderTitleAndTags = "Сюжет",
            Summary = summary!,
        };

        async Task<string?> ReadSummaryAsync(PlotFolderIdentification folderId)
        {
            using var scope = factory.Services.CreateScope();
            var folder = await scope.ServiceProvider.GetRequiredService<IPlotRepository>().GetPlotFolderDetails(folderId);
            return folder.ShouldNotBeNull().MasterSummary?.Value;
        }

        var folderId = await CreateFolderAsync(client, Form(null, "  Заговор **эльфов**\n"));
        (await ReadSummaryAsync(folderId)).ShouldBe("Заговор **эльфов**");
        // Мастеру с формой страница отдаёт исходный markdown.
        (await GetPageTextAsync(client, FolderPage(folderId))).ShouldContain("Заговор **эльфов**");

        foreach (var empty in new[] { null, "", " \n " })
        {
            await UpdateFolderAsync(client, Form(folderId, "Заговор гномов"));
            (await ReadSummaryAsync(folderId)).ShouldBe("Заговор гномов");

            await UpdateFolderAsync(client, Form(folderId, empty));
            (await ReadSummaryAsync(folderId)).ShouldBeNull();

            (await ReadSummaryAsync(await CreateFolderAsync(client, Form(null, empty)))).ShouldBeNull();
        }
    }

    /// <summary>
    /// Опубликованные сюжеты видят все, но TODO сюжета — только мастера: у остальных его нет ни на экране,
    /// ни в параметрах островов (они лежат в разметке в base64).
    /// </summary>
    [Fact]
    public async Task PublishedPlots_FolderTodoVisibleOnlyToMaster()
    {
        const string todo = "секретный план сюжета";
        var (masterId, email) = await CreateMasterAsync();
        var (projectId, seed) = await CreateProjectWithPlotAsync(masterId);
        var masterClient = await TestUserProjectHelpers.CreateAuthenticatedClientAsync(factory.CreateClient(), email);
        await UpdateFolderAsync(masterClient, new PlotFolderFormViewModel
        {
            ProjectId = projectId,
            PlotFolderId = seed.PlotFolderId,
            PlotFolderTitleAndTags = "Опубликованный сюжет",
            Summary = "Заговор **эльфов**",
            TodoField = todo,
        });

        // Пока форма доступна, TODO в параметрах острова есть — значит, разбор ниже умеет его находить.
        var editorPage = await GetPageAsync(masterClient, FolderPage(seed.PlotFolderId));
        IslandParameters(editorPage).ShouldContain(parameters => parameters.Contains(todo));

        // Публикуются сюжеты вместе с закрытием проекта.
        await factory.Services.RunAsAsync(
            masterId, sp => sp.GetRequiredService<IProjectService>().CloseProject(projectId, publishPlot: true));

        var strangerPage = await GetPageAsync(factory.CreateClient(), FolderPage(seed.PlotFolderId));
        PageText(strangerPage).ShouldContain("Сюжет «Опубликованный сюжет»");
        PageText(strangerPage).ShouldContain(seed.ElementContents[0]);
        PageText(strangerPage).ShouldNotContain(todo);
        IslandParameters(strangerPage).ShouldNotBeEmpty();
        IslandParameters(strangerPage).ShouldAllBe(parameters => !parameters.Contains(todo));

        // Проект в архиве: мастер TODO видит, но формы правки у него уже нет.
        var archivedPage = await GetPageAsync(masterClient, FolderPage(seed.PlotFolderId));
        PageText(archivedPage).ShouldContain(todo);
        PageText(archivedPage).ShouldContain("Заговор эльфов");
        PageText(archivedPage).ShouldNotContain("Сохранить");
        IslandParameters(archivedPage).ShouldAllBe(parameters => !parameters.Contains(todo));
    }

    /// <summary>Ручки формы отказывают постороннему, а в архивном проекте — и мастеру, с причиной для формы.</summary>
    [Fact]
    public async Task FolderForm_RefusedForStrangerAndInArchivedProject()
    {
        var (masterId, email) = await CreateMasterAsync();
        var (projectId, seed) = await CreateProjectWithPlotAsync(masterId);
        var masterClient = await TestUserProjectHelpers.CreateAuthenticatedClientAsync(factory.CreateClient(), email);
        var (_, strangerEmail) = await CreateMasterAsync();
        var strangerClient = await TestUserProjectHelpers.CreateAuthenticatedClientAsync(factory.CreateClient(), strangerEmail);

        Task<HttpResponseMessage> Create(HttpClient client) => client.PostAsJsonAsync(
            $"webapi/plots/CreatePlotFolder?projectId={projectId.Value}",
            new PlotFolderFormViewModel { ProjectId = projectId, PlotFolderTitleAndTags = "Новый" });
        Task<HttpResponseMessage> Update(HttpClient client) => client.PostAsJsonAsync(
            $"webapi/plots/UpdatePlotFolder?projectId={projectId.Value}",
            new PlotFolderFormViewModel { ProjectId = projectId, PlotFolderId = seed.PlotFolderId, PlotFolderTitleAndTags = "Новый" });

        (await Create(strangerClient)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);
        (await Update(strangerClient)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

        await factory.Services.RunAsAsync(
            masterId, sp => sp.GetRequiredService<IProjectService>().CloseProject(projectId, publishPlot: false));

        foreach (var response in new[] { await Create(masterClient), await Update(masterClient) })
        {
            response.StatusCode.ShouldBe(HttpStatusCode.Conflict);
            (await Should.ThrowAsync<ServerProblemException>(response.EnsureSuccessOrThrowProblem))
                .Message.ShouldStartWith("Проект находится в архиве");
        }
    }

    private async Task<(ProjectIdentification ProjectId, PlotSeedResult Seed)> CreateProjectWithPlotAsync(UserIdentification masterId)
    {
        ProjectIdentification projectId;
        using (var scope = factory.Services.CreateScope())
        {
            projectId = await TestUserProjectHelpers.CreateProjectAsync(scope.ServiceProvider, masterId, "Проект с сюжетом");
        }
        var seed = await factory.Services.RunAsAsync(
            masterId, sp => TestPlotHelpers.SeedPlotFolderAsync(sp, projectId, elementCount: 1));
        return (projectId, seed);
    }

    private static string FolderPage(PlotFolderIdentification folderId)
        => $"{folderId.ProjectId.Value}/plots/Edit?plotFolderId={folderId.PlotFolderId}";

    private static async Task<PlotFolderIdentification> CreateFolderAsync(HttpClient client, PlotFolderFormViewModel form)
    {
        var response = await client.PostAsJsonAsync($"webapi/plots/CreatePlotFolder?projectId={form.ProjectId.Value}", form);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
        return (await response.Content.ReadFromJsonAsync<PlotFolderIdentification>()).ShouldNotBeNull();
    }

    private static async Task UpdateFolderAsync(HttpClient client, PlotFolderFormViewModel form)
    {
        var response = await client.PostAsJsonAsync($"webapi/plots/UpdatePlotFolder?projectId={form.ProjectId.Value}", form);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private static async Task<HtmlDocument> GetPageAsync(HttpClient client, string url)
    {
        var response = await client.GetAsync(url);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, $"GET {url}");
        return await response.AsHtmlDocument();
    }

    private static async Task<string> GetPageTextAsync(HttpClient client, string url) => PageText(await GetPageAsync(client, url));

    // Кириллица приезжает числовыми HTML-сущностями, InnerText их не раскрывает.
    private static string PageText(HtmlDocument page)
        => WebUtility.HtmlDecode(page.DocumentNode.SelectSingleNode("//body").ShouldNotBeNull().InnerText);

    /// <summary>Значения параметров всех WebAssembly-островов страницы, раскодированные из маркеров.</summary>
    private static List<string> IslandParameters(HtmlDocument page)
    {
        const string prefix = "<!--Blazor:";
        List<string> result = [];
        foreach (var comment in page.DocumentNode.SelectNodes("//comment()")?.Select(node => node.InnerHtml) ?? [])
        {
            if (!comment.StartsWith(prefix, StringComparison.Ordinal))
            {
                continue;
            }
            using var marker = JsonDocument.Parse(comment[prefix.Length..^"-->".Length]);
            if (marker.RootElement.TryGetProperty("parameterValues", out var values) && values.GetString() is string base64)
            {
                using var parameters = JsonDocument.Parse(Convert.FromBase64String(base64));
                // Строки внутри JSON экранированы (\u0441…) — приводим к читаемому виду.
                result.Add(JsonSerializer.Serialize(parameters.RootElement, ReadableJson));
            }
        }
        return result;
    }

    private static readonly JsonSerializerOptions ReadableJson = new() { Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping };

    /// <summary>
    /// Отправляет форму: сначала GET страницы за antiforgery-токеном, потом POST. Ответ должен быть
    /// редиректом — контроллеры сюжетов на ошибке отдают 200 с той же формой.
    /// </summary>
    private static async Task PostAsync(
        HttpClient client,
        string formUrl,
        string postUrl,
        params string[][] fields)
    {
        var token = await client.GetAntiforgeryTokenAsync(formUrl);

        var response = await client.PostFormAsync(
            postUrl,
            token,
            [.. fields.Select(field => (field[0], field[1]))]);

        response.StatusCode.ShouldBe(
            HttpStatusCode.Found,
            $"POST {postUrl} не сохранил изменения: {await response.DescribeValidationErrorsAsync()}");
    }

    private async Task<(UserIdentification MasterId, string Email)> CreateMasterAsync()
    {
        using var scope = factory.Services.CreateScope();
        return await TestUserProjectHelpers.CreateTestUserWithEmailAsync(scope.ServiceProvider);
    }
}
