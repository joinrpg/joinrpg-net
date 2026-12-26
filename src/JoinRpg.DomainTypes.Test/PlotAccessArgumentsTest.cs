using JoinRpg.DomainTypes.Plots;
using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.DomainTypes.Test;

/// <summary>
/// Публикация вводной игрокам и публикация сюжета всей игры — независимые оси, см. docs/plot-visibility.md.
/// </summary>
public class PlotAccessArgumentsTest
{
    private static PlotAccessArguments Access(bool master, bool gamePlotPublished)
        => new(master ? [Permission.None] : [], gamePlotPublished, ProjectLifecycleStatus.Archived);

    [Theory]
    // Сюжет игры не опубликован: публикация вводной игрокам посторонним не открывает ничего.
    [InlineData(false, false, false, false)]
    [InlineData(false, false, true, false)]
    [InlineData(false, true, false, false)]
    [InlineData(false, true, true, false)]
    // Опубликован: мастерский текст виден независимо от публикации игрокам, обычная вводная — нет.
    [InlineData(true, true, false, true)]
    [InlineData(true, true, true, true)]
    [InlineData(true, false, true, true)]
    [InlineData(true, false, false, false)]
    public void StrangerViewsElement(bool gamePlotPublished, bool isMasterOnly, bool publishedToPlayers, bool expected)
    {
        var access = Access(master: false, gamePlotPublished);

        access.CanViewElement(isActive: true, isMasterOnly, publishedToPlayers).ShouldBe(expected);
        access.CanViewElement(isActive: false, isMasterOnly, publishedToPlayers).ShouldBeFalse();
    }

    [Theory]
    [InlineData(false, true, false)]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    public void StrangerViewsFolder(bool gamePlotPublished, bool isActive, bool expected)
        => Access(master: false, gamePlotPublished).CanViewFolder(isActive).ShouldBe(expected);

    [Fact]
    public void MasterViewsEverything()
    {
        var access = Access(master: true, gamePlotPublished: false);

        access.CanViewFolder(isActive: false).ShouldBeTrue();
        access.CanViewElement(isActive: false, isMasterOnly: false, isLastVersionPublished: false).ShouldBeTrue();
    }
}
