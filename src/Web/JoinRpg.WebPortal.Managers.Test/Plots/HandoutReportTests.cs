using JoinRpg.Data.Interfaces;
using JoinRpg.DataModel;
using JoinRpg.DataModel.Mocks;
using JoinRpg.Domain;
using JoinRpg.DomainTypes;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.WebPortal.Managers.Plots;

namespace JoinRpg.WebPortal.Managers.Test.Plots;

/// <summary>
/// Отчёт по раздаткам: строки идут в порядке сюжетов (папки — в заданном мастерами порядке, внутри
/// папки — её элементы), а не в порядке, в котором раздатки встретились при обходе персонажей.
/// </summary>
public class HandoutReportTests
{
    private readonly MockedProject mock = new();

    [Fact]
    public async Task HandoutReport_RowsFollowPlotOrder_NotCharacterTraversalOrder()
    {
        var firstCharacter = mock.Character;
        var secondCharacter = mock.CreateCharacter("Второй персонаж");
        mock.ReInitProjectInfo();

        // Репозиторий отдаёт раздатки в порядке сюжетов: сначала папка 20, потом папка 10,
        // внутри папки 20 — элемент 105, затем 103. Ни по id папок, ни по id элементов это не возрастание.
        var inFolder20First = Handout(folderId: 20, elementId: 105, "Письмо", secondCharacter);
        var inFolder20Second = Handout(folderId: 20, elementId: 103, "Карта", firstCharacter, secondCharacter);
        var inFolder10 = Handout(folderId: 10, elementId: 200, "Амулет", firstCharacter);

        var service = CreateService([inFolder20First, inFolder20Second, inFolder10]);

        var report = await service.GetHandoutReport(mock.ProjectInfo.ProjectId, PlotVersionFilter.LatestVersion);

        report.Handouts.Select(x => x.Text).ShouldBe(["Письмо", "Карта", "Амулет"]);
        report.Handouts.Select(x => x.Count).ShouldBe([1, 2, 1]);
    }

    private CharacterPlotViewService CreateService(IReadOnlyCollection<PlotTextDto> handouts)
    {
        var repository = new FakePlotRepository();
        repository.Texts.AddRange(handouts);
        return new(new FakeCharacterInfoRepository(mock), repository, new FakeCurrentUserAccessor(mock.Master.UserId));
    }

    private PlotTextDto Handout(int folderId, int elementId, string text, params Character[] targets)
        => new()
        {
            Id = new PlotVersionIdentification(mock.ProjectInfo.ProjectId, folderId, elementId, 1),
            Content = new MarkdownDbValue(text),
            TodoField = "",
            Latest = true,
            Published = true,
            HasPublished = true,
            PublishedVersion = 1,
            Completed = true,
            IsActive = true,
            ElementType = PlotElementType.Handout,
            RolesListId = null,
            Target = new TargetsInfo([.. targets.Select(c => new CharacterTarget(c.GetId(), c.CharacterName))], []),
        };
}
