namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>
/// Период дат с началом и концом.
/// </summary>
public readonly record struct DateRange
{
    /// <summary>
    /// Первый день периода, включительно.
    /// </summary>
    public DateOnly Begin { get; }

    /// <summary>
    /// Последний день периода, включительно.
    /// </summary>
    public DateOnly End { get; }

    /// <summary>
    /// Период с <paramref name="Begin"/> по <paramref name="End"/>, обе границы включительно.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="End"/> раньше <paramref name="Begin"/>.</exception>
    public DateRange(DateOnly Begin, DateOnly End)
    {
        if (End < Begin)
        {
            throw new ArgumentOutOfRangeException(nameof(End), End, "End должен быть не раньше Begin");
        }

        this.Begin = Begin;
        this.End = End;
    }

    /// <summary>
    /// Период из начала и длительности в днях. Однодневный период — <paramref name="days"/> = 1.
    /// </summary>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="days"/> меньше 1.</exception>
    public static DateRange FromDuration(DateOnly begin, int days)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(days, 1);
        return new DateRange(begin, begin.AddDays(days - 1));
    }

    /// <summary>
    /// Число дней в периоде, обе границы включительно.
    /// </summary>
    public int DurationDays => End.DayNumber - Begin.DayNumber + 1;

    /// <summary>
    /// Период из одного дня.
    /// </summary>
    public bool IsSingleDay => Begin == End;

    /// <summary>
    /// Входит ли дата в период, обе границы включительно.
    /// </summary>
    public bool Contains(DateOnly date) => Begin <= date && date <= End;

    /// <summary>
    /// Есть ли у периодов общие дни, обе границы включительно.
    /// </summary>
    public bool Overlaps(DateRange other) => Begin <= other.End && other.Begin <= End;

    /// <summary>
    /// Закончился ли период: <paramref name="today"/> позже последнего дня.
    /// </summary>
    public bool HasEnded(DateOnly today) => End < today;

    /// <summary>
    /// Начался ли период: <paramref name="today"/> не раньше первого дня.
    /// </summary>
    public bool HasStarted(DateOnly today) => Begin <= today;

    /// <summary>
    /// Разбирает период на первый и последний день.
    /// </summary>
    public void Deconstruct(out DateOnly Begin, out DateOnly End)
    {
        Begin = this.Begin;
        End = this.End;
    }
}
