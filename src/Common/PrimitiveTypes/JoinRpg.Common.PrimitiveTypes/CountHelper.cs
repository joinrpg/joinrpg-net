namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>Вывод количества с правильной русской формой существительного.</summary>
public static class CountHelper
{
    /// <summary>
    /// Возвращает «количество + слово» в форме, согласованной с числом: <paramref name="single"/> для 1, 21, 31…,
    /// <paramref name="multi1"/> для 2–4, 22–24… (кроме 12–14), <paramref name="multi2"/> для остальных.
    /// Знак числа не учитывается при выборе формы, в выводе число показывается со знаком.
    /// </summary>
    public static string DisplayCount(int count, string single, string multi1, string multi2)
    {
        var absCount = (uint)Math.Abs(count);
        var lastDigit = absCount % 10;
        var digitBeforeLast = (absCount % 100 - lastDigit) / 10;
        var selected = (digitBeforeLast, lastDigit) switch
        {
            (_, 0) => multi2,
            (1, _) => multi2,
            (_, 1) => single,
            (_, > 1 and < 5) => multi1,
            (_, >= 5) => multi2,
        };
        return count + " " + @selected;
    }
}
