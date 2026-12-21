namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Контракт <see cref="JoinSupportInfoPanel"/>: необязательные данные без значения не выводятся,
/// а версия с коммитом читается как текст для копирования в техподдержку.
/// </summary>
public class JoinSupportInfoPanelTest
{
    [Fact]
    public void AllData_IsShown_CommitWithoutLink()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinSupportInfoPanel>(p => p
            .Add(x => x.ActivityId, "activity-1")
            .Add(x => x.RequestId, "request-1")
            .Add(x => x.Path, "https://joinrpg.ru/1/roles")
            .Add(x => x.Referer, new Uri("https://joinrpg.ru/"))
            .Add(x => x.PodName, "joinrpg-portal-7c85f4cb58-b7b74")
            .Add(x => x.Version, "1.2.3")
            .Add(x => x.CommitSha, "abc123"));

        var text = cut.Find("div.join-panel__body").TextContent;
        text.ShouldContain("activity-1");
        text.ShouldContain("request-1");
        text.ShouldContain("joinrpg-portal-7c85f4cb58-b7b74");
        // Подписи — имена полей в логах, не переводятся (исключение из стандарта 23, #6468).
        text.ShouldContain("RequestId");
        text.ShouldContain("Podname");
        text.ShouldContain("1.2.3 (коммит abc123)");
        // Ссылка на коммит — только в админке (JoinVersionPanel), со страницы ошибки на GitHub не ведём.
        cut.FindAll("a").Select(a => a.GetAttribute("href")).ShouldBe(
        [
            "https://joinrpg.ru/1/roles",
            "https://joinrpg.ru/",
        ]);
    }

    [Fact]
    public void OptionalData_IsOmitted()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinSupportInfoPanel>(p => p
            .Add(x => x.RequestId, "request-1")
            .Add(x => x.PodName, "joinrpg-portal-7c85f4cb58-b7b74")
            .Add(x => x.Version, "неизвестна"));

        var text = cut.Find("div.join-panel__body").TextContent;
        text.ShouldNotContain("ActivityId");
        text.ShouldNotContain("Путь");
        text.ShouldNotContain("Referer");
        text.ShouldNotContain("коммит");
        cut.FindAll("a").ShouldBeEmpty();
    }

    [Fact]
    public void AdditionalAttributes_GoToPanelRoot_ClassIsAppended()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinSupportInfoPanel>(p => p
            .Add(x => x.RequestId, "request-1")
            .Add(x => x.PodName, "pod")
            .Add(x => x.Version, "1.2.3")
            .AddUnmatched("id", "support-info")
            .AddUnmatched("data-test", "x")
            .AddUnmatched("class", "extra"));

        var root = cut.Find("div.join-panel");
        root.Id.ShouldBe("support-info");
        root.GetAttribute("data-test").ShouldBe("x");
        root.ClassList.ShouldContain("join-panel");
        root.ClassList.ShouldContain("extra");
    }

#pragma warning disable CS0618 // Проверяем устаревшее имя, оставленное для внешних потребителей.
    [Fact]
    public void ObsoleteName_RendersSameMarkup()
    {
        using var ctx = new BunitContext();
        var current = ctx.Render<JoinSupportInfoPanel>(p => p
            .Add(x => x.ActivityId, "activity-1")
            .Add(x => x.RequestId, "request-1")
            .Add(x => x.Path, "https://joinrpg.ru/1/roles")
            .Add(x => x.Referer, new Uri("https://joinrpg.ru/"))
            .Add(x => x.PodName, "pod")
            .Add(x => x.Version, "1.2.3")
            .Add(x => x.CommitSha, "abc123"));
        var obsolete = ctx.Render<SupportInfoPanel>(p => p
            .Add(x => x.ActivityId, "activity-1")
            .Add(x => x.RequestId, "request-1")
            .Add(x => x.Path, "https://joinrpg.ru/1/roles")
            .Add(x => x.Referer, new Uri("https://joinrpg.ru/"))
            .Add(x => x.PodName, "pod")
            .Add(x => x.Version, "1.2.3")
            .Add(x => x.CommitSha, "abc123"));

        obsolete.MarkupMatches(current.Markup);
    }
#pragma warning restore CS0618
}
