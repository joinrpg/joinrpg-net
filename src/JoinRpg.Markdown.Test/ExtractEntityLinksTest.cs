namespace JoinRpg.Markdown.Test;

public class ExtractEntityLinksTest
{
    private static IReadOnlyCollection<EntityLink> Extract(string? contents)
        => (contents is null ? null : new MarkdownString(contents)).ExtractEntityLinks();

    [Fact]
    public void NullAndEmptyTextHaveNoLinks()
    {
        Extract(null).ShouldBeEmpty();
        Extract("").ShouldBeEmpty();
    }

    [Fact]
    public void ExtractsAllDirectiveTypes()
        => Extract("%персонаж1 и %контакты2(Вася)\n\n%группа3 %список4 %сеткаролей5 %экспериментальнаятаблица6")
            .ShouldBe([
                new("%персонаж", 1),
                new("%контакты", 2),
                new("%группа", 3),
                new("%список", 4),
                new("%сеткаролей", 5),
                new("%экспериментальнаятаблица", 6),
            ]);

    [Fact]
    public void KeepsRepeats()
        => Extract("%персонаж1 %персонаж1").ShouldBe([new("%персонаж", 1), new("%персонаж", 1)]);

    [Theory]
    [InlineData("слово%персонаж1")]
    [InlineData("%персонаж")]
    [InlineData("%персонаж0")]
    [InlineData("%персонаж99999999999")]
    [InlineData("%неизвестное1")]
    public void SkipsWhatRendererWouldNotMatch(string contents) => Extract(contents).ShouldBeEmpty();

    [Fact]
    public void FindsDirectivesInsideMarkup()
        => Extract("* пункт %персонаж1\n\n> цитата %список2").ShouldBe([new("%персонаж", 1), new("%список", 2)]);
}
