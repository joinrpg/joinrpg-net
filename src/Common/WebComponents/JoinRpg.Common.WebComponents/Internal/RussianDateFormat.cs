using System.Globalization;

namespace JoinRpg.Common.WebComponents;

/// <summary>
/// Русский формат дат для компонентов пакета, не зависящий от культуры потока и от ICU.
/// </summary>
/// <remarks>
/// В интерактивном острове культура потока — язык браузера, а Blazor WebAssembly по умолчанию грузит
/// только часть данных ICU под этот язык: у браузера с английским языком данных <c>ru-RU</c> нет вовсе.
/// Поэтому названия месяцев и дней недели заданы здесь явно, поверх инвариантной культуры.
/// </remarks>
internal static class RussianDateFormat
{
    /// <summary>Культура с русскими названиями месяцев и дней недели и датами вида <c>20.12.2026</c>.</summary>
    public static CultureInfo Culture { get; } = Create();

    private static readonly Lazy<TimeZoneInfo> moscowTimeZone = new(() => TimeZoneInfo.FindSystemTimeZoneById("Europe/Moscow"));

    /// <summary>
    /// Московское время — часовой пояс, в котором сайт показывает даты. Ищется при первом обращении,
    /// чтобы хост без данных часовых поясов ломал только компоненты, которым пояс нужен.
    /// </summary>
    public static TimeZoneInfo MoscowTimeZone => moscowTimeZone.Value;

    private static CultureInfo Create()
    {
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        var format = culture.DateTimeFormat;
        format.MonthNames =
        [
            "январь", "февраль", "март", "апрель", "май", "июнь",
            "июль", "август", "сентябрь", "октябрь", "ноябрь", "декабрь", "",
        ];
        format.MonthGenitiveNames =
        [
            "января", "февраля", "марта", "апреля", "мая", "июня",
            "июля", "августа", "сентября", "октября", "ноября", "декабря", "",
        ];
        format.DayNames = ["воскресенье", "понедельник", "вторник", "среда", "четверг", "пятница", "суббота"];
        format.DateSeparator = ".";
        format.ShortDatePattern = "dd.MM.yyyy";
        format.ShortTimePattern = "HH:mm";
        return CultureInfo.ReadOnly(culture);
    }
}
