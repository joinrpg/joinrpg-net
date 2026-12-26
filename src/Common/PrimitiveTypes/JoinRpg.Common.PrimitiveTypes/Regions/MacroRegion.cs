namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>
/// Макрорегион КогдаИгры (kogda-igra.ru) — раздел сайта, объединяющий субрегионы <see cref="Region"/>.
/// Числовые значения равны region_id из справочника КогдаИгры и не должны меняться.
/// Справочник снят с db/init/02-reference-data.sql репозитория joinrpg/kogda-igra (снят 2026-11-25);
/// расхождение с живой КогдаИгрой чинится отдельной задачей, а не молчаливой правкой значений.
/// Псевдо-регион «Все игры» (1) не включён. Казахстан (12) в справочнике регионов отсутствует,
/// но на него ссылаются области Казахстана — добавлен по данным ki_sub_regions.
/// </summary>
public enum MacroRegion
{
    /// <summary>Северо-Запад.</summary>
    NorthWest = 2,
    /// <summary>Москва и Центральный регион.</summary>
    MoscowAndCenter = 3,
    /// <summary>Урал.</summary>
    Ural = 5,
    /// <summary>Сибирь.</summary>
    Siberia = 6,
    /// <summary>Юг России.</summary>
    South = 7,
    /// <summary>Дальний Восток.</summary>
    FarEast = 8,
    /// <summary>Поволжье.</summary>
    Volga = 9,
    /// <summary>Украина.</summary>
    Ukraine = 10,
    /// <summary>Беларусь.</summary>
    Belarus = 11,
    /// <summary>Казахстан.</summary>
    Kazakhstan = 12,
    /// <summary>Зарубежье.</summary>
    Foreign = 13,
}
