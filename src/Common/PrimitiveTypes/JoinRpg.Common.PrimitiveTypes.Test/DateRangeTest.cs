namespace JoinRpg.Common.PrimitiveTypes.Test;

public class DateRangeTest
{
    [Fact]
    public void Constructor_WhenEndBeforeBegin_Throws()
    {
        Should.Throw<ArgumentOutOfRangeException>(
            () => new DateRange(new DateOnly(2026, 3, 5), new DateOnly(2026, 3, 1)));
    }

    [Fact]
    public void Constructor_WhenEndEqualsBegin_DoesNotThrow()
    {
        var date = new DateOnly(2026, 3, 1);
        var range = new DateRange(date, date);
        range.Begin.ShouldBe(date);
        range.End.ShouldBe(date);
    }

    [Fact]
    public void Constructor_WhenEndAfterBegin_DoesNotThrow()
    {
        var range = new DateRange(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 5));
        range.Begin.ShouldBe(new DateOnly(2026, 3, 1));
        range.End.ShouldBe(new DateOnly(2026, 3, 5));
    }

    [Fact]
    public void FromDuration_OneDay_IsSingleDay()
    {
        var date = new DateOnly(2026, 3, 1);
        var range = DateRange.FromDuration(date, 1);
        range.ShouldBe(new DateRange(date, date));
        range.IsSingleDay.ShouldBeTrue();
        range.DurationDays.ShouldBe(1);
    }

    [Fact]
    public void FromDuration_SeveralDays_EndsOnLastDay()
    {
        var range = DateRange.FromDuration(new DateOnly(2026, 2, 27), 3);
        range.End.ShouldBe(new DateOnly(2026, 3, 1));
        range.IsSingleDay.ShouldBeFalse();
        range.DurationDays.ShouldBe(3);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void FromDuration_WhenDaysLessThanOne_Throws(int days)
    {
        Should.Throw<ArgumentOutOfRangeException>(() => DateRange.FromDuration(new DateOnly(2026, 3, 1), days));
    }

    [Theory]
    [InlineData("2026-02-28", false)]
    [InlineData("2026-03-01", true)]
    [InlineData("2026-03-03", true)]
    [InlineData("2026-03-05", true)]
    [InlineData("2026-03-06", false)]
    public void Contains_BoundsInclusive(string date, bool expected)
    {
        var range = new DateRange(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 5));
        range.Contains(DateOnly.Parse(date)).ShouldBe(expected);
    }

    [Theory]
    [InlineData("2026-02-25", "2026-02-28", false)] // кончается накануне начала
    [InlineData("2026-02-25", "2026-03-01", true)] // кончается в первый день
    [InlineData("2026-03-02", "2026-03-03", true)] // внутри
    [InlineData("2026-02-01", "2026-04-01", true)] // накрывает целиком
    [InlineData("2026-03-05", "2026-03-10", true)] // начинается в последний день
    [InlineData("2026-03-06", "2026-03-10", false)] // начинается на следующий день после конца
    public void Overlaps_BoundsInclusive(string begin, string end, bool expected)
    {
        var range = new DateRange(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 5));
        var other = new DateRange(DateOnly.Parse(begin), DateOnly.Parse(end));
        range.Overlaps(other).ShouldBe(expected);
        other.Overlaps(range).ShouldBe(expected);
    }

    [Fact]
    public void Overlaps_SameSingleDay()
    {
        var day = DateRange.FromDuration(new DateOnly(2026, 3, 1), 1);
        day.Overlaps(day).ShouldBeTrue();
    }

    [Theory]
    [InlineData("2026-02-28", false, false)]
    [InlineData("2026-03-01", true, false)]
    [InlineData("2026-03-05", true, false)] // последний день — ещё идёт
    [InlineData("2026-03-06", true, true)]
    public void HasStartedAndHasEnded(string today, bool started, bool ended)
    {
        var range = new DateRange(new DateOnly(2026, 3, 1), new DateOnly(2026, 3, 5));
        range.HasStarted(DateOnly.Parse(today)).ShouldBe(started);
        range.HasEnded(DateOnly.Parse(today)).ShouldBe(ended);
    }

    [Fact]
    public void HasEnded_SingleDay_EndsNextDay()
    {
        var date = new DateOnly(2026, 3, 1);
        var range = DateRange.FromDuration(date, 1);
        range.HasEnded(date).ShouldBeFalse();
        range.HasEnded(date.AddDays(1)).ShouldBeTrue();
    }
}
