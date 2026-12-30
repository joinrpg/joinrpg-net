using JoinRpg.Data.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.DomainTypes.ProjectMetadata;
using JoinRpg.Services.Interfaces;

namespace JoinRpg.Services.Impl.Test;

/// <summary>
/// Правка вводных и сюжетов. Текст вводной обязателен, как и при создании, — кроме вводной-сетки (ADR029).
/// У сюжета правятся только переданные поля.
/// </summary>
public class PlotServiceImplTest
{
    private const string OldText = "Старый текст";

    private static readonly DateTime OldDate = new(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    private readonly MockedProject mock = new();
    private readonly List<PlotFolder> folders = [];
    private readonly List<ProjectItemTag> tags = [];
    private readonly FakePlotRepository plots = new();
    private readonly FakeUnitOfWork unitOfWork;
    private readonly PlotServiceImpl service;

    public PlotServiceImplTest()
    {
        unitOfWork = new FakeUnitOfWork(mock) { Plots = plots };
        unitOfWork.UseDbSet(mock.PlotElements);
        unitOfWork.UseDbSet(folders);
        unitOfWork.UseDbSet(tags);
        service = CreateService(mock.Master.UserId);
    }

    private PlotServiceImpl CreateService(int userId) => new(
        unitOfWork,
        massProjectEmailService: null!,
        new FakeCurrentUserAccessor(userId),
        new FakeProjectMetadataRepository(mock));

    private PlotServiceImpl CreateServiceWithoutPlotPermission()
    {
        var master = mock.CreateMaster("Без сюжетов");
        mock.Project.ProjectAcls.Single(acl => acl.UserId == master.UserId).CanManagePlots = false;
        mock.ReInitProjectInfo();
        return CreateService(master.UserId);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData(" \r\n\t ")]
    public async Task EmptyText_Refused(string? text)
    {
        var element = CreateElement(PlotElementType.RegularPlot, OldText);

        (await Should.ThrowAsync<FieldRequiredException>(() => service.EditPlotElementText(element.GetId(), text!, "")))
            .FieldName.ShouldBe("Текст");
        _ = await Should.ThrowAsync<FieldRequiredException>(
            () => service.EditPlotElement(element.GetId(), text!, "", targetGroups: [], targetChars: [], isMasterOnly: false));

        element.Texts.ShouldHaveSingleItem().Content.Contents.ShouldBe(OldText);
        element.IsCompleted.ShouldBeTrue();
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("Текст у сетки игнорируется")]
    public async Task RoleGrid_TextStaysEmpty(string? text)
    {
        var element = CreateElement(PlotElementType.RoleGrid, "");

        await service.EditPlotElementText(element.GetId(), text!, "");

        element.Texts.ShouldHaveSingleItem().Content.Contents.ShouldBe("");
        element.IsCompleted.ShouldBeTrue();
        unitOfWork.SaveChangesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task ChangedText_SavedTrimmedAsNewVersion()
    {
        var element = CreateElement(PlotElementType.RegularPlot, OldText);

        await service.EditPlotElementText(element.GetId(), "  Новый текст\r\n", "");

        element.Texts.Count.ShouldBe(2);
        element.Texts.Single(t => t.Version == 1).Content.Contents.ShouldBe("Новый текст");
        element.IsCompleted.ShouldBeFalse();
    }

    /// <summary>Тексты, сохранённые до обрезки пробелов, от сохранения без изменений новой версии не получают.</summary>
    [Fact]
    public async Task OnlyOuterWhitespaceDiffers_NoNewVersion()
    {
        var element = CreateElement(PlotElementType.RegularPlot, OldText + "\r\n");

        await service.EditPlotElementText(element.GetId(), OldText + "\r\n", "");

        _ = element.Texts.ShouldHaveSingleItem();
        element.IsCompleted.ShouldBeTrue();
    }

    /// <summary>Пустое TODO приходит из формы как null, а в базе может лежать пустая строка.</summary>
    [Fact]
    public async Task EmptyTodoAsNull_NoNewVersion()
    {
        var element = CreateElement(PlotElementType.RegularPlot, OldText);

        await service.EditPlotElementText(element.GetId(), OldText, null!);

        _ = element.Texts.ShouldHaveSingleItem();
        element.IsCompleted.ShouldBeTrue();
    }

    /// <summary>Группа другого проекта: её id пришёл с клиента, а репозиторий ищет группу в проекте из самого id.</summary>
    [Fact]
    public async Task GroupOfOtherProject_Refused()
    {
        var element = CreateElement(PlotElementType.RegularPlot, OldText);
        var foreignGroup = new CharacterGroupIdentification(new ProjectIdentification(element.ProjectId + 1), 5);

        (await Should.ThrowAsync<CharacterGroupsNotFoundException>(
            () => service.EditPlotElement(element.GetId(), OldText, "", targetGroups: [foreignGroup], targetChars: [], isMasterOnly: false)))
            .GroupIds.ShouldBe([foreignGroup]);

        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>Привязку опубликованной вводной игроки видят сразу, поэтому менять её может только редактор сюжетов.</summary>
    [Fact]
    public async Task PublishedElement_MasterWithoutPlotPermission_OnlyTextAllowed()
    {
        var element = CreateElement(PlotElementType.RegularPlot, OldText);
        var restricted = CreateServiceWithoutPlotPermission();

        _ = await Should.ThrowAsync<JoinValidationException>(() => restricted.EditPlotElement(
            element.GetId(), "Новый текст", "", targetGroups: [], targetChars: [mock.Character.GetId()], isMasterOnly: false));

        _ = element.Texts.ShouldHaveSingleItem();
        element.TargetCharacters.ShouldBeEmpty();
        unitOfWork.SaveChangesCallCount.ShouldBe(0);

        await restricted.EditPlotElementText(element.GetId(), "Новый текст", "");

        element.LastVersion().Content.Contents.ShouldBe("Новый текст");
        element.Published.ShouldBe(0);
    }

    /// <summary>Сетку и признак мастерского текста после публикации («готов» — у мастерского) тоже меняет только редактор.</summary>
    [Theory]
    [InlineData(PlotElementType.RoleGrid, false, "Вводная уже опубликована")]
    [InlineData(PlotElementType.RegularPlot, true, "Текст уже отмечен готовым")]
    public async Task PublishedGridAndReadyMasterText_FullEditRefused(PlotElementType type, bool isMasterOnly, string expected)
    {
        var element = CreateElement(type, OldText);
        element.IsMasterOnly = isMasterOnly;

        (await Should.ThrowAsync<JoinValidationException>(() => CreateServiceWithoutPlotPermission().EditPlotElement(
            element.GetId(), OldText, "", targetGroups: [], targetChars: [], isMasterOnly: false)))
            .Message.ShouldStartWith(expected);

        element.IsMasterOnly.ShouldBe(isMasterOnly);
        element.Published.ShouldBe(0);
    }

    /// <summary>Сохранение восстанавливает удалённую вводную; опубликованную игроки сразу увидели бы снова.</summary>
    [Fact]
    public async Task DeletedElement_PublishedOneRestoredOnlyByPlotEditor()
    {
        var element = CreateElement(PlotElementType.RegularPlot, OldText);
        element.IsActive = false;
        var restricted = CreateServiceWithoutPlotPermission();

        _ = await Should.ThrowAsync<JoinValidationException>(() => restricted.EditPlotElementText(element.GetId(), "Новый текст", ""));
        element.IsActive.ShouldBeFalse();
        _ = element.Texts.ShouldHaveSingleItem();

        element.Published = null;
        await restricted.EditPlotElementText(element.GetId(), "Новый текст", "");
        element.IsActive.ShouldBeTrue();
    }

    [Fact]
    public async Task UpdateFolder_ChangesOnlyPassedField()
    {
        var folder = CreateFolder();
        var id = folder.GetId();

        await service.UpdatePlotFolder(id, new PlotFolderChanges { Title = " Новое название " });
        ShouldBe(folder, "Новое название", "Краткое содержание", "Дописать", "интрига", "двор");

        await service.UpdatePlotFolder(id, new PlotFolderChanges { Summary = " Новое содержание\r\n" });
        ShouldBe(folder, "Новое название", "Новое содержание", "Дописать", "интрига", "двор");

        await service.UpdatePlotFolder(id, new PlotFolderChanges { Todo = "Проверить" });
        ShouldBe(folder, "Новое название", "Новое содержание", "Проверить", "интрига", "двор");

        await service.UpdatePlotFolder(id, new PlotFolderChanges { Tags = ["бал"] });
        ShouldBe(folder, "Новое название", "Новое содержание", "Проверить", "бал");

        unitOfWork.SaveChangesCallCount.ShouldBe(4);
        folder.ModifiedDateTime.ShouldBeGreaterThan(OldDate);
    }

    [Theory]
    [InlineData("")]
    [InlineData(" \n ")]
    public async Task UpdateFolder_EmptyValuesClear(string empty)
    {
        var folder = CreateFolder();

        await service.UpdatePlotFolder(folder.GetId(), new PlotFolderChanges { Summary = empty, Todo = empty, Tags = [] });

        ShouldBe(folder, "Сюжет", null, "");
        folder.ModifiedDateTime.ShouldBeGreaterThan(OldDate);
    }

    /// <summary>Тег, который уже есть у сюжета или в базе, берётся готовым: имя тега в базе уникально.</summary>
    [Fact]
    public async Task UpdateFolder_ReplacesTags_ReusingExisting()
    {
        var folder = CreateFolder();
        var own = folder.PlotTags.Single(tag => tag.TagName == "двор");
        var shared = new ProjectItemTag { ProjectItemTagId = 3, TagName = "бал_2" };
        tags.Add(shared);

        await service.UpdatePlotFolder(folder.GetId(), new PlotFolderChanges { Tags = ["#Двор", "БАЛ_2", " #бал_2 ", "новый", "двор"] });

        folder.PlotTags.Select(tag => tag.TagName).ShouldBe(["двор", "бал_2", "новый"], ignoreOrder: true);
        folder.PlotTags.ShouldContain(own);
        folder.PlotTags.ShouldContain(shared);
    }

    [Theory]
    [InlineData("два слова")]
    [InlineData("a-b")]
    [InlineData("a#b")]
    [InlineData("a#a")]
    [InlineData("##a")]
    [InlineData("#")]
    [InlineData("")]
    [InlineData(null)]
    public async Task UpdateFolder_InvalidTag_Refused(string? tag)
    {
        var folder = CreateFolder();

        (await Should.ThrowAsync<JoinValidationException>(
            () => service.UpdatePlotFolder(folder.GetId(), new PlotFolderChanges { Title = "Новое", Tags = ["хороший", tag!] })))
            .Message.ShouldContain($"«{tag}»");

        ShouldBeUntouched(folder);
    }

    [Fact]
    public async Task UpdateFolder_TagLengthIsLimited()
    {
        var folder = CreateFolder();
        var longest = new string('я', PlotTagNormalizer.MaxTagLength);

        _ = await Should.ThrowAsync<JoinValidationException>(
            () => service.UpdatePlotFolder(folder.GetId(), new PlotFolderChanges { Tags = [longest + "я"] }));
        ShouldBeUntouched(folder);

        await service.UpdatePlotFolder(folder.GetId(), new PlotFolderChanges { Tags = ["#" + longest] });
        folder.PlotTags.ShouldHaveSingleItem().TagName.ShouldBe(longest);
    }

    [Fact]
    public async Task UpdateFolder_BadTitleOrNoChanges_Refused()
    {
        var folder = CreateFolder();
        var id = folder.GetId();

        _ = await Should.ThrowAsync<FieldRequiredException>(() => service.UpdatePlotFolder(id, new PlotFolderChanges { Title = "" }));
        _ = await Should.ThrowAsync<FieldRequiredException>(() => service.UpdatePlotFolder(id, new PlotFolderChanges { Title = " \t", Todo = "Новое" }));
        _ = await Should.ThrowAsync<JoinValidationException>(() => service.UpdatePlotFolder(id, new PlotFolderChanges()));

        ShouldBeUntouched(folder);
    }

    /// <summary>
    /// Решётка могла остаться в названии после разбора формы: одиночная, перед словом с ударением (U+0301) или после
    /// опечатки «##бал,двор». Такой сюжет должен сохраняться и восстанавливаться.
    /// </summary>
    [Theory]
    [InlineData("Дело № # 5")]
    [InlineData("Интриги #за\u0301мок")]
    [InlineData("Интриги #двор")]
    public async Task UpdateFolder_TitleWithHash_Allowed(string title)
    {
        var folder = CreateFolder();

        await service.UpdatePlotFolder(folder.GetId(), new PlotFolderChanges { Title = title });

        folder.MasterTitle.ShouldBe(title);
    }

    [Fact]
    public async Task UpdateFolder_WithoutPermissionOrInArchive_Refused()
    {
        var folder = CreateFolder();
        var changes = new PlotFolderChanges { Title = "Новое" };

        _ = await Should.ThrowAsync<NoAccessToProjectException>(() => CreateServiceWithoutPlotPermission().UpdatePlotFolder(folder.GetId(), changes));
        _ = await Should.ThrowAsync<NoAccessToProjectException>(() => CreateService(mock.Player.UserId).UpdatePlotFolder(folder.GetId(), changes));

        mock.Project.Active = false;
        mock.Project.IsAcceptingClaims = false;
        mock.ReInitProjectInfo();
        _ = await Should.ThrowAsync<ProjectDeactivatedException>(() => service.UpdatePlotFolder(folder.GetId(), changes));

        ShouldBeUntouched(folder);
    }

    /// <summary>Восстановление — тоже изменение, даже если поля прежние или не переданы.</summary>
    [Theory]
    [InlineData(null)]
    [InlineData("Сюжет")]
    public async Task UpdateFolder_RestoreDeleted_Restores(string? title)
    {
        var folder = CreateFolder();
        folder.IsActive = false;

        await service.UpdatePlotFolder(folder.GetId(), new PlotFolderChanges { Title = title, RestoreDeleted = true });

        folder.IsActive.ShouldBeTrue();
        folder.ModifiedDateTime.ShouldBeGreaterThan(OldDate);
        unitOfWork.SaveChangesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task UpdateFolder_RestoreDeleted_ForActiveFolder_ChangesNothing()
    {
        var folder = CreateFolder();

        await service.UpdatePlotFolder(folder.GetId(), new PlotFolderChanges { Title = "Сюжет", RestoreDeleted = true });

        ShouldBeUntouched(folder);
    }

    /// <summary>Без явной просьбы удалённый сюжет не восстанавливается.</summary>
    [Fact]
    public async Task UpdateFolder_DeletedOrUnknown_NotFound()
    {
        var folder = CreateFolder();
        folder.IsActive = false;
        var changes = new PlotFolderChanges { Title = "Новое" };

        _ = await Should.ThrowAsync<JoinRpgEntityNotFoundException>(() => service.UpdatePlotFolder(folder.GetId(), changes));
        _ = await Should.ThrowAsync<JoinRpgEntityNotFoundException>(
            () => service.UpdatePlotFolder(new PlotFolderIdentification(folder.ProjectId, 777), changes));

        folder.IsActive.ShouldBeFalse();
        ShouldBeUntouched(folder);
    }

    [Fact]
    public async Task UpdateFolder_SameValues_KeepDate()
    {
        var folder = CreateFolder();
        var id = folder.GetId();

        await service.UpdatePlotFolder(id, new PlotFolderChanges
        {
            Title = "Сюжет",
            Summary = "Краткое содержание\n",
            Todo = "Дописать",
            Tags = ["#двор", "Интрига"],
        });
        ShouldBeUntouched(folder);

        // Пустое TODO в базе может быть и null, и "".
        folder.TodoField = null!;
        folder.MasterSummary = new MarkdownDbValue("");
        await service.UpdatePlotFolder(id, new PlotFolderChanges { Summary = "", Todo = "" });
        folder.ModifiedDateTime.ShouldBe(OldDate);
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    /// <summary>Перестановка вводных персонажа изменённым не помечает.</summary>
    [Fact]
    public async Task ReorderPlotByChar_SavesOrder_WithoutTouchingUpdatedAt()
    {
        var character = CreateCharacterWithPlots();

        var result = await service.ReorderPlotByChar(character.GetId(), ElementId(1), afterId: ElementId(3));

        result.ShouldBe([ElementId(2), ElementId(3), ElementId(1)]);
        character.PlotElementOrderData.ShouldBe("2,3,1");
        character.UpdatedAt.ShouldBe(OldDate);
        unitOfWork.SaveChangesCallCount.ShouldBe(1);
    }

    [Fact]
    public async Task ReorderPlotByChar_WithoutPermissionOrUnknownCharacter_Refused()
    {
        var character = CreateCharacterWithPlots();
        var unknown = new CharacterIdentification(character.ProjectId, 777);

        _ = await Should.ThrowAsync<JoinRpgEntityNotFoundException>(
            () => service.ReorderPlotByChar(unknown, ElementId(1), afterId: ElementId(3)));
        _ = await Should.ThrowAsync<NoAccessToProjectException>(
            () => CreateServiceWithoutPlotPermission().ReorderPlotByChar(character.GetId(), ElementId(1), afterId: ElementId(3)));

        character.PlotElementOrderData.ShouldBeNull();
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    private PlotElementIdentification ElementId(int id) => new(mock.Project.ProjectId, 1, id);

    /// <summary>Персонаж с тремя опубликованными вводными: 1, 2, 3.</summary>
    private Character CreateCharacterWithPlots()
    {
        var character = mock.Character;
        character.UpdatedAt = OldDate;
        plots.Texts.AddRange(Enumerable.Range(1, 3).Select(id => new PlotTextDto
        {
            Id = new PlotVersionIdentification(ElementId(id), 0),
            Content = new MarkdownDbValue(OldText),
            TodoField = "",
            Latest = true,
            Published = true,
            HasPublished = true,
            PublishedVersion = 0,
            Completed = true,
            IsActive = true,
            Target = new TargetsInfo([new CharacterTarget(character.GetId(), character.CharacterName)], []),
            ElementType = PlotElementType.RegularPlot,
            RolesListId = null,
        }));
        return character;
    }

    private static void ShouldBe(PlotFolder folder, string title, string? summary, string todo, params string[] tagNames)
    {
        folder.MasterTitle.ShouldBe(title);
        folder.MasterSummary.Contents.ShouldBe(summary);
        folder.TodoField.ShouldBe(todo);
        folder.PlotTags.Select(tag => tag.TagName).ShouldBe(tagNames, ignoreOrder: true);
    }

    private void ShouldBeUntouched(PlotFolder folder)
    {
        ShouldBe(folder, "Сюжет", "Краткое содержание", "Дописать", "интрига", "двор");
        folder.ModifiedDateTime.ShouldBe(OldDate);
        unitOfWork.SaveChangesCallCount.ShouldBe(0);
    }

    private PlotFolder CreateFolder()
    {
        tags.AddRange([
            new ProjectItemTag { ProjectItemTagId = 1, TagName = "интрига" },
            new ProjectItemTag { ProjectItemTagId = 2, TagName = "двор" }]);
        var folder = new PlotFolder
        {
            PlotFolderId = 1,
            ProjectId = mock.Project.ProjectId,
            MasterTitle = "Сюжет",
            MasterSummary = new MarkdownDbValue("Краткое содержание"),
            TodoField = "Дописать",
            IsActive = true,
            CreatedDateTime = OldDate,
            ModifiedDateTime = OldDate,
            PlotTags = new HashSet<ProjectItemTag>(tags),
        };
        folders.Add(folder);
        return folder;
    }

    private PlotElement CreateElement(PlotElementType elementType, string text)
    {
        var element = mock.CreatePlotElement();
        element.PlotFolderId = 1;
        element.PlotFolder = new PlotFolder { PlotFolderId = 1, ProjectId = mock.Project.ProjectId };
        element.ElementType = elementType;
        element.IsActive = true;
        element.IsCompleted = true;
        element.Published = 0;
        element.Texts.Add(new PlotElementTexts { Content = new MarkdownDbValue(text), TodoField = "", Version = 0 });
        return element;
    }
}
