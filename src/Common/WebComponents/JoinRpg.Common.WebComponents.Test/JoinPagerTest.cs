namespace JoinRpg.Common.WebComponents.Test;

public class JoinPagerTest
{
    private static string PageHref(int page) => $"/list?page={page}";

    private static IRenderedComponent<JoinPager> Render(BunitContext ctx, int page, int totalPages, Action<int>? onChange = null)
        => ctx.Render<JoinPager>(p => p
            .Add(x => x.Page, page)
            .Add(x => x.TotalPages, totalPages)
            .Add(x => x.PageHref, PageHref)
            .Add(x => x.PageChanged, onChange ?? (_ => { })));

    private static IReadOnlyList<string> Items(IRenderedComponent<JoinPager> cut)
        => [.. cut.FindAll("li").Select(li => li.TextContent.Trim())];

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    public void SinglePage_RendersNothing(int totalPages)
    {
        using var ctx = new BunitContext();

        Render(ctx, 1, totalPages).Markup.Trim().ShouldBeEmpty();
    }

    [Theory]
    [InlineData(4, 10, new[] { "1", "2", "3", "4", "5", "6", "…", "10" })]
    [InlineData(7, 10, new[] { "1", "…", "5", "6", "7", "8", "9", "10" })]
    [InlineData(6, 12, new[] { "1", "…", "4", "5", "6", "7", "8", "…", "12" })]
    public void MiddlePage_ShowsNeighboursFirstLastAndGaps(int page, int totalPages, string[] numbers)
    {
        using var ctx = new BunitContext();

        Items(Render(ctx, page, totalPages)).ShouldBe(["«", .. numbers, "»"]);
    }

    /// <summary>
    /// Пропуск, который прячет одну страницу, не нужен: сама страница занимает столько же места.
    /// </summary>
    [Fact]
    public void GapOfOnePage_ShowsThePageInstead()
    {
        using var ctx = new BunitContext();

        Items(Render(ctx, 5, 10)).ShouldBe(["«", "1", "2", "3", "4", "5", "6", "7", "…", "10", "»"]);
    }

    [Theory]
    [InlineData(2, new[] { "1", "2", "3", "4", "…", "10" })]
    [InlineData(9, new[] { "1", "…", "7", "8", "9", "10" })]
    [InlineData(10, new[] { "1", "…", "8", "9", "10" })]
    public void NearEdges_NoGapNextToFirstOrLast(int page, string[] numbers)
    {
        using var ctx = new BunitContext();

        Items(Render(ctx, page, 10)).ShouldBe(["«", .. numbers, "»"]);
    }

    [Fact]
    public void TwoPages_BothNumbers()
    {
        using var ctx = new BunitContext();

        Items(Render(ctx, 1, 2)).ShouldBe(["«", "1", "2", "»"]);
    }

    /// <summary>
    /// Номер из старой ссылки бывает больше числа страниц (фильтр сузил список) — рисуем последнюю.
    /// </summary>
    [Fact]
    public void PageBeyondLast_ShownAsLast()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, 20, 5);

        cut.Find("li.join-pager__item--active").TextContent.Trim().ShouldBe("5");
        cut.FindAll("a[aria-label='Следующая страница']").ShouldBeEmpty();
        cut.Find("a[aria-label='Предыдущая страница']").ShouldNotBeNull();
    }

    [Fact]
    public void PageBeforeFirst_ShownAsFirst()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, 0, 5);

        cut.Find("li.join-pager__item--active").TextContent.Trim().ShouldBe("1");
        cut.FindAll("a[aria-label='Предыдущая страница']").ShouldBeEmpty();
    }

    [Fact]
    public void CurrentPage_IsActiveAndNotALink()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, 3, 5);

        var active = cut.Find("li.join-pager__item--active");
        active.TextContent.Trim().ShouldBe("3");
        active.QuerySelector("a").ShouldBeNull();
    }

    [Fact]
    public void FirstPage_PreviousIsDisabled()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, 1, 5);

        cut.FindAll("li")[0].ClassList.ShouldContain("join-pager__item--disabled");
        cut.FindAll("li")[0].QuerySelector("a").ShouldBeNull();
    }

    [Fact]
    public void LastPage_NextIsDisabled()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, 5, 5);

        cut.FindAll("li")[^1].ClassList.ShouldContain("join-pager__item--disabled");
        cut.FindAll("li")[^1].QuerySelector("a").ShouldBeNull();
    }

    [Fact]
    public void ClickNext_RaisesPageChanged()
    {
        using var ctx = new BunitContext();
        int? changed = null;
        var cut = Render(ctx, 2, 5, page => changed = page);

        cut.Find("a[aria-label='Следующая страница']").Click();

        changed.ShouldBe(3);
    }

    [Fact]
    public void ClickNumber_RaisesPageChanged()
    {
        using var ctx = new BunitContext();
        int? changed = null;
        var cut = Render(ctx, 2, 5, page => changed = page);

        cut.Find("a[aria-label='Страница 5']").Click();

        changed.ShouldBe(5);
    }

    /// <summary>
    /// Гибридный режим (стандарт 19): ссылки ведут на настоящие адреса страниц, а не на <c>href=""</c>
    /// (корень сайта через <c>&lt;base href&gt;</c>), — по ним переходят без Blazor-рантайма.
    /// </summary>
    [Fact]
    public void LinksLeadToPageAddresses()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, 2, 5);

        cut.Find("a[aria-label='Предыдущая страница']").GetAttribute("href").ShouldBe("/list?page=1");
        cut.Find("a[aria-label='Следующая страница']").GetAttribute("href").ShouldBe("/list?page=3");
        cut.Find("a[aria-label='Страница 5']").GetAttribute("href").ShouldBe("/list?page=5");
    }

    /// <summary>С обработчиком переход по ссылке гасится, и страницу меняет он.</summary>
    [Fact]
    public void WithPageChanged_NavigationIsPrevented()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, 2, 5);

        cut.Find("a[aria-label='Страница 5']").HasAttribute("blazor:onclick:preventDefault").ShouldBeTrue();
    }

    /// <summary>Без обработчика ссылка — обычный переход по адресу, нажатие не гасится.</summary>
    [Fact]
    public void WithoutPageChanged_LinkNavigates()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinPager>(p => p
            .Add(x => x.Page, 2)
            .Add(x => x.TotalPages, 5)
            .Add(x => x.PageHref, PageHref));

        var link = cut.Find("a[aria-label='Страница 5']");
        link.HasAttribute("blazor:onclick:preventDefault").ShouldBeFalse();
        link.GetAttribute("href").ShouldBe("/list?page=5");
    }

    [Fact]
    public void AdditionalAttributes_GoToNav_AriaLabelOverridden_ClassAppended()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinPager>(p => p
            .Add(x => x.Page, 2)
            .Add(x => x.TotalPages, 5)
            .Add(x => x.PageHref, PageHref)
            .AddUnmatched("aria-label", "Страницы под списком")
            .AddUnmatched("id", "bottom-pager")
            .AddUnmatched("class", "my-extra"));

        var nav = cut.Find("nav");
        nav.GetAttribute("aria-label").ShouldBe("Страницы под списком");
        nav.Id.ShouldBe("bottom-pager");
        nav.ClassList.ShouldContain("join-pager");
        nav.ClassList.ShouldContain("my-extra");
    }

    /// <summary>Подсказка через атрибут <c>title</c> стандартом 22 запрещена: имя ссылки — в <c>aria-label</c>.</summary>
    [Fact]
    public void Links_HaveNoTitleAttribute()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, 3, 10);

        cut.FindAll("[title]").ShouldBeEmpty();
    }
}
