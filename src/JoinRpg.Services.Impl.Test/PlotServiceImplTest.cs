using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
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
        service = new PlotServiceImpl(
            unitOfWork,
            massProjectEmailService: null!,
            new FakeCurrentUserAccessor(mock.Master.UserId),
            new FakeProjectMetadataRepository(mock));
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
