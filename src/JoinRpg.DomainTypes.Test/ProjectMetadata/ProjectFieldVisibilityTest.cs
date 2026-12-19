using JoinRpg.DomainTypes.ProjectMetadata;

namespace JoinRpg.DomainTypes.Test.ProjectMetadata;

public class ProjectFieldVisibilityTest
{
    [Theory]
    [InlineData(true, true, ProjectFieldVisibility.Public)]
    [InlineData(false, true, ProjectFieldVisibility.PlayerAndMaster)]
    [InlineData(false, false, ProjectFieldVisibility.MasterOnly)]
    public void FromFlags_RoundTrips(bool isPublic, bool canPlayerView, ProjectFieldVisibility expected)
    {
        var visibility = ProjectFieldVisibilityExtensions.FromFlags(isPublic, canPlayerView);

        visibility.ShouldBe(expected);
        visibility.IsPublic().ShouldBe(isPublic);
        visibility.CanPlayerView().ShouldBe(canPlayerView);
    }

    [Fact]
    public void FromFlags_PublicHiddenFromPlayer_Throws()
        => Should.Throw<ArgumentException>(() => ProjectFieldVisibilityExtensions.FromFlags(isPublic: true, canPlayerView: false));
}
