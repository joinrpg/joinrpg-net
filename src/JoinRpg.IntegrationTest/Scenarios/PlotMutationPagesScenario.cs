using System.Net;
using System.Text.Encodings.Web;
using System.Text.Json;
using HtmlAgilityPack;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents;
using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.IntegrationTest.TestInfrastructure;
using JoinRpg.Services.Interfaces;
using JoinRpg.Services.Interfaces.ProjectAccess;
using JoinRpg.Services.Interfaces.Projects;
using JoinRpg.Web.Plots.Elements;
using JoinRpg.Web.Plots.Folders;
using Microsoft.AspNetCore.Mvc.Testing;

namespace JoinRpg.IntegrationTest.Scenarios;

/// <summary>
/// POST-ручки сюжетов под мастером: создание, правка и восстановление папки, создание, правка, удаление
/// и восстановление вводной через webapi, удаление папки.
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

        // Вводную создаёт и правит остров PlotElementEditForm через webapi.
        (await GetPageTextAsync(client, $"{project}/plots/CreateElement?plotFolderId={folderId}")).ShouldContain("Добавить вводную");
        await SaveElementAsync(client, new PlotElementCreateViewModel
        {
            ProjectId = projectId,
            PlotFolderId = seed.PlotFolderId,
            HasPlotEditAccess = true,
            Content = "Текст новой вводной",
            TargetCharacters = [seed.TargetCharacterId],
            PublishNow = true,
        });
        await SaveElementAsync(client, EditForm(seed, "Исправленный текст вводной"));
        var elements = (await ReadFolderAsync(seed.PlotFolderId)).Elements;
        var created = elements.Single(e => e.CurrentVersion.Content?.Value == "Текст новой вводной");
        created.IsLastVersionPublished.ShouldBeTrue();
        created.Target.CharacterTargets.ShouldHaveSingleItem().CharacterId.ShouldBe(seed.TargetCharacterId);
        elements.Single(e => e.Id == seed.ElementIds[0]).CurrentVersion.Content?.Value.ShouldBe("Исправленный текст вводной");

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
        // отвечают редиректом. Папка с вводными удаляется мягко, диалог предлагает её восстановить.
        (await GetPageTextAsync(client, FolderPage(seed.PlotFolderId))).ShouldContain("Восстановление сюжета");

        await UpdateFolderAsync(client, new PlotFolderFormViewModel
        {
            ProjectId = projectId,
            PlotFolderId = seed.PlotFolderId,
            PlotFolderTitleAndTags = "Восстановленный",
        });
        var restoredPage = await GetPageTextAsync(client, FolderPage(seed.PlotFolderId));
        restoredPage.ShouldContain("Сюжет «Восстановленный»");
        restoredPage.ShouldContain("Редактирование сюжета");
        restoredPage.ShouldNotContain("#другойтег");
    }

    public enum BadInput { NoText, BlankText, UnknownGroup, ForeignGroup, ForeignCharacter, GridWithoutList, UnknownType }

    /// <summary>Вводную сохранить нельзя: форма получает причину, а в базе всё по-прежнему.</summary>
    [Theory]
    [InlineData(BadInput.NoText, HttpStatusCode.BadRequest, "Заполните текст вводной")]
    [InlineData(BadInput.BlankText, HttpStatusCode.BadRequest, "Заполните текст вводной")]
    [InlineData(BadInput.GridWithoutList, HttpStatusCode.BadRequest, "Выберите сетку ролей")]
    [InlineData(BadInput.UnknownType, HttpStatusCode.BadRequest, "Неизвестный тип вводной")]
    [InlineData(BadInput.UnknownGroup, HttpStatusCode.NotFound, "Группы не найдены в проекте")]
    [InlineData(BadInput.ForeignGroup, HttpStatusCode.NotFound, "Группы не найдены в проекте")]
    [InlineData(BadInput.ForeignCharacter, HttpStatusCode.NotFound, "Запрошенный объект не найден")]
    public async Task ElementForm_RefusedWithReason(BadInput input, HttpStatusCode expectedStatus, string expectedError)
    {
        var (masterId, email) = await CreateMasterAsync();
        var (projectId, seed) = await CreateProjectWithPlotAsync(masterId);
        var (_, foreignSeed) = await CreateProjectWithPlotAsync(masterId);
        var client = await TestUserProjectHelpers.CreateAuthenticatedClientAsync(factory.CreateClient(), email);

        void Spoil(PlotElementViewModelBase form)
        {
            switch (input)
            {
                case BadInput.NoText:
                    form.Content = null!;
                    break;
                case BadInput.BlankText:
                    form.Content = "  \n ";
                    break;
                case BadInput.GridWithoutList:
                    form.ElementType = PlotElementTypeView.RoleGrid;
                    break;
                case BadInput.UnknownType:
                    form.ElementType = (PlotElementTypeView)99;
                    break;
                case BadInput.UnknownGroup:
                    form.TargetGroups = [new CharacterGroupIdentification(projectId, 999999999)];
                    break;
                case BadInput.ForeignGroup:
                    form.TargetGroups = [foreignSeed.TargetGroupId];
                    break;
                case BadInput.ForeignCharacter:
                    form.TargetCharacters = [foreignSeed.TargetCharacterId];
                    break;
                default:
                    throw new ArgumentOutOfRangeException(nameof(input));
            }
        }

        var editForm = EditForm(seed, "Новый текст");
        Spoil(editForm);
        var createForm = new PlotElementCreateViewModel
        {
            ProjectId = projectId,
            PlotFolderId = seed.PlotFolderId,
            HasPlotEditAccess = true,
            Content = "Новый текст",
        };
        Spoil(createForm);

        foreach (var response in new[] { await PostElementAsync(client, editForm), await PostElementAsync(client, createForm) })
        {
            response.StatusCode.ShouldBe(expectedStatus);
            (await Should.ThrowAsync<ServerProblemException>(response.EnsureSuccessOrThrowProblem))
                .Message.ShouldStartWith(expectedError);
        }

        var element = (await ReadFolderAsync(seed.PlotFolderId)).Elements.ShouldHaveSingleItem();
        element.CurrentVersion.Content.ShouldNotBeNull().Value.ShouldBe(seed.ElementContents[0]);
        element.IsLastVersionPublished.ShouldBeTrue();
        element.Target.GroupTargets.ShouldHaveSingleItem().CharacterGroupId.ShouldBe(seed.TargetGroupId);
    }

    /// <summary>
    /// Мастер без права редактора сюжетов правит неопубликованную вводную целиком, а у опубликованной — только текст.
    /// </summary>
    [Fact]
    public async Task MasterWithoutPlotPermission_EditsEverythingUntilPublished()
    {
        var (ownerId, _) = await CreateMasterAsync();
        var (projectId, seed) = await CreateProjectWithPlotAsync(ownerId);
        var (masterId, email) = await CreateMasterAsync();
        await factory.Services.RunAsAsync(ownerId, sp =>
            sp.GetRequiredService<IProjectAccessService>().GrantAccess(new GrantAccessRequest
            {
                ProjectId = projectId,
                UserId = masterId,
                Role = new("Мастер"),
                Permissions = [],
            }));
        var client = await TestUserProjectHelpers.CreateAuthenticatedClientAsync(factory.CreateClient(), email);

        // Опубликована. Полную правку сервер не принимает, даже если форма уверяет, что можно.
        var fullEdit = EditForm(seed, "Новый текст");
        fullEdit.TargetGroups = [];
        fullEdit.HasManageAccess = true;
        fullEdit.HasPublishedVersion = true;
        var refusal = await PostElementAsync(client, fullEdit);
        refusal.StatusCode.ShouldBe(HttpStatusCode.BadRequest);
        (await Should.ThrowAsync<ServerProblemException>(refusal.EnsureSuccessOrThrowProblem))
            .Message.ShouldStartWith("Вводная уже опубликована");

        fullEdit.HasManageAccess = false;
        await SaveElementAsync(client, fullEdit);
        var element = await ReadElementAsync();
        element.CurrentVersion.Content.ShouldNotBeNull().Value.ShouldBe("Новый текст");
        element.Target.GroupTargets.ShouldHaveSingleItem();

        await factory.Services.RunAsAsync(ownerId, sp => sp.GetRequiredService<IPlotService>().UnPublishElement(seed.ElementIds[0]));

        // Снята с публикации: меняется и привязка, и признак мастерского текста.
        fullEdit.HasPublishedVersion = false;
        await SaveElementAsync(client, fullEdit);
        element = await ReadElementAsync();
        element.Target.GroupTargets.ShouldBeEmpty();
        element.Target.CharacterTargets.ShouldHaveSingleItem().CharacterId.ShouldBe(seed.TargetCharacterId);

        fullEdit.IsMasterOnly = true;
        await SaveElementAsync(client, fullEdit);
        element = await ReadElementAsync();
        element.IsMasterOnly.ShouldBeTrue();
        element.Target.CharacterTargets.ShouldBeEmpty();

        async Task<PlotElementDetailsDto> ReadElementAsync() => (await ReadFolderAsync(seed.PlotFolderId)).Elements.ShouldHaveSingleItem();
    }

    /// <summary>
    /// Удалённая группа остаётся в привязке вводной, но в форме её не видно — значит, и отправлять её форма не должна.
    /// </summary>
    [Theory]
    [InlineData("editElement?elementId=")]
    [InlineData("createElement?copyFrom=")]
    public async Task DeletedTargetGroup_NotPassedToForm(string page)
    {
        var (masterId, email) = await CreateMasterAsync();
        var (projectId, seed) = await CreateProjectWithPlotAsync(masterId);
        var client = await TestUserProjectHelpers.CreateAuthenticatedClientAsync(factory.CreateClient(), email);
        var url = $"{projectId.Value}/plots/{page}{Uri.EscapeDataString(seed.ElementIds[0].ToString())}";
        (await ReadFormGroupsAsync(client, url)).ShouldBe([seed.TargetGroupId]);

        _ = await factory.Services.RunAsAsync(masterId, async sp =>
        {
            await sp.GetRequiredService<ICharacterGroupService>().DeleteCharacterGroup(seed.TargetGroupId);
            return true;
        });

        (await ReadFolderAsync(seed.PlotFolderId)).Elements.ShouldHaveSingleItem().Target.GroupTargets
            .ShouldHaveSingleItem().CharacterGroupId.ShouldBe(seed.TargetGroupId);
        (await ReadFormGroupsAsync(client, url)).ShouldBeEmpty();
    }

    // Модель формы лежит в маркере острова: JSON в base64.
    private static async Task<CharacterGroupIdentification[]> ReadFormGroupsAsync(HttpClient client, string url)
    {
        const string Marker = "\"parameterValues\":\"";
        var html = await client.GetStringAsync(url);
        foreach (var part in html.Split(Marker).Skip(1))
        {
            var base64 = JsonSerializer.Deserialize<string>($"\"{part[..part.IndexOf('"')]}\"")!;
            using var values = JsonDocument.Parse(Convert.FromBase64String(base64));
            foreach (var value in values.RootElement.EnumerateArray().Where(v => v.ValueKind == JsonValueKind.Object))
            {
                var groups = value.EnumerateObject()
                    .FirstOrDefault(p => p.Name.Equals("TargetGroups", StringComparison.OrdinalIgnoreCase)).Value;
                if (groups.ValueKind == JsonValueKind.Array)
                {
                    return groups.Deserialize<CharacterGroupIdentification[]>()!;
                }
            }
        }
        throw new InvalidOperationException($"На странице {url} нет формы вводной");
    }

    private static PlotElementEditViewModel EditForm(PlotSeedResult seed, string content) => new()
    {
        ProjectId = seed.PlotFolderId.ProjectId,
        ElementId = seed.ElementIds[0],
        Content = content,
        TargetCharacters = [seed.TargetCharacterId],
        TargetGroups = [seed.TargetGroupId],
    };

    // Сериализуем конкретный тип — так же, как клиент острова.
    private static Task<HttpResponseMessage> PostElementAsync(HttpClient client, PlotElementViewModelBase form) => form switch
    {
        PlotElementCreateViewModel create => client.PostAsJsonAsync($"webapi/plots/CreatePlotElement?projectId={form.ProjectId.Value}", create),
        PlotElementEditViewModel edit => client.PostAsJsonAsync($"webapi/plots/UpdatePlotElement?projectId={form.ProjectId.Value}", edit),
        _ => throw new ArgumentOutOfRangeException(nameof(form)),
    };

    private static async Task SaveElementAsync(HttpClient client, PlotElementViewModelBase form)
    {
        var response = await PostElementAsync(client, form);
        response.StatusCode.ShouldBe(HttpStatusCode.OK, await response.Content.ReadAsStringAsync());
    }

    private async Task<PlotFolderDetailsDto> ReadFolderAsync(PlotFolderIdentification folderId)
    {
        using var scope = factory.Services.CreateScope();
        return (await scope.ServiceProvider.GetRequiredService<IPlotRepository>().GetPlotFolderDetails(folderId)).ShouldNotBeNull();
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
        // На странице содержание отрендерено, а форма правки получает исходный markdown.
        (await GetPageTextAsync(client, FolderPage(folderId))).ShouldContain("Заговор эльфов");
        var form = await (await GetFolderForEditAsync(client, folderId)).ReadFromJsonOrThrowProblem<PlotFolderFormViewModel>();
        form.PlotFolderId.ShouldBe(folderId);
        form.Summary.ShouldBe("Заговор **эльфов**");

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

        // В списке мастера TODO лежит в параметрах острова — значит, разбор ниже умеет его находить.
        var masterList = await GetPageAsync(masterClient, $"{projectId.Value}/plots");
        IslandParameters(masterList).ShouldContain(parameters => parameters.Contains(todo));

        var editorPage = PageText(await GetPageAsync(masterClient, FolderPage(seed.PlotFolderId)));
        editorPage.ShouldContain(todo);
        editorPage.ShouldContain("Редактирование сюжета");

        // Публикуются сюжеты вместе с закрытием проекта.
        await factory.Services.RunAsAsync(
            masterId, sp => sp.GetRequiredService<IProjectService>().CloseProject(projectId, publishPlot: true));

        var strangerPage = await GetPageAsync(factory.CreateClient(), FolderPage(seed.PlotFolderId));
        PageText(strangerPage).ShouldContain("Сюжет «Опубликованный сюжет»");
        PageText(strangerPage).ShouldContain(seed.ElementContents[0]);
        PageText(strangerPage).ShouldNotContain(todo);
        IslandParameters(strangerPage).ShouldNotBeEmpty();
        IslandParameters(strangerPage).ShouldAllBe(parameters => !parameters.Contains(todo));

        // Проект в архиве: мастер TODO видит, но править уже не может.
        var archivedPage = await GetPageAsync(masterClient, FolderPage(seed.PlotFolderId));
        PageText(archivedPage).ShouldContain(todo);
        PageText(archivedPage).ShouldContain("Заговор эльфов");
        PageText(archivedPage).ShouldNotContain("Редактирование сюжета");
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
        (await GetFolderForEditAsync(strangerClient, seed.PlotFolderId)).StatusCode.ShouldBe(HttpStatusCode.Forbidden);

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

    // Адрес — как у клиента острова (PlotClient).
    private static Task<HttpResponseMessage> GetFolderForEditAsync(HttpClient client, PlotFolderIdentification folderId)
        => client.GetAsync($"webapi/plots/GetPlotFolderForEdit?projectId={folderId.ProjectId.Value}&plotFolderId={folderId}");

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
