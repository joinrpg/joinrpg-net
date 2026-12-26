using JoinRpg.Data.Interfaces;
using JoinRpg.DataModel.Mocks;
using JoinRpg.DomainTypes.Plots;
using JoinRpg.WebPortal.Managers.Plots;

namespace JoinRpg.WebPortal.Managers.Test.Plots;

/// <summary>
/// Выборка вводных для страницы персонажа: обычные вводные и вводные-сетки (ADR029) приходят
/// одним запросом, раздатки им не смешиваются.
/// </summary>
public class CharacterPlotViewServiceTests
{
    private readonly MockedProject mock = new();

    [Fact]
    public async Task GetPlotsForCharacter_RequestsRegularPlotAndRoleGrid_PublishedVersion()
    {
        var repository = new FakePlotRepository();

        var service = new CharacterPlotViewService(
            new FakeCharacterInfoRepository(mock), repository, new FakeCurrentUserAccessor(mock.Master.UserId));

        _ = await service.GetPlotsForCharacter(mock.Character.GetId());

        repository.RequestedSpecification.ShouldNotBeNull();
        repository.RequestedSpecification!.ElementTypes
            .ShouldBe([PlotElementType.RegularPlot, PlotElementType.RoleGrid]);
        repository.RequestedSpecification.VersionFilter.ShouldBe(PlotVersionFilter.PublishedVersion);
    }
}
