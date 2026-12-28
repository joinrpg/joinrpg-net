using JoinRpg.Common.PrimitiveTypes.Users;
using JoinRpg.Data.Interfaces;
using JoinRpg.Data.Interfaces.Plots;
using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.WebPortal.Managers.Plots;
using JoinRpg.XGameApi.Contract;

namespace JoinRpg.WebPortal.Managers.Test.Plots;

/// <summary>
/// <see cref="PlotApiViewService"/> — чтение сюжетов для MCP (ADR035).
/// </summary>
public class PlotApiViewServiceTests
{
    private readonly MockedProject mock = new();
    private readonly FakePlotRepository repository = new();

    private ProjectIdentification ProjectId => mock.ProjectInfo.ProjectId;

    private PlotApiViewService CreateService(int? userId = null) => new(
        repository,
        new FakeCharacterInfoRepository(mock),
        new FakeProjectMetadataRepository(mock),
        new FakeCurrentUserAccessor(userId ?? mock.Master.UserId),
        // Правка — вызов сервиса и чтение результата: её проверяют PlotServiceImplTest и XApiPlotsTests.
        plotService: null!);

    private PlotTextDto Element(
        int id,
        int plotId = 1,
        CharacterIdentification[]? characters = null,
        CharacterGroupIdentification[]? groups = null,
        int? published = null)
        => new()
        {
            Id = new PlotVersionIdentification(ProjectId, plotId, id, 3),
            Content = new MarkdownDbValue("Текст"),
            TodoField = "",
            Latest = true,
            Published = published == 3,
            HasPublished = published is not null,
            PublishedVersion = published,
            Completed = published == 3,
            IsActive = true,
            ElementType = PlotElementType.RegularPlot,
            RolesListId = null,
            Target = new TargetsInfo(
                [.. (characters ?? []).Select(character => new CharacterTarget(character, "Персонаж"))],
                [.. (groups ?? []).Select(group => new GroupTarget(group, "Группа"))]),
        };

    private void AddPlot(
        int id,
        string title = "Сюжет",
        string todo = "",
        string? summary = null,
        string[]? tags = null,
        bool isActive = true,
        int elementsCount = 1,
        bool hasIncomplete = false)
        => repository.Folders.Add(new PlotFolderListItemDto(
            new PlotFolderIdentification(ProjectId, id), title, todo, summary is null ? null : new MarkdownString(summary),
            isActive, tags ?? [], elementsCount, ElementsVisibleToAllCount: 0, hasIncomplete));

    private async Task<int[]> Search(string? query = null, PlotStatusFilterEnum status = PlotStatusFilterEnum.Any)
    {
        var result = await CreateService().SearchPlots(ProjectId, query, status);
        result.TotalCount.ShouldBe(result.Plots.Length);
        result.HasMore.ShouldBeFalse();
        return [.. result.Plots.Select(plot => plot.PlotFolderId)];
    }

    private PlotFolderIdentification PlotId(int id) => new(ProjectId, id);

    [Fact]
    public async Task NotMaster_IsRejectedEverywhere()
    {
        var service = CreateService(mock.Player.UserId);

        _ = await Should.ThrowAsync<NoAccessToProjectException>(() => service.SearchPlots(ProjectId));
        _ = await Should.ThrowAsync<NoAccessToProjectException>(() => service.GetPlotsForTarget(new CharacterIdentification(ProjectId, 1)));
        _ = await Should.ThrowAsync<NoAccessToProjectException>(() => service.GetPlotsForTarget(mock.ProjectInfo.GroupTree.RootGroupId));
        _ = await Should.ThrowAsync<NoAccessToProjectException>(() => service.SearchPlotElements(ProjectId, "слово"));
        _ = await Should.ThrowAsync<NoAccessToProjectException>(() => service.GetPlots(ProjectId, [1]));
        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => service.GetPlotElements(ProjectId, [new PlotElementRequest { PlotFolderId = 1, PlotElementId = 1 }]));
    }

    [Fact]
    public async Task Search_FiltersByStatus()
    {
        AddPlot(1);
        AddPlot(2, todo: "дописать");
        AddPlot(3, hasIncomplete: true);
        AddPlot(4, elementsCount: 0);
        AddPlot(5, isActive: false);

        (await Search()).ShouldBe([1, 2, 3, 4]);
        (await Search(status: PlotStatusFilterEnum.Completed)).ShouldBe([1]);
        (await Search(status: PlotStatusFilterEnum.InWork)).ShouldBe([2, 3, 4]);
    }

    [Theory]
    [InlineData("заговор", new[] { 1 })]
    [InlineData("ЧЕРНЫЙ", new[] { 1 })]
    [InlineData("#интрига", new[] { 2 })]
    [InlineData("наследств", new[] { 3 })]
    [InlineData("интрига корол", new[] { 2 })]
    [InlineData("заговор наследство", new int[0])]
    [InlineData("дописать", new int[0])]
    [InlineData("  # ", new[] { 1, 2, 3 })]
    public async Task Search_FindsAllWordsInTitleTagsAndSummary(string query, int[] expected)
    {
        AddPlot(1, title: "Чёрный заговор", todo: "дописать");
        AddPlot(2, tags: ["интрига"], summary: "Свадьба короля");
        AddPlot(3, summary: "Делят наследство");

        (await Search(query)).ShouldBe(expected);
    }

    [Fact]
    public async Task Search_PagesAfterPlot_InMastersOrder()
    {
        int[] order = [.. Enumerable.Range(1, IPlotApiViewService.PageSize + 2).Reverse()];
        foreach (var id in order)
        {
            AddPlot(id);
        }

        var first = await CreateService().SearchPlots(ProjectId);
        first.TotalCount.ShouldBe(order.Length);
        first.HasMore.ShouldBeTrue();
        first.Plots.Select(plot => plot.PlotFolderId).ShouldBe(order.Take(IPlotApiViewService.PageSize));

        var second = await CreateService().SearchPlots(ProjectId, after: PlotId(first.Plots[^1].PlotFolderId));
        second.TotalCount.ShouldBe(order.Length);
        second.HasMore.ShouldBeFalse();
        second.Plots.Select(plot => plot.PlotFolderId).ShouldBe([2, 1]);
    }

    /// <summary>Сюжет, на котором остановились, могли удалить между двумя вызовами.</summary>
    [Fact]
    public async Task Search_AfterDeletedPlot_Continues()
    {
        AddPlot(1);
        AddPlot(2, isActive: false);
        AddPlot(3);

        (await CreateService().SearchPlots(ProjectId, after: PlotId(2))).Plots.ShouldHaveSingleItem().PlotFolderId.ShouldBe(3);
        _ = await Should.ThrowAsync<JoinRpgEntityNotFoundException>(() => CreateService().SearchPlots(ProjectId, after: PlotId(777)));
    }

    [Fact]
    public async Task Search_TruncatesLongSummary()
    {
        AddPlot(1, summary: new string('а', IPlotApiViewService.ListSummaryLength));
        AddPlot(2, summary: new string('а', IPlotApiViewService.ListSummaryLength + 1));

        var plots = (await CreateService().SearchPlots(ProjectId)).Plots;

        plots[0].SummaryTruncated.ShouldBeFalse();
        plots[1].SummaryTruncated.ShouldBeTrue();
        plots[1].Summary.ShouldNotBeNull().Length.ShouldBe(IPlotApiViewService.ListSummaryLength);
    }

    /// <summary>Обрезанный %персонаж123 указывал бы на персонажа 12.</summary>
    [Fact]
    public async Task Search_TruncatedSummary_DoesNotCutDirective()
    {
        var start = new string('а', IPlotApiViewService.ListSummaryLength - 12);
        AddPlot(1, summary: $"{start} %персонаж123 и другие");

        (await CreateService().SearchPlots(ProjectId)).Plots[0].Summary.ShouldBe(start);
    }

    [Fact]
    public async Task ForCharacter_FindsDirectAndGroupElements()
    {
        var group = mock.CreateCharacterGroup();
        var character = mock.CreateCharacter("Герой");
        MockedProject.AddCharToGroup(character, group);
        mock.ReInitProjectInfo();
        var id = character.GetId();
        AddPlot(1);
        AddPlot(2);
        AddPlot(3, isActive: false);
        repository.Texts.AddRange([
            Element(1, plotId: 2, characters: [id], groups: [group.GetId()], published: 1),
            Element(2, plotId: 2, groups: [group.GetId()]),
            Element(3, plotId: 2, groups: [mock.ProjectInfo.GroupTree.RootGroupId]),
            Element(4, plotId: 1, characters: [new CharacterIdentification(ProjectId, 99999)])]);

        var result = await CreateService().GetPlotsForTarget(id);

        result.TotalCount.ShouldBe(1);
        var plot = result.Plots.ShouldHaveSingleItem();
        plot.PlotFolderId.ShouldBe(2);
        plot.TargetedElements.Select(element => (element.PlotElementId, element.Relation)).ShouldBe([
            (1, PlotTargetRelationEnum.Direct),
            (2, PlotTargetRelationEnum.ViaGroup),
            (3, PlotTargetRelationEnum.ViaGroup)]);
        plot.TargetedElements.ShouldAllBe(element => element.LastVersion == 3);
        plot.TargetedElements.Select(element => element.PublishedVersion).ShouldBe([1, null, null]);
    }

    /// <summary>Вводные надгрупп есть у всех персонажей группы, а вводные подгрупп — только у части.</summary>
    [Fact]
    public async Task ForGroup_IncludesParentGroups_ButNotChildren()
    {
        var root = mock.ProjectInfo.GroupTree.RootGroupId;
        var middle = mock.CreateCharacterGroup();
        middle.ParentCharacterGroupIds = [root.CharacterGroupId];
        var child = mock.CreateCharacterGroup();
        child.ParentCharacterGroupIds = [middle.CharacterGroupId];
        mock.ReInitProjectInfo();
        AddPlot(1);
        repository.Texts.AddRange([
            Element(1, groups: [root]),
            Element(2, groups: [middle.GetId()]),
            Element(3, groups: [child.GetId()])]);

        var plot = (await CreateService().GetPlotsForTarget(middle.GetId())).Plots.ShouldHaveSingleItem();

        plot.TargetedElements.Select(element => (element.PlotElementId, element.Relation)).ShouldBe([
            (1, PlotTargetRelationEnum.ViaGroup),
            (2, PlotTargetRelationEnum.Direct)]);
    }

    [Fact]
    public async Task ForTarget_PagesAfterPlot()
    {
        var root = mock.ProjectInfo.GroupTree.RootGroupId;
        foreach (var id in Enumerable.Range(1, IPlotApiViewService.PageSize + 1))
        {
            AddPlot(id);
            repository.Texts.Add(Element(id, plotId: id, groups: [root]));
        }

        var first = await CreateService().GetPlotsForTarget(root);
        first.HasMore.ShouldBeTrue();

        var second = await CreateService().GetPlotsForTarget(root, PlotId(first.Plots[^1].PlotFolderId));
        second.HasMore.ShouldBeFalse();
        second.TotalCount.ShouldBe(IPlotApiViewService.PageSize + 1);
        second.Plots.ShouldHaveSingleItem().PlotFolderId.ShouldBe(IPlotApiViewService.PageSize + 1);
    }

    /// <summary>Место отвязанного сюжета в списке неизвестно: молча начать сначала значило бы повторить страницу.</summary>
    [Fact]
    public async Task ForTarget_AfterUnboundPlot_Throws()
    {
        var root = mock.ProjectInfo.GroupTree.RootGroupId;
        AddPlot(1);
        AddPlot(2);
        repository.Texts.Add(Element(1, plotId: 1, groups: [root]));

        _ = await Should.ThrowAsync<JoinRpgEntityNotFoundException>(() => CreateService().GetPlotsForTarget(root, PlotId(2)));
    }

    [Fact]
    public async Task ForTarget_UnknownCharacterOrGroup_Throws()
    {
        _ = await Should.ThrowAsync<JoinRpgEntityNotFoundException>(
            () => CreateService().GetPlotsForTarget(new CharacterIdentification(ProjectId, 99999)));
        _ = await Should.ThrowAsync<JoinRpgEntityNotFoundException>(
            () => CreateService().GetPlotsForTarget(new CharacterGroupIdentification(ProjectId, 99999)));
    }

    /// <summary>У мастерского текста «опубликовано» значит «готов»: номер версии сказал бы, что его видят игроки.</summary>
    [Fact]
    public async Task MasterOnly_HasNoPublishedVersion()
    {
        repository.Elements.Add(Details(1, published: 2));
        repository.Elements.Add(Details(2, published: 2, isMasterOnly: true));

        var elements = await CreateService().GetPlotElements(
            ProjectId, [new PlotElementRequest { PlotFolderId = 1, PlotElementId = 1 }, new PlotElementRequest { PlotFolderId = 1, PlotElementId = 2 }]);
        elements.Select(element => element.PublishedVersion).ShouldBe([2, null]);
    }

    [Fact]
    public async Task SearchElements_ReturnsFragmentFromTextOrTodo()
    {
        repository.Elements.Add(Details(1, text: "Граф готовит Чёрный заговор", todo: "заговор описать"));
        repository.Elements.Add(Details(2, text: "Бал", todo: "Дописать про заговор", isMasterOnly: true, published: 1));

        var result = await CreateService().SearchPlotElements(ProjectId, "ЗАГОВОР");

        result.TotalCount.ShouldBe(2);
        result.HasMore.ShouldBeFalse();
        result.Elements.Select(element => (element.PlotElementId, element.FragmentPlace, element.Fragment)).ShouldBe([
            (1, PlotFragmentPlaceEnum.Text, "Граф готовит Чёрный заговор"),
            (2, PlotFragmentPlaceEnum.Todo, "Дописать про заговор")]);
        result.Elements[1].PublishedVersion.ShouldBeNull();
        result.Elements[1].TextLength.ShouldBe(3);
    }

    /// <summary>База отбирает подстрокой, поэтому приносит и %персонаж127, и директиву без пробела перед ней.</summary>
    [Fact]
    public async Task SearchElements_ByMention_ChecksExactCharacter()
    {
        var id = mock.CreateCharacter("Герой").GetId();
        repository.Elements.Add(Details(1, text: $"Вас нанял %персонаж{id.CharacterId}7"));
        repository.Elements.Add(Details(2, text: $"Не он: %персонаж{id.CharacterId}7, а %персонаж{id.CharacterId}(граф)"));
        repository.Elements.Add(Details(3, text: $"Пишите: %контакты{id.CharacterId}"));

        var result = await CreateService().SearchPlotElements(ProjectId, mentionedCharacterId: id);

        result.TotalCount.ShouldBe(2);
        result.Elements.Select(element => element.PlotElementId).ShouldBe([2, 3]);
    }

    [Fact]
    public async Task SearchElements_PagesAfterElement()
    {
        foreach (var id in Enumerable.Range(1, IPlotApiViewService.PageSize + 1).Reverse())
        {
            repository.Elements.Add(Details(id));
        }

        var first = await CreateService().SearchPlotElements(ProjectId, "текст");
        first.HasMore.ShouldBeTrue();
        first.Elements.Length.ShouldBe(IPlotApiViewService.PageSize);

        var second = await CreateService().SearchPlotElements(ProjectId, "текст", after: new PlotElementIdentification(ProjectId, 1, first.Elements[^1].PlotElementId));
        second.HasMore.ShouldBeFalse();
        second.TotalCount.ShouldBe(first.TotalCount);
        second.Elements.ShouldHaveSingleItem().PlotElementId.ShouldBe(1);

        _ = await Should.ThrowAsync<JoinRpgEntityNotFoundException>(() => CreateService().SearchPlotElements(ProjectId, "текст", after: new PlotElementIdentification(ProjectId, 1, 777)));
    }

    /// <summary>С обоими условиями вводная подходит под оба, а фрагмент берётся вокруг слова.</summary>
    [Fact]
    public async Task SearchElements_ByWordAndMention_NeedsBoth()
    {
        var id = mock.CreateCharacter("Герой").GetId();
        repository.Elements.Add(Details(1, text: $"Вас нанял %персонаж{id.CharacterId}"));
        repository.Elements.Add(Details(2, text: "Вас нанял граф"));
        repository.Elements.Add(Details(3, text: $"Вас предал %персонаж{id.CharacterId}"));

        (await CreateService().SearchPlotElements(ProjectId, "нанял", id)).Elements
            .ShouldHaveSingleItem().PlotElementId.ShouldBe(1);
    }

    /// <summary>База сравнивает строки по своим правилам: если .NET совпадения не видит, показываем начало текста.</summary>
    [Fact]
    public async Task SearchElements_WhenMatchIsNotVisibleToDotNet_ShowsBeginning()
    {
        repository.Elements.Add(Details(1, text: "Начало текста"));
        repository.FindEverything = true;

        var element = (await CreateService().SearchPlotElements(ProjectId, "другое")).Elements.ShouldHaveSingleItem();

        element.FragmentPlace.ShouldBe(PlotFragmentPlaceEnum.Text);
        element.Fragment.ShouldBe("Начало текста");
    }

    [Fact]
    public async Task SearchElements_LimitsQuery_CountingRepeatedWordsOnce()
    {
        repository.Elements.Add(Details(1));
        var service = CreateService();

        var repeated = string.Join(' ', Enumerable.Repeat("текст ТЕКСТ", 10));
        (await service.SearchPlotElements(ProjectId, repeated)).TotalCount.ShouldBe(1);

        var tooMany = string.Join(' ', Enumerable.Range(1, IPlotApiViewService.MaxQueryWords + 1));
        _ = await Should.ThrowAsync<ArgumentException>(() => service.SearchPlotElements(ProjectId, tooMany));
        _ = await Should.ThrowAsync<ArgumentException>(
            () => service.SearchPlotElements(ProjectId, new string('а', IPlotApiViewService.MaxQueryLength + 1)));
    }

    [Fact]
    public async Task SearchElements_WithoutConditionsOrWithUnknownCharacter_Throws()
    {
        _ = await Should.ThrowAsync<ArgumentException>(() => CreateService().SearchPlotElements(ProjectId, "  "));
        _ = await Should.ThrowAsync<JoinRpgEntityNotFoundException>(
            () => CreateService().SearchPlotElements(ProjectId, mentionedCharacterId: new CharacterIdentification(ProjectId, 99999)));
    }

    [Fact]
    public async Task GetPlots_ReturnsRequestedOrder_WithoutDeleted()
    {
        repository.FolderDetails.Add(Folder(1, Details(1), Details(2, isActive: false)));
        repository.FolderDetails.Add(Folder(2));
        repository.FolderDetails.Add(Folder(3) with { IsActive = false });

        var plots = await CreateService().GetPlots(ProjectId, [2, 777, 3, 1]);

        plots.Select(plot => plot.PlotFolderId).ShouldBe([2, 1]);
        plots.Last().Elements.ShouldHaveSingleItem().PlotElementId.ShouldBe(1);
    }

    [Fact]
    public async Task GetPlotElements_ReturnsRequestedVersionsInOrder()
    {
        repository.Elements.Add(Details(1, version: 0));
        repository.Elements.Add(Details(1, version: 3));
        repository.Elements.Add(Details(2, version: 3));

        var elements = await CreateService().GetPlotElements(ProjectId, [
            new PlotElementRequest { PlotFolderId = 1, PlotElementId = 2 },
            new PlotElementRequest { PlotFolderId = 1, PlotElementId = 1, Version = 0 },
            new PlotElementRequest { PlotFolderId = 1, PlotElementId = 1 },
            new PlotElementRequest { PlotFolderId = 1, PlotElementId = 1 },
            new PlotElementRequest { PlotFolderId = 1, PlotElementId = 1, Version = 9 }]);

        elements.Select(element => (element.PlotElementId, element.Version)).ShouldBe([(2, 3), (1, 0), (1, 3)]);
    }

    /// <summary>Вводную удалённого сюжета можно восстановить отдельно, но читать её всё равно нельзя.</summary>
    [Fact]
    public async Task GetPlotElements_SkipsDeletedElements_AndElementsOfDeletedPlots()
    {
        repository.Elements.Add(Details(1));
        repository.Elements.Add(Details(2, isActive: false));
        repository.Elements.Add(Details(3, folderIsActive: false));

        var elements = await CreateService().GetPlotElements(ProjectId, [
            new PlotElementRequest { PlotFolderId = 1, PlotElementId = 1 },
            new PlotElementRequest { PlotFolderId = 1, PlotElementId = 2 },
            new PlotElementRequest { PlotFolderId = 1, PlotElementId = 3 }]);

        elements.ShouldHaveSingleItem().PlotElementId.ShouldBe(1);
    }

    [Fact]
    public async Task GetPlotElements_MapsAuthorTodoTargetsAndMentions()
    {
        var target = mock.CreateCharacter("Адресат").GetId();
        var mentioned = mock.CreateCharacter("Упомянутый").GetId();
        var special = mock.CreateSpecialGroup();
        mock.ReInitProjectInfo();
        repository.Elements.Add(Details(
            1,
            text: $"Нанял %персонаж{mentioned.CharacterId}, служит %группа{special.CharacterGroupId}, а это %персонаж99999",
            todo: "Доделать",
            target: new TargetsInfo([new CharacterTarget(target, "Адресат")], [new GroupTarget(special.GetId(), "Спецгруппа")]),
            author: new UserInfoHeader(new UserIdentification(5), new UserDisplayName("Ник", "Иван Тайный"), null)));

        var element = (await CreateService().GetPlotElements(ProjectId, [new PlotElementRequest { PlotFolderId = 1, PlotElementId = 1 }])).ShouldHaveSingleItem();

        element.Todo.ShouldBe("Доделать");
        element.TargetCharacters.ShouldHaveSingleItem().CharacterName.ShouldBe("Адресат");
        // Спецгруппы тоже адресаты: ApiInfoBuilder.ToGroupHeaders их бы спрятал.
        element.TargetGroups.ShouldHaveSingleItem().CharacterGroupName.ShouldBe("Спецгруппа");
        var author = element.ModifiedBy.ShouldNotBeNull();
        author.UserId.ShouldBe(5);
        author.DisplayName.ShouldBe("Ник");
        var mentions = element.Mentions.ShouldNotBeNull();
        mentions.Characters.ShouldHaveSingleItem().CharacterName.ShouldBe("Упомянутый");
        mentions.Groups.ShouldHaveSingleItem().CharacterGroupId.ShouldBe(special.CharacterGroupId);
    }

    [Fact]
    public async Task EmptyValues_AreNull()
    {
        repository.Elements.Add(Details(1, text: " ", todo: ""));

        var element = (await CreateService().GetPlotElements(ProjectId, [new PlotElementRequest { PlotFolderId = 1, PlotElementId = 1 }])).ShouldHaveSingleItem();

        element.Text.ShouldBeNull();
        element.Todo.ShouldBeNull();
        element.ModifiedBy.ShouldBeNull();
        element.Mentions.ShouldBeNull();
    }

    private PlotFolderDetailsDto Folder(int id, params PlotElementDetailsDto[] elements)
        => new(new PlotFolderIdentification(ProjectId, id), "Сюжет", "", null, IsActive: true, [], elements);

    private PlotElementDetailsDto Details(
        int id,
        int version = 3,
        string text = "Текст",
        string todo = "",
        int? published = null,
        bool isMasterOnly = false,
        bool isActive = true,
        bool folderIsActive = true,
        TargetsInfo? target = null,
        UserInfoHeader? author = null)
        => new(
            new PlotElementIdentification(ProjectId, 1, id),
            PlotElementType.RegularPlot,
            isMasterOnly,
            isActive,
            IsCompleted: false,
            published,
            target ?? new TargetsInfo([], []),
            "Сюжет",
            folderIsActive,
            new PlotElementVersionDto(version, new MarkdownString(text), todo, new DateTime(2026, 1, 1), author),
            LastVersionNumber: 3,
            todo,
            PrevVersionModifiedAt: null,
            NextVersionModifiedAt: null,
            RolesListId: null);
}
