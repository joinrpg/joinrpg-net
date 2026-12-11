using JoinRpg.Portal.Controllers;

namespace JoinRpg.Portal.Test.UriRouting;

// Проверки самой пробы: она обязана ловить типичные ошибки в ссылках.
public partial class UriLocatorRouteTests
{
    [Fact]
    public async Task ProbeShouldCatchTypoInPath()
    {
        var outcome = await fixture.ProbeAsync(new Uri("/1620/character/999/edti", UriKind.Relative), HttpMethod.Get);

        Should.Throw<ShouldAssertException>(() => outcome.ShouldResolveTo(
            ExpectedEndpoint.ActionOf<CharacterController>(nameof(CharacterController.Edit))))
            .Message.ShouldContain("ни один endpoint не подошёл");
    }

    [Fact]
    public async Task ProbeShouldCatchWrongAction()
    {
        var outcome = await fixture.ProbeAsync(new Uri("/1620/character/999/details", UriKind.Relative), HttpMethod.Get);

        Should.Throw<ShouldAssertException>(() => outcome.ShouldResolveTo(
            ExpectedEndpoint.ActionOf<CharacterController>(nameof(CharacterController.Edit))))
            .Message.ShouldContain("ведёт в JoinRpg.Portal.Controllers.CharacterController.Details");
    }

    [Fact]
    public async Task ProbeShouldCatchWrongHttpMethod()
    {
        var outcome = await fixture.ProbeAsync(new Uri("/1620/forums/createcomment", UriKind.Relative), HttpMethod.Get);

        Should.Throw<ShouldAssertException>(() => outcome.ShouldResolveTo(
            ExpectedEndpoint.ActionOf<ForumController>(nameof(ForumController.CreateComment))))
            .Message.ShouldContain("ни один endpoint не подошёл");
    }

    [Fact]
    public async Task ProbeShouldCatchUnbindableQueryKey()
    {
        var outcome = await fixture.ProbeAsync(new Uri("/1620/plots/edit?PlotFolder=2", UriKind.Relative), HttpMethod.Get);

        Should.Throw<ShouldAssertException>(() => outcome.ShouldResolveTo(
            ExpectedEndpoint.ActionOf<PlotController>(nameof(PlotController.Edit))))
            .Message.ShouldContain("не связывает параметры query PlotFolder");
    }

    [Fact]
    public async Task ProbeShouldCatchWrongValue()
    {
        var outcome = await fixture.ProbeAsync(new Uri("/1620/character/998/edit", UriKind.Relative), HttpMethod.Get);

        Should.Throw<ShouldAssertException>(() => outcome.ShouldResolveTo(
            ExpectedEndpoint.ActionOf<CharacterController>(nameof(CharacterController.Edit)),
            new { projectId = 1620, characterId = 999 }))
            .Message.ShouldContain("characterId = 998, ожидалось 999");
    }

    // Action получит значение из пути, а не из query — тест не должен смотреть на query.
    [Fact]
    public async Task ProbeShouldCatchValueBothInPathAndQuery()
    {
        var outcome = await fixture.ProbeAsync(new Uri("/1620/character/998/edit?characterId=999", UriKind.Relative), HttpMethod.Get);

        Should.Throw<ShouldAssertException>(() => outcome.ShouldResolveTo(
            ExpectedEndpoint.ActionOf<CharacterController>(nameof(CharacterController.Edit)),
            new { projectId = 1620, characterId = 999 }))
            .Message.ShouldContain("characterId задан и в пути, и в query");
    }

    [Fact]
    public async Task ProbeShouldCatchUnexpectedValue()
    {
        var outcome = await fixture.ProbeAsync(new Uri("/1620/character/create?charactergroupid=5", UriKind.Relative), HttpMethod.Get);

        Should.Throw<ShouldAssertException>(() => outcome.ShouldResolveTo(
            ExpectedEndpoint.ActionOf<CharacterController>(nameof(CharacterController.Create)),
            new { projectId = 1620, charactergroupid = (int?)null }))
            .Message.ShouldContain("charactergroupid = 5, значения быть не должно");
    }

    [Theory]
    [InlineData("/1620/project/settings#settings-field")]
    [InlineData("/1620/project/settings")]
    [InlineData("https://localhost/1620/project/settings#Settings-fields")]
    public void FragmentCheckShouldCatchWrongFragment(string uri)
    {
        var kind = uri.StartsWith('/') ? UriKind.Relative : UriKind.Absolute;

        Should.Throw<ShouldAssertException>(() => new Uri(uri, kind).ShouldHaveFragment("#settings-fields"))
            .Message.ShouldContain("ожидался «#settings-fields»");
    }
}
