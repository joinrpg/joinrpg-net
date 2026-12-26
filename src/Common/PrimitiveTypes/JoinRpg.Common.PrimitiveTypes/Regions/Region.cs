namespace JoinRpg.Common.PrimitiveTypes;

/// <summary>
/// Субрегион проведения игры по справочнику КогдаИгры (kogda-igra.ru).
/// Числовые значения равны sub_region_id из API КогдаИгры и не должны меняться.
/// Справочник снят с db/init/02-reference-data.sql репозитория joinrpg/kogda-igra (снят 2026-11-25);
/// расхождение с живой КогдаИгрой чинится отдельной задачей, а не молчаливой правкой значений.
/// «Регион не задан» выражается через <see cref="Nullable{Region}"/>, члена None нет.
/// </summary>
public enum Region
{
    /// <summary>Санкт-Петербург.</summary>
    SanktPeterburg = 1,
    /// <summary>Ленинградская область.</summary>
    LeningradskayaOblast = 2,
    /// <summary>Москва.</summary>
    Moskva = 3,
    /// <summary>Московская область.</summary>
    MoskovskayaOblast = 4,
    /// <summary>Тверская область.</summary>
    TverskayaOblast = 5,
    /// <summary>Владимирская область.</summary>
    VladimirskayaOblast = 6,
    /// <summary>Архангельская область.</summary>
    ArkhangelskayaOblast = 7,
    /// <summary>Новгородская область.</summary>
    NovgorodskayaOblast = 8,
    /// <summary>Карелия.</summary>
    Kareliya = 9,
    /// <summary>Коми.</summary>
    Komi = 10,
    /// <summary>Вологодская область.</summary>
    VologodskayaOblast = 11,
    /// <summary>Калининградская область.</summary>
    KaliningradskayaOblast = 12,
    /// <summary>Мурманская область.</summary>
    MurmanskayaOblast = 13,
    /// <summary>Псковская область.</summary>
    PskovskayaOblast = 14,
    /// <summary>Ненецкий автономный округ.</summary>
    NenetskiyAvtonomnyyOkrug = 15,
    /// <summary>Татарстан.</summary>
    Tatarstan = 17,
    /// <summary>Томская область.</summary>
    TomskayaOblast = 18,
    /// <summary>Башкортостан.</summary>
    Bashkortostan = 19,
    /// <summary>Нижегородская область.</summary>
    NizhegorodskayaOblast = 20,
    /// <summary>Самарская область.</summary>
    SamarskayaOblast = 21,
    /// <summary>Тульская область.</summary>
    TulskayaOblast = 22,
    /// <summary>Рязанская область.</summary>
    RyazanskayaOblast = 23,
    /// <summary>Свердловская область.</summary>
    SverdlovskayaOblast = 24,
    /// <summary>Челябинская область.</summary>
    ChelyabinskayaOblast = 25,
    /// <summary>Орловская область.</summary>
    OrlovskayaOblast = 26,
    /// <summary>Калужская область.</summary>
    KaluzhskayaOblast = 27,
    /// <summary>Пермский край.</summary>
    PermskiyKray = 28,
    /// <summary>Оренбургская область.</summary>
    OrenburgskayaOblast = 29,
    /// <summary>Тюменская область.</summary>
    TyumenskayaOblast = 30,
    /// <summary>Курганская область.</summary>
    KurganskayaOblast = 31,
    /// <summary>Курская область.</summary>
    KurskayaOblast = 32,
    /// <summary>Белгородская область.</summary>
    BelgorodskayaOblast = 33,
    /// <summary>Воронежская область.</summary>
    VoronezhskayaOblast = 34,
    /// <summary>Ханты-Мансийский автономный округ.</summary>
    KhantyMansiyskiyAvtonomnyyOkrug = 35,
    /// <summary>Ямало-Ненецкий автономный округ.</summary>
    YamaloNenetskiyAvtonomnyyOkrug = 36,
    /// <summary>Ярославская область.</summary>
    YaroslavskayaOblast = 37,
    /// <summary>Красноярский край.</summary>
    KrasnoyarskiyKray = 38,
    /// <summary>Новосибирская область.</summary>
    NovosibirskayaOblast = 39,
    /// <summary>Адыгея.</summary>
    Adygeya = 40,
    /// <summary>Астраханская область.</summary>
    AstrakhanskayaOblast = 41,
    /// <summary>Волгоградская область.</summary>
    VolgogradskayaOblast = 42,
    /// <summary>Калмыкия.</summary>
    Kalmykiya = 43,
    /// <summary>Ростовская область.</summary>
    RostovskayaOblast = 44,
    /// <summary>Краснодарский край.</summary>
    KrasnodarskiyKray = 45,
    /// <summary>Ставропольский край.</summary>
    StavropolskiyKray = 46,
    /// <summary>Тамбовская область.</summary>
    TambovskayaOblast = 47,
    /// <summary>Бурятия.</summary>
    Buryatiya = 48,
    /// <summary>Алтай (Республика).</summary>
    AltayRespublika = 49,
    /// <summary>Забайкальский край.</summary>
    ZabaykalskiyKray = 50,
    /// <summary>Хакасия.</summary>
    Khakasiya = 51,
    /// <summary>Тыва.</summary>
    Tyva = 52,
    /// <summary>Алтайский край.</summary>
    AltayskiyKray = 53,
    /// <summary>Иркутская область.</summary>
    IrkutskayaOblast = 55,
    /// <summary>Кемеровская область.</summary>
    KemerovskayaOblast = 56,
    /// <summary>Омская область.</summary>
    OmskayaOblast = 57,
    /// <summary>Саха (Якутия).</summary>
    SakhaYakutiya = 59,
    /// <summary>Хабаровский край.</summary>
    KhabarovskiyKray = 60,
    /// <summary>Амурская область.</summary>
    AmurskayaOblast = 61,
    /// <summary>Камчатский край.</summary>
    KamchatskiyKray = 62,
    /// <summary>Магаданская область.</summary>
    MagadanskayaOblast = 63,
    /// <summary>Сахалинская область.</summary>
    SakhalinskayaOblast = 64,
    /// <summary>Еврейская автономная область.</summary>
    EvreyskayaAvtonomnayaOblast = 65,
    /// <summary>Чукотский автономный округ.</summary>
    ChukotskiyAvtonomnyyOkrug = 66,
    /// <summary>Приморский край.</summary>
    PrimorskiyKray = 67,
    /// <summary>Костромская область.</summary>
    KostromskayaOblast = 68,
    /// <summary>Ижевская область.</summary>
    IzhevskayaOblast = 69,
    /// <summary>Кировская область.</summary>
    KirovskayaOblast = 70,
    /// <summary>Республика Марий Эл.</summary>
    RespublikaMariyEl = 71,
    /// <summary>Мордовия.</summary>
    Mordoviya = 72,
    /// <summary>Пензенская область.</summary>
    PenzenskayaOblast = 73,
    /// <summary>Саратовская область.</summary>
    SaratovskayaOblast = 74,
    /// <summary>Удмуртская республика.</summary>
    UdmurtskayaRespublika = 75,
    /// <summary>Ульяновская область.</summary>
    UlyanovskayaOblast = 76,
    /// <summary>Чувашская область.</summary>
    ChuvashskayaOblast = 77,
    /// <summary>Республика Крым.</summary>
    RespublikaKrym = 78,
    /// <summary>Винницкая область.</summary>
    VinnitskayaOblast = 79,
    /// <summary>Волынская область.</summary>
    VolynskayaOblast = 80,
    /// <summary>Днепропетровская область.</summary>
    DnepropetrovskayaOblast = 81,
    /// <summary>Донецкая народная республика.</summary>
    DonetskayaNarodnayaRespublika = 82,
    /// <summary>Житомирская область.</summary>
    ZhitomirskayaOblast = 83,
    /// <summary>Закарпатская область.</summary>
    ZakarpatskayaOblast = 84,
    /// <summary>Запорожская область.</summary>
    ZaporozhskayaOblast = 85,
    /// <summary>Ивано-Франковская область.</summary>
    IvanoFrankovskayaOblast = 86,
    /// <summary>Киевская область.</summary>
    KievskayaOblast = 87,
    /// <summary>Кировоградская область.</summary>
    KirovogradskayaOblast = 88,
    /// <summary>Луганская народная республика.</summary>
    LuganskayaNarodnayaRespublika = 89,
    /// <summary>Львовская область.</summary>
    LvovskayaOblast = 90,
    /// <summary>Николаевская область.</summary>
    NikolaevskayaOblast = 91,
    /// <summary>Одесская область.</summary>
    OdesskayaOblast = 92,
    /// <summary>Полтавская область.</summary>
    PoltavskayaOblast = 93,
    /// <summary>Ровненская область.</summary>
    RovnenskayaOblast = 94,
    /// <summary>Сумская область.</summary>
    SumskayaOblast = 95,
    /// <summary>Тернопольская область.</summary>
    TernopolskayaOblast = 96,
    /// <summary>Харьковская область.</summary>
    KharkovskayaOblast = 97,
    /// <summary>Херсонская область.</summary>
    KhersonskayaOblast = 98,
    /// <summary>Хмельницкая область.</summary>
    KhmelnitskayaOblast = 99,
    /// <summary>Черкасская область.</summary>
    CherkasskayaOblast = 100,
    /// <summary>Черниговская область.</summary>
    ChernigovskayaOblast = 101,
    /// <summary>Черновицкая область.</summary>
    ChernovitskayaOblast = 102,
    /// <summary>Севастополь.</summary>
    Sevastopol = 103,
    /// <summary>Смоленская область.</summary>
    SmolenskayaOblast = 104,
    /// <summary>Брестская область.</summary>
    BrestskayaOblast = 106,
    /// <summary>Витебская область.</summary>
    VitebskayaOblast = 107,
    /// <summary>Гомельская область.</summary>
    GomelskayaOblast = 108,
    /// <summary>Гродненская область.</summary>
    GrodnenskayaOblast = 109,
    /// <summary>Минская область.</summary>
    MinskayaOblast = 110,
    /// <summary>Могилёвская область.</summary>
    MogilyovskayaOblast = 111,
    /// <summary>Ивановская область.</summary>
    IvanovskayaOblast = 112,
    /// <summary>Липецкая область.</summary>
    LipetskayaOblast = 113,
    /// <summary>Астана.</summary>
    Astana = 114,
    /// <summary>Алматы.</summary>
    Almaty = 115,
    /// <summary>Байконур.</summary>
    Baykonur = 116,
    /// <summary>Акмолинская область.</summary>
    AkmolinskayaOblast = 117,
    /// <summary>Актюбинская область.</summary>
    AktyubinskayaOblast = 118,
    /// <summary>Алматинская область.</summary>
    AlmatinskayaOblast = 119,
    /// <summary>Атырауская область.</summary>
    AtyrauskayaOblast = 120,
    /// <summary>Восточно-Казахстанская область.</summary>
    VostochnoKazakhstanskayaOblast = 121,
    /// <summary>Жамбылская область.</summary>
    ZhambylskayaOblast = 122,
    /// <summary>Западно-Казахстанская область.</summary>
    ZapadnoKazakhstanskayaOblast = 123,
    /// <summary>Карагандинская область.</summary>
    KaragandinskayaOblast = 124,
    /// <summary>Костанайская область.</summary>
    KostanayskayaOblast = 125,
    /// <summary>Кызылординская область.</summary>
    KyzylordinskayaOblast = 126,
    /// <summary>Мангистауская область.</summary>
    MangistauskayaOblast = 127,
    /// <summary>Павлодарская область.</summary>
    PavlodarskayaOblast = 128,
    /// <summary>Северо-Казахстанская область.</summary>
    SeveroKazakhstanskayaOblast = 129,
    /// <summary>Южно-Казахстанская область.</summary>
    YuzhnoKazakhstanskayaOblast = 130,
    /// <summary>Армения.</summary>
    Armeniya = 131,
    /// <summary>Казахстан.</summary>
    Kazakhstan = 132,
    /// <summary>Киргизия.</summary>
    Kirgiziya = 133,
    /// <summary>Молдавия.</summary>
    Moldaviya = 134,
    /// <summary>Таджикистан.</summary>
    Tadzhikistan = 135,
    /// <summary>Узбекистан.</summary>
    Uzbekistan = 136,
    /// <summary>Великобритания.</summary>
    Velikobritaniya = 137,
    /// <summary>Дания.</summary>
    Daniya = 138,
    /// <summary>Ирландия.</summary>
    Irlandiya = 139,
    /// <summary>Исландия.</summary>
    Islandiya = 140,
    /// <summary>Латвия.</summary>
    Latviya = 141,
    /// <summary>Литва.</summary>
    Litva = 142,
    /// <summary>Норвегия.</summary>
    Norvegiya = 143,
    /// <summary>Финляндия.</summary>
    Finlyandiya = 144,
    /// <summary>Швеция.</summary>
    Shvetsiya = 145,
    /// <summary>Эстония.</summary>
    Estoniya = 146,
    /// <summary>Венгрия.</summary>
    Vengriya = 147,
    /// <summary>Грузия.</summary>
    Gruziya = 148,
    /// <summary>Польша.</summary>
    Polsha = 149,
    /// <summary>Словакия.</summary>
    Slovakiya = 150,
    /// <summary>Чехия.</summary>
    Chekhiya = 151,
    /// <summary>Австрия.</summary>
    Avstriya = 152,
    /// <summary>Бельгия.</summary>
    Belgiya = 153,
    /// <summary>Германия.</summary>
    Germaniya = 154,
    /// <summary>Нидерланды.</summary>
    Niderlandy = 155,
    /// <summary>Франция.</summary>
    Frantsiya = 156,
    /// <summary>Швейцария.</summary>
    Shveytsariya = 157,
    /// <summary>Албания.</summary>
    Albaniya = 158,
    /// <summary>Болгария.</summary>
    Bolgariya = 159,
    /// <summary>Греция.</summary>
    Gretsiya = 160,
    /// <summary>Румыния.</summary>
    Rumyniya = 161,
    /// <summary>Северная Македония.</summary>
    SevernayaMakedoniya = 162,
    /// <summary>Сербия.</summary>
    Serbiya = 163,
    /// <summary>Словения.</summary>
    Sloveniya = 164,
    /// <summary>Турция.</summary>
    Turtsiya = 165,
    /// <summary>Хорватия.</summary>
    Khorvatiya = 166,
    /// <summary>Черногория.</summary>
    Chernogoriya = 167,
    /// <summary>Испания.</summary>
    Ispaniya = 168,
    /// <summary>Италия.</summary>
    Italiya = 169,
    /// <summary>Республика Кипр.</summary>
    RespublikaKipr = 170,
    /// <summary>Португалия.</summary>
    Portugaliya = 171,
    /// <summary>Устаревший дубликат «Франция» (156); не использовать.</summary>
    [Obsolete("Дубликат Frantsiya (156) в справочнике КогдаИгры")]
    FrantsiyaObsolete = 172,
    /// <summary>Израиль.</summary>
    Izrail = 173,
    /// <summary>Брянская область.</summary>
    BryanskayaOblast = 174,
}
