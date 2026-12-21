using System.Globalization;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Common.WebComponents.Test;

public sealed class JoinEventTimeTest : IDisposable
{
    private static readonly TimeSpan Msk = TimeSpan.FromHours(3);

    /// <summary>«Сейчас» — 20 декабря 2026, 10:00 по Москве.</summary>
    private static readonly DateTimeOffset Now = new(2026, 12, 20, 10, 0, 0, Msk);

    private readonly BunitContext ctx = new();
    private readonly FixedTimeProvider timeProvider = new();

    public JoinEventTimeTest() => ctx.Services.AddSingleton<TimeProvider>(timeProvider);

    public void Dispose() => ctx.Dispose();

    private IRenderedComponent<JoinEventTime> Render(DateTimeOffset? value, DateTimeOffset? now = null)
    {
        timeProvider.Now = now ?? Now;
        return ctx.Render<JoinEventTime>(p => p.Add(x => x.Model, value));
    }

    private string Text(DateTimeOffset value, DateTimeOffset? now = null)
        => Render(value, now).Find("time.join-event-time").TextContent;

    public static TheoryData<TimeSpan, string> SameDayCases => new()
    {
        { TimeSpan.FromSeconds(5), "только что" },
        { TimeSpan.FromSeconds(30), "меньше минуты назад" },
        { TimeSpan.FromMinutes(7), "7 минут назад" },
        { TimeSpan.FromHours(3), "3 часа назад" },
        { TimeSpan.FromHours(9), "9 часов назад" },
    };

    [Theory]
    [MemberData(nameof(SameDayCases))]
    public void WithinToday_RendersElapsedTime(TimeSpan ago, string expected)
        => Text(Now - ago).ShouldBe(expected);

    /// <summary>
    /// «Вчера» и «позавчера» — по разнице календарных дат по Москве, а не по длительности интервала (#6535).
    /// </summary>
    [Fact]
    public void YesterdayMorning_IsYesterday_NotDayBeforeYesterday()
        => Text(new DateTimeOffset(2026, 12, 19, 9, 0, 0, Msk)).ShouldBe("вчера");

    [Fact]
    public void YesterdayLateEvening_IsYesterday()
        => Text(new DateTimeOffset(2026, 12, 19, 23, 0, 0, Msk), now: new DateTimeOffset(2026, 12, 20, 3, 0, 0, Msk))
            .ShouldBe("вчера");

    [Fact]
    public void TwoCalendarDaysAgo_IsDayBeforeYesterday()
        => Text(new DateTimeOffset(2026, 12, 18, 23, 0, 0, Msk)).ShouldBe("позавчера");

    /// <summary>Граница суток — полночь по Москве, а не по UTC: 01:00 МСК — это ещё прошлые сутки по UTC.</summary>
    [Fact]
    public void AfterMoscowMidnight_IsToday()
        => Text(new DateTimeOffset(2026, 12, 20, 1, 0, 0, Msk)).ShouldBe("9 часов назад");

    [Fact]
    public void FourDaysAgo_RendersDays()
        => Text(Now.AddDays(-4)).ShouldBe("4 дня назад");

    [Fact]
    public void ThirtyDaysAgo_RendersDayAndMonth()
        => Text(Now.AddDays(-30)).ShouldBe("20 ноября");

    [Fact]
    public void FourHundredDaysAgo_RendersFullDate()
        => Text(Now.AddDays(-400)).ShouldBe("15.11.2025");

    [Fact]
    public void Future_RendersDate()
        => Text(Now.AddDays(3)).ShouldBe("23.12.2026");

    /// <summary>Часы браузера в острове могут отставать: событие чуть «в будущем» — это «только что».</summary>
    [Fact]
    public void SlightlyInFuture_IsJustNow()
        => Text(Now.AddSeconds(30)).ShouldBe("только что");

    [Fact]
    public void SevenDaysAgo_RendersDays_EightDaysAgo_RendersDate()
    {
        Text(Now.AddDays(-7)).ShouldBe("7 дней назад");
        Text(Now.AddDays(-8)).ShouldBe("12 декабря");
    }

    [Fact]
    public void Null_RendersNothing()
        => Render(null).Markup.Trim().ShouldBeEmpty();

    /// <summary>
    /// В интерактивном острове культура потока — язык браузера; формат от неё не зависит (#6534).
    /// </summary>
    [Fact]
    public void EnglishThreadCulture_StillRendersRussian()
    {
        var original = CultureInfo.CurrentCulture;
        CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo("en-US");
        try
        {
            Text(Now.AddDays(-30)).ShouldBe("20 ноября");
            Text(Now.AddDays(-400)).ShouldBe("15.11.2025");
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void Root_IsTimeWithUtcDatetime_AndExactTimeInTooltip()
    {
        var cut = Render(new DateTimeOffset(2026, 12, 19, 9, 5, 0, Msk));

        cut.Find("time.join-event-time").GetAttribute("datetime").ShouldBe("2026-12-19T06:05:00Z");
        cut.Find(".join-tooltip__popup").TextContent.Trim().ShouldBe("19 декабря 2026, 09:05 МСК");
    }

    [Fact]
    public void AdditionalAttributes_GoToTime_AndClassIsAppended()
    {
        var cut = ctx.Render<JoinEventTime>(p => p
            .Add(x => x.Model, Now.AddHours(-1))
            .AddUnmatched("class", "extra")
            .AddUnmatched("data-test", "updated"));

        var root = cut.Find("time.join-event-time");
        root.ClassList.ShouldContain("extra");
        root.GetAttribute("data-test").ShouldBe("updated");
    }

    private sealed class FixedTimeProvider : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = JoinEventTimeTest.Now;

        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
    }
}
