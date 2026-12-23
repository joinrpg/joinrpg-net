using System.Globalization;

namespace JoinRpg.Common.WebComponents.Test;

public class JoinDateRangeTest
{
    private static IRenderedComponent<JoinDateRange> Render(BunitContext ctx, DateOnly start, DateOnly end, bool hideCurrentYear = false)
        => ctx.Render<JoinDateRange>(p => p
            .Add(x => x.Start, start)
            .Add(x => x.End, end)
            .Add(x => x.HideCurrentYear, hideCurrentYear));

    [Fact]
    public void SingleDay_RendersTimeWithDateAndWeekdayTooltip()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 1));

        var root = cut.Find("time.join-date-range");
        root.GetAttribute("datetime").ShouldBe("2026-03-01");
        root.TextContent.ShouldBe("1 марта 2026");
        cut.Find(".join-tooltip__popup").TextContent.Trim().ShouldBe("воскресенье");
    }

    [Fact]
    public void SameMonth_RendersDateRangeAndWeekdayTooltip()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 5));

        cut.Find("span.join-date-range").TextContent.ShouldBe("1–5 марта 2026");
        cut.Find(".join-tooltip__popup").TextContent.Trim().ShouldBe("воскресенье–четверг");
    }

    [Fact]
    public void DifferentMonths_RendersDateRangeAndWeekdayTooltip()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, new DateOnly(2026, 3, 1), new DateOnly(2026, 4, 5));

        cut.Find(".join-date-range").TextContent.ShouldBe("1 марта–5 апреля 2026");
        cut.Find(".join-tooltip__popup").TextContent.Trim().ShouldBe("воскресенье–воскресенье");
    }

    [Fact]
    public void DifferentYears_RendersShortDateRangeAndWeekdayTooltip()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, new DateOnly(2026, 3, 1), new DateOnly(2027, 4, 5));

        cut.Find(".join-date-range").TextContent.ShouldBe("01.03.2026–05.04.2027");
        cut.Find(".join-tooltip__popup").TextContent.Trim().ShouldBe("воскресенье–понедельник");
    }

    [Fact]
    public void HideCurrentYear_RendersWithoutYear()
    {
        var currentYear = DateTime.Now.Year;
        using var ctx = new BunitContext();
        var cut = Render(ctx, new DateOnly(currentYear, 3, 1), new DateOnly(currentYear, 3, 5), hideCurrentYear: true);

        cut.Find(".join-date-range").TextContent.ShouldBe("1–5 марта");
    }

    /// <summary>
    /// В интерактивном острове культура потока — язык браузера; формат от неё не зависит (#6534).
    /// </summary>
    [Fact]
    public void EnglishThreadCulture_StillRendersRussian()
    {
        using var _ = new CultureSwitcher(CultureInfo.GetCultureInfo("en-US"));
        using var ctx = new BunitContext();
        var cut = Render(ctx, new DateOnly(2026, 3, 1), new DateOnly(2026, 4, 5));

        cut.Find(".join-date-range").TextContent.ShouldBe("1 марта–5 апреля 2026");
        cut.Find(".join-tooltip__popup").TextContent.Trim().ShouldBe("воскресенье–воскресенье");

        var acrossYears = Render(ctx, new DateOnly(2026, 3, 1), new DateOnly(2027, 4, 5));
        acrossYears.Find(".join-date-range").TextContent.ShouldBe("01.03.2026–05.04.2027");
    }

    [Fact]
    public void EndBeforeStart_SwapsBounds()
    {
        using var ctx = new BunitContext();
        var cut = Render(ctx, new DateOnly(2026, 3, 5), new DateOnly(2026, 3, 1));

        cut.Find(".join-date-range").TextContent.ShouldBe("1–5 марта 2026");
    }

    [Fact]
    public void AdditionalAttributes_GoToRoot_AndClassIsAppended()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinDateRange>(p => p
            .Add(x => x.Start, new DateOnly(2026, 3, 1))
            .Add(x => x.End, new DateOnly(2026, 3, 5))
            .AddUnmatched("class", "extra")
            .AddUnmatched("data-test", "range"));

        var root = cut.Find(".join-date-range");
        root.ClassList.ShouldContain("extra");
        root.GetAttribute("data-test").ShouldBe("range");
    }

#pragma warning disable CS0618 // Старое имя проверяем намеренно: оно остаётся на один выпуск.
    [Fact]
    public void ObsoleteDateRangeDisplay_RendersAsJoinDateRange()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<DateRangeDisplay>(p => p
            .Add(x => x.Start, new DateOnly(2026, 3, 1))
            .Add(x => x.End, new DateOnly(2026, 3, 5)));

        cut.Find("span.join-date-range").TextContent.ShouldBe("1–5 марта 2026");
    }
#pragma warning restore CS0618

    private sealed class CultureSwitcher : IDisposable
    {
        private readonly CultureInfo _originalCulture;
        private readonly CultureInfo _originalUiCulture;

        public CultureSwitcher(CultureInfo culture)
        {
            _originalCulture = CultureInfo.CurrentCulture;
            _originalUiCulture = CultureInfo.CurrentUICulture;
            CultureInfo.CurrentCulture = culture;
            CultureInfo.CurrentUICulture = culture;
        }

        public void Dispose()
        {
            CultureInfo.CurrentCulture = _originalCulture;
            CultureInfo.CurrentUICulture = _originalUiCulture;
        }
    }
}
