using JoinRpg.DomainTypes.Users;

namespace JoinRpg.DomainTypes.ProjectMetadata;

/// <summary>
/// Что похожее на персональные данные собирает поле, судя по его названию.
/// </summary>
/// <param name="ProfileDuplicates">Данные, которые уже есть в профиле игрока.</param>
/// <param name="Medical">Медицинские данные (пищевые ограничения и аллергии сюда не входят).</param>
/// <param name="PersonalDataConsent">Галочка согласия на обработку персональных данных.</param>
public record FieldNameSensitiveData(
    IReadOnlyCollection<UserProfileItemType> ProfileDuplicates,
    bool Medical,
    bool PersonalDataConsent)
{
    public bool IsEmpty => ProfileDuplicates.Count == 0 && !Medical && !PersonalDataConsent;
}

/// <summary>
/// Эвристика по названию поля: не дублирует ли поле профиль игрока и не собирает ли медицинские данные.
/// </summary>
/// <remarks>
/// Правила выведены из названий полей на проде (#6369). Это подсказка мастеру, а не запрет, поэтому
/// ошибиться в сторону молчания лучше, чем шуметь на игровых полях: «Возраст персонажа», «Статус крови»,
/// «Колдомедицина», «Экстренный контакт» и пищевые аллергии не должны срабатывать.
/// </remarks>
public static class FieldNameSensitiveDataClassifier
{
    private static readonly UserProfileItemType[] AllContacts =
        [UserProfileItemType.Phone, UserProfileItemType.Telegram, UserProfileItemType.Vkontakte];

    public static FieldNameSensitiveData Classify(string fieldName)
    {
        var words = SplitWords(fieldName);
        return new FieldNameSensitiveData(GetProfileDuplicates(words), IsMedical(words), IsPersonalDataConsent(words));
    }

    private static List<string> SplitWords(string fieldName)
    {
        var words = new List<string>();
        var current = new System.Text.StringBuilder();
        foreach (var c in fieldName.ToLowerInvariant().Replace('ё', 'е'))
        {
            if (char.IsLetterOrDigit(c))
            {
                _ = current.Append(c);
            }
            else if (current.Length > 0)
            {
                words.Add(current.ToString());
                _ = current.Clear();
            }
        }
        if (current.Length > 0)
        {
            words.Add(current.ToString());
        }
        return words;
    }

    private static bool Has(IReadOnlyList<string> words, params string[] prefixes)
        => words.Any(w => prefixes.Any(p => w.StartsWith(p, StringComparison.Ordinal)));

    private static bool HasExact(IReadOnlyList<string> words, params string[] exact) => words.Any(exact.Contains);

    /// <summary>Два слова подряд: «дата рождения», «группа крови».</summary>
    private static bool HasPair(IReadOnlyList<string> words, string first, string second)
        => words.Zip(words.Skip(1)).Any(p => p.First.StartsWith(first, StringComparison.Ordinal) && p.Second.StartsWith(second, StringComparison.Ordinal));

    /// <summary>Два коротких слова подряд целиком: «ф. и. о.», «в контакте».</summary>
    private static bool HasExactPair(IReadOnlyList<string> words, string first, string second)
        => words.Zip(words.Skip(1)).Any(p => p.First == first && p.Second == second);

    /// <summary>Поле про персонажа — игровые данные, не профиль и не здоровье игрока.</summary>
    private static bool IsAboutCharacter(IReadOnlyList<string> words)
        => Has(words, "персонаж") || HasExact(words, "героя", "роли");

    private static IReadOnlyCollection<UserProfileItemType> GetProfileDuplicates(IReadOnlyList<string> words)
    {
        // «Истинное имя» — тоже игровое.
        if (IsAboutCharacter(words) || Has(words, "истинн"))
        {
            return [];
        }

        // Экстренный контакт, родители, ребёнок, команда — данные других людей, их в профиле игрока нет.
        // «Команды», но не «командир» и не «связь с командой мастеров» — там контакт самого игрока.
        if (Has(words, "экстренн", "чрезвычайн", "родител", "представител", "ребен", "сопровожд")
            || HasExact(words, "чп", "дети", "детей", "команда", "команды", "команде", "команду"))
        {
            return [];
        }

        var result = new HashSet<UserProfileItemType>();

        // «Фамилиар» — игровое существо, не фамилия.
        var surname = words.Any(w => w.StartsWith("фамили", StringComparison.Ordinal) && !w.StartsWith("фамилиар", StringComparison.Ordinal));
        if (HasExact(words, "фио") || HasExactPair(words, "ф", "и") || surname || Has(words, "отчеств")
            || (HasExact(words, "имя", "имена") && Has(words, "игрок", "реальн", "паспорт")))
        {
            result.Add(UserProfileItemType.RealName);
        }

        if (Has(words, "паспорт"))
        {
            result.Add(UserProfileItemType.Passport);
        }

        if (Has(words, "прописк") || (Has(words, "адрес") && Has(words, "регистрац")))
        {
            result.Add(UserProfileItemType.RegistrationAddress);
        }

        if (HasPair(words, "дат", "рождени") || HasPair(words, "год", "рождени")
            || (Has(words, "возраст") && (Has(words, "игрок") || HasExact(words, "ваш"))))
        {
            result.Add(UserProfileItemType.BirthDate);
        }

        if (Has(words, "телефон") || HasExact(words, "тел"))
        {
            result.Add(UserProfileItemType.Phone);
        }

        // «Подписались на телеграм-канал?» — не про контакт игрока.
        if ((Has(words, "telegram", "телеграм") || HasExact(words, "тг", "tg")) && !Has(words, "канал", "чат"))
        {
            result.Add(UserProfileItemType.Telegram);
        }

        if (HasExact(words, "вк", "vk", "vkontakte") || Has(words, "вконтакт") || HasExactPair(words, "в", "контакте"))
        {
            result.Add(UserProfileItemType.Vkontakte);
        }

        // «Контакты», «Контактные данные», «Способ связи» — без уточнения, значит всё сразу.
        // «Уровень контактности», «степень контакта», «контактные линзы» — не про связь.
        if ((HasExact(words, "контакты", "контактные", "контактная", "контактный") || HasPair(words, "способ", "связи")
                || HasPair(words, "контакт", "для") || HasPair(words, "средства", "связи"))
            && !Has(words, "линз"))
        {
            result.UnionWith(AllContacts);
        }

        return [.. result.Order()];
    }

    private static bool IsMedical(IReadOnlyList<string> words)
    {
        // «Здоровье персонажа», «Медицинские навыки», «Медицинское образование» (ищут медиков среди игроков),
        // «Лекарственные травы» — не данные о здоровье игрока.
        if (IsAboutCharacter(words) || Has(words, "навык", "умени", "образовани", "травян") || HasExact(words, "трава", "травы", "трав"))
        {
            return false;
        }

        // «Медицинские …» и «медицина», но не «колдомедицина» — проверяем начало слова.
        // «Болезненные темы» — про игру, а не про здоровье.
        var strong = Has(words, "медицин", "хронич", "заболеван", "здоровь", "диагноз", "лекарств", "инвалид")
            || words.Any(w => w.StartsWith("болезн", StringComparison.Ordinal) && !w.StartsWith("болезнен", StringComparison.Ordinal))
            || HasExact(words, "омс", "дмс") || HasPair(words, "полис", "омс")
            || HasPair(words, "групп", "крови");

        if (strong)
        {
            return true;
        }

        // «Пищевые противопоказания» собирают для кухни — это можно.
        return Has(words, "противопоказ") && !Has(words, "пищев");
    }

    private static bool IsPersonalDataConsent(IReadOnlyList<string> words)
        => Has(words, "согласи", "согласен", "согласна") && Has(words, "обработк");
}
