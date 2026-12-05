using JoinRpg.DataModel.Mocks;
using JoinRpg.DataModel.Mocks.Fakes;
using JoinRpg.DomainTypes;
using JoinRpg.Markdown;
using JoinRpg.Web.Models.Helpers;

namespace JoinRpg.WebPortal.Models.Test;

public class RendererIntegratedTest
{
    private static async Task<ILinkRenderer> LoadRenderer(MockedProject projectMock, MarkdownString text)
    {
        var factory = new JoinrpgMarkdownLinkRendererFactory(
            new FakeCharacterInfoRepository(projectMock),
            new FakeProjectMetadataRepository(projectMock));
        return await factory.Load(new ProjectIdentification(projectMock.Project.ProjectId), [text]);
    }

    private static async Task<string> RenderHtml(MockedProject projectMock, string contents)
    {
        var text = new MarkdownString(contents);
        return text.ToHtmlString(await LoadRenderer(projectMock, text)).Value;
    }

    private static async Task<string> RenderText(MockedProject projectMock, string contents)
    {
        var text = new MarkdownString(contents);
        return text.ToPlainTextWithoutHtmlEscape(await LoadRenderer(projectMock, text));
    }

    [Fact]
    public async Task RenderCharacterHtml()
    {
        var projectMock = new MockedProject();
        var ch = projectMock.CreateCharacter("Элендил");

        (await RenderHtml(projectMock, $"%персонаж{ch.CharacterId}"))
            .ShouldBe("<p><a href=\"/0/character/2\" target=\"_blank\" rel=\"nofollow\">Элендил</a></p>");
    }

    [Fact]
    public async Task RenderCharacterText()
    {
        var projectMock = new MockedProject();
        var ch = projectMock.CreateCharacter("Элендил");

        (await RenderText(projectMock, $"%персонаж{ch.CharacterId}"))
            .ShouldBe("Элендил");
    }

    [Fact]
    public async Task RenderCharacterHtmlWithExtra()
    {
        var projectMock = new MockedProject();
        var ch = projectMock.CreateCharacter("Элендил");

        (await RenderHtml(projectMock, $"%персонаж{ch.CharacterId}(принца Элендила)"))
            .ShouldBe("<p><a href=\"/0/character/2\" target=\"_blank\" rel=\"nofollow\">принца Элендила</a></p>");
    }

    [Fact]
    public async Task RenderCharacterTextWithExtra()
    {
        var projectMock = new MockedProject();
        var ch = projectMock.CreateCharacter("Элендил");

        (await RenderText(projectMock, $"%персонаж{ch.CharacterId}(принца Элендила)"))
            .ShouldBe("принца Элендила");
    }

    [Fact]
    public async Task RenderDeletedCharacter()
    {
        var projectMock = new MockedProject();
        var ch = projectMock.CreateCharacter("Элендил");
        ch.IsActive = false;

        (await RenderText(projectMock, $"%персонаж{ch.CharacterId}"))
            .ShouldBe("Элендил");
    }

    [Fact]
    public async Task RenderUnknownCharacter()
    {
        var projectMock = new MockedProject();

        (await RenderText(projectMock, "%персонаж999"))
            .ShouldBe("%персонаж999");
    }

    [Fact]
    public async Task RenderGroupHtml()
    {
        var projectMock = new MockedProject();

        (await RenderHtml(projectMock, $"%группа{projectMock.Group.CharacterGroupId}"))
            .ShouldBe("<p><a href=\"/0/roles/2/details\" target=\"_blank\" rel=\"nofollow\">test_2</a></p>");
    }

    [Fact]
    public async Task RenderContactsOfApprovedPlayer()
    {
        var projectMock = new MockedProject();
        var ch = projectMock.CreateCharacter("Элендил");
        _ = projectMock.CreateApprovedClaim(ch, projectMock.Player);

        (await RenderText(projectMock, $"%контакты{ch.CharacterId}"))
            .ShouldBe("Элендил (Player (Email: <a href=\"mailto:player@example.com\">player@example.com</a>)");
    }

    [Fact]
    public async Task RenderContactsWithoutPlayer()
    {
        var projectMock = new MockedProject();
        var ch = projectMock.CreateCharacter("Элендил");

        (await RenderText(projectMock, $"%контакты{ch.CharacterId}"))
            .ShouldBe("Элендил (нет игрока");
    }

    [Fact]
    public async Task RenderListWithChildGroupsInStoredOrder()
    {
        var projectMock = new MockedProject();
        var parent = projectMock.Group;
        var child = projectMock.CreateCharacterGroup();
        child.ParentCharacterGroupIds = [parent.CharacterGroupId];

        var first = projectMock.CreateCharacter("Первый");
        var both = projectMock.CreateCharacter("Везде");
        var inChild = projectMock.CreateCharacter("Дочерний");
        var deleted = projectMock.CreateCharacter("Удалённый");
        deleted.IsActive = false;
        var outside = projectMock.CreateCharacter("Чужой");

        MockedProject.AddCharToGroup(first, parent);
        MockedProject.AddCharToGroup(both, parent);
        MockedProject.AddCharToGroup(deleted, parent);
        MockedProject.AddCharToGroup(both, child);
        MockedProject.AddCharToGroup(inChild, child);
        parent.ChildCharactersOrdering = $"{both.CharacterId},{first.CharacterId}";
        projectMock.ReInitProjectInfo();

        var text = await RenderText(projectMock, $"%список{parent.CharacterGroupId}");

        text.ShouldBe($"{parent.CharacterGroupName}Везде (нет игрока\nПервый (нет игрока\nДочерний (нет игрока");
        text.ShouldNotContain(outside.CharacterName);
    }

    [Theory]
    [InlineData("%список999")]
    [InlineData("%группа999")]
    public async Task RenderUnknownGroupKeepsDirective(string directive)
    {
        var projectMock = new MockedProject();

        (await RenderText(projectMock, directive)).ShouldBe(directive);
    }

    [Fact]
    public async Task NoDirectivesGivesDoNothingRenderer()
    {
        var projectMock = new MockedProject();

        (await LoadRenderer(projectMock, new MarkdownString("Просто текст")))
            .ShouldBeSameAs(JoinrpgMarkdownLinkRendererFactory.NoDirectives);
    }

    [Theory]
    [InlineData("%сеткаролей")]
    [InlineData("%экспериментальнаятаблица")]
    public async Task RenderRoleGridDirectiveStubHtml(string directive)
    {
        var projectMock = new MockedProject();

        (await RenderHtml(projectMock, $"{directive}2(контакты, 47032)"))
            .ShouldBe($"<p>{directive}2(контакты, 47032) больше не поддерживается. Создайте тип вводной &#171;Сетка ролей&#187; для аналогичной функциональности</p>");
    }

    [Theory]
    [InlineData("%сеткаролей")]
    [InlineData("%экспериментальнаятаблица")]
    public async Task RenderRoleGridDirectiveStubPlainText(string directive)
    {
        var projectMock = new MockedProject();

        (await RenderText(projectMock, $"{directive}2"))
            .ShouldBe($"{directive}2 больше не поддерживается. Создайте тип вводной «Сетка ролей» для аналогичной функциональности");
    }

    [Fact]
    public async Task RenderRoleGridDirectiveStubForNonExistingGroup()
    {
        var projectMock = new MockedProject();

        (await RenderText(projectMock, "%сеткаролей999"))
            .ShouldBe("%сеткаролей999 больше не поддерживается. Создайте тип вводной «Сетка ролей» для аналогичной функциональности");
    }
}
