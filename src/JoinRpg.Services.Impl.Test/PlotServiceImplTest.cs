using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.Services.Impl.Test;

/// <summary>Текст вводной при правке: обязателен, как и при создании, — кроме вводной-сетки (ADR029).</summary>
public class PlotServiceImplTest
{
    private const string OldText = "Старый текст";

    private readonly MockedProject mock = new();
    private readonly FakeUnitOfWork unitOfWork;
    private readonly PlotServiceImpl service;

    public PlotServiceImplTest()
    {
        unitOfWork = new FakeUnitOfWork(mock);
        unitOfWork.UseDbSet(mock.PlotElements);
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
