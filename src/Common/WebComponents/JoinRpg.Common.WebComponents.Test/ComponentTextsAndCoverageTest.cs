using Microsoft.AspNetCore.Components;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Храповик стандартов 23 (тексты — русские и переопределяемые) и 25 (тест и демо у каждого
/// публичного компонента) из <c>STANDARDS.md</c>. Проверяется только то, что ловится текстовым
/// разбором; остальное остаётся ревьюеру. Новые нарушения запрещены, а списки исключений только
/// сокращаются: исправили компонент — уберите строку из исключений, иначе тест тоже упадёт.
/// Исключения — по одному на строку и по алфавиту, чтобы параллельные PR не конфликтовали.
/// </summary>
public class ComponentTextsAndCoverageTest
{
    private const string PackageFolder = "src/Common/WebComponents/JoinRpg.Common.WebComponents";
    private const string TestFolder = "src/Common/WebComponents/JoinRpg.Common.WebComponents.Test";
    private const string BookFolder = "src/Common/WebComponents/JoinRpg.Common.WebComponentBook.Client";
    private const string ThisTestFile = "ComponentTextsAndCoverageTest.cs";

    /// <summary>Публичные компоненты без bUnit-теста (стандарт 25).</summary>
    private static readonly string[] ComponentsWithoutTest =
    [
        "AutoConfirmDialog",
        "JoinAvatar",
        "JoinMenuHeader",
        "JoinMessageIcon",
        "Tooltip",
        "VersionPanel",
    ];

    /// <summary>Публичные компоненты без демо в ComponentBook (стандарт 25).</summary>
    private static readonly string[] ComponentsWithoutDemo =
    [
        "AutoConfirmDialog",
        "JoinAdminAuthorizeView",
        "JoinInteractiveGate",
        "JoinMessageIcon",
    ];

    /// <summary>
    /// Литеральные <c>aria-label</c>, <c>title</c>, <c>placeholder</c>, <c>alt</c> с латиницей
    /// (стандарт 23). Формат: <c>файл: атрибут="значение"</c>.
    /// </summary>
    private static readonly string[] LatinAttributeExceptions =
    [
    ];

    /// <summary>
    /// Нарушения типографики в кириллических текстах (стандарт 23): «...» вместо «…», прямые
    /// кавычки вместо «ёлочек», «ее» без ё (там, где без ё возможно неверное прочтение).
    /// Формат: <c>файл: нарушение</c>.
    /// </summary>
    private static readonly string[] TypographyExceptions =
    [
    ];

    /// <summary>
    /// Латинский текст прямо в разметке (стандарт 23). Формат: <c>файл: текст</c>. Постоянные
    /// исключения помечены комментарием с причиной.
    /// </summary>
    private static readonly string[] LatinMarkupTextExceptions =
    [
        // Подписи JoinSupportInfoPanel — имена полей, по которым ищут в логах; не переводятся. В #6468 решено
        // про Referer и Podname, ActivityId и RequestId — по аналогии.
        "JoinSupportInfoPanel.razor: ActivityId",
        "JoinSupportInfoPanel.razor: Podname",
        "JoinSupportInfoPanel.razor: Referer",
        "JoinSupportInfoPanel.razor: RequestId",
    ];

    /// <summary>
    /// Файлы с русским текстом прямо в разметке (в текстовых узлах, значениях атрибутов и параметров),
    /// который должен заменяться параметром (стандарт 23): заглушки, плейсхолдеры, подписи по умолчанию.
    /// Исключение — на весь файл: исправленный файл убирается из списка целиком.
    /// </summary>
    private static readonly string[] HardcodedMarkupTextFiles =
    [
        "JoinAdminAuthorizeView.razor",
        "JoinDotsMenu.razor",
        "JoinEmailLink.razor",
        "JoinLiveJournalLink.razor",
        "JoinMoveControl.razor",
        "JoinPager.razor",
        "JoinPhoneLink.razor",
        "JoinTelegramLink.razor",
        "JoinUserLinkEditor.razor",
        "JoinVkLink.razor",
        "TimeZoneSelector.razor",
        "TypedSelector.razor",
    ];

    /// <summary>
    /// Файлы с русским текстом прямо в разметке, который и не должен заменяться (стандарт 23): текст —
    /// часть смысла компонента, а не заглушка. Причина — в комментарии у строки.
    /// </summary>
    private static readonly string[] FixedMarkupTextFiles =
    [
        "JoinEventTime.razor", // Относительное время («вчера», «5 минут назад») — это и есть вывод компонента.
        "JoinSupportInfoPanel.razor", // Подписи данных для техподдержки — фиксированный формат.
        "VersionPanel.razor", // Подписи «Версия» и «Коммит» — фиксированный формат.
    ];

    private static readonly string RepositoryRoot = RepositoryLocator.FindRoot();

    private static readonly IReadOnlyList<SourceFile> PackageSources = ReadSources(PackageFolder, ".razor", ".cs");

    private static readonly IReadOnlyList<string> PublicComponents = typeof(JoinButton).Assembly
        .GetExportedTypes()
        .Where(type => !type.IsAbstract && typeof(IComponent).IsAssignableFrom(type))
        // Наследник со старым именем на один выпуск (стандарт 27) — тест и демо есть у компонента под новым именем.
        .Where(type => !type.IsDefined(typeof(ObsoleteAttribute), inherit: false))
        .Select(type => type.IsGenericType ? type.Name[..type.Name.IndexOf('`')] : type.Name)
        .Distinct()
        .Order(StringComparer.Ordinal)
        .ToList();

    [Fact]
    public void ExceptionListsAreSorted()
    {
        foreach (var list in new[]
                 {
                     ComponentsWithoutTest, ComponentsWithoutDemo, LatinAttributeExceptions,
                     TypographyExceptions, LatinMarkupTextExceptions, HardcodedMarkupTextFiles, FixedMarkupTextFiles,
                 })
        {
            list.ShouldBe(list.Order(StringComparer.Ordinal).Distinct(), "Списки исключений — по алфавиту и без повторов.");
        }
    }

    [Fact]
    public void EveryPublicComponentHasTest()
    {
        var tests = ReadSources(TestFolder, ".cs", ".razor")
            .Where(source => source.Path != $"{TestFolder}/{ThisTestFile}")
            // В храповике класса корня рецепты рендера есть у всех компонентов — это не тест контракта компонента.
            .Where(source => source.Path != $"{TestFolder}/{nameof(ComponentRootClassTest)}.cs")
            .ToList();

        CheckCoverage(tests, ComponentsWithoutTest, "bUnit-теста",
            "Добавьте тест контракта и поведения компонента в JoinRpg.Common.WebComponents.Test");
    }

    [Fact]
    public void EveryPublicComponentHasDemo()
    {
        var demos = ReadSources(BookFolder, ".razor");

        CheckCoverage(demos, ComponentsWithoutDemo, "демо в ComponentBook",
            "Покажите компонент в JoinRpg.Common.WebComponentBook.Client/Shared/*Demo.razor");
    }

    [Fact]
    public void AttributeTextsAreNotLatin() =>
        CheckRatchet(
            PackageSources
                .Where(source => source.Path.EndsWith(".razor", StringComparison.Ordinal))
                .SelectMany(source => FindLatinAttributes(source.Text).Select(found => $"{source.Name}: {found}")),
            LatinAttributeExceptions,
            "Литеральные aria-label/title/placeholder/alt пишутся по-русски (стандарт 23)");

    [Fact]
    public void CyrillicTextsFollowTypography() =>
        CheckRatchet(
            PackageSources.SelectMany(source => FindTypographyViolations(source.Text).Select(found => $"{source.Name}: {found}")),
            TypographyExceptions,
            "В русских текстах — «…», а не «...»; кавычки-«ёлочки», а не прямые; ё в «её» — без неё возможно неверное прочтение (стандарт 23)");

    [Fact]
    public void MarkupTextsAreNotLatin() =>
        CheckRatchet(
            PackageSources
                .Where(source => source.Path.EndsWith(".razor", StringComparison.Ordinal))
                .SelectMany(source => FindMarkupTexts(source.Text)
                    .Where(text => !text.Any(IsCyrillic) && LatinWords(text).Any())
                    .Select(text => $"{source.Name}: {text}")),
            LatinMarkupTextExceptions,
            "Видимый текст в разметке пишется по-русски (стандарт 23)");

    [Fact]
    public void MarkupTextsCanBeOverridden() =>
        CheckRatchet(
            PackageSources
                .Where(source => source.Path.EndsWith(".razor", StringComparison.Ordinal))
                // Любая кириллица в разметке вне @code: текстовые узлы, значения атрибутов и параметров
                // (Placeholder="…", Title="…"), строки в @(...). Всё это — тексты, которые надо уметь заменить.
                .Where(source => RemoveDirectives(RemoveCodeBlocks(source.Text)).Any(IsCyrillic))
                .Select(source => source.Name),
            [.. HardcodedMarkupTextFiles, .. FixedMarkupTextFiles],
            "Русский текст прямо в разметке: текст по умолчанию должен заменяться параметром (стандарт 23). "
            + "Вынесите его в параметр со значением по умолчанию, а если текст и не должен заменяться — "
            + "добавьте файл в FixedMarkupTextFiles с причиной");

    private static void CheckCoverage(IReadOnlyList<SourceFile> sources, string[] exceptions, string what, string advice)
    {
        var uncovered = PublicComponents
            .Where(component => !sources.Any(source => MentionsComponent(source.Text, component)))
            .ToList();

        CheckRatchet(uncovered, exceptions, $"Публичные компоненты без {what} (стандарт 25). {advice}");

        var unknown = exceptions.Where(name => !PublicComponents.Contains(name)).ToList();
        unknown.ShouldBeEmpty($"Этих публичных компонентов больше нет — уберите их из исключений:{Environment.NewLine}{string.Join(Environment.NewLine, unknown)}");
    }

    private static void CheckRatchet(IEnumerable<string> found, string[] exceptions, string rule)
    {
        var actual = found.Distinct().Order(StringComparer.Ordinal).ToList();

        var offenders = actual.Except(exceptions).ToList();
        offenders.ShouldBeEmpty($"{rule}. Нарушители:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");

        var stale = exceptions.Except(actual).ToList();
        stale.ShouldBeEmpty($"Эти нарушения уже исправлены — уберите их из исключений:{Environment.NewLine}{string.Join(Environment.NewLine, stale)}");
    }

    /// <summary>Тег <c>&lt;X</c>, параметр типа <c>&lt;X&gt;</c> или <c>typeof(X)</c> — целым словом.</summary>
    private static bool MentionsComponent(string text, string component) =>
        ContainsWord(text, "<" + component) || ContainsWord(text, "typeof(" + component);

    private static bool ContainsWord(string text, string prefix)
    {
        for (var index = text.IndexOf(prefix, StringComparison.Ordinal);
             index >= 0;
             index = text.IndexOf(prefix, index + 1, StringComparison.Ordinal))
        {
            var end = index + prefix.Length;
            if (end == text.Length || !IsIdentifierChar(text[end]))
            {
                return true;
            }
        }

        return false;
    }

    private static readonly string[] TextAttributes = ["aria-label", "title", "placeholder", "alt"];

    private static IEnumerable<string> FindLatinAttributes(string text)
    {
        foreach (var attribute in TextAttributes)
        {
            var marker = attribute + "=\"";
            for (var index = text.IndexOf(marker, StringComparison.Ordinal);
                 index >= 0;
                 index = text.IndexOf(marker, index + 1, StringComparison.Ordinal))
            {
                if (index > 0 && !char.IsWhiteSpace(text[index - 1]))
                {
                    continue;
                }

                var start = index + marker.Length;
                var end = text.IndexOf('"', start);
                var value = end < 0 ? text[start..] : text[start..end];
                if (!value.Contains('@') && LatinWords(value).Any())
                {
                    yield return $"{attribute}=\"{value}\"";
                }
            }
        }
    }

    /// <summary>
    /// Слова, в которых ё обязательна: без неё возможно неверное прочтение. Ё пишется выборочно,
    /// поэтому «идет», «еще» сюда не входят — их читают однозначно.
    /// </summary>
    private static readonly string[] WordsWithYo = ["Ее", "ее"];

    private static IEnumerable<string> FindTypographyViolations(string text)
    {
        var lines = text.Split('\n')
            .Where(line => line.Any(IsCyrillic))
            // Язык сообщений об устаревании и исключений — забота стандарта 24 и ревьюера.
            .Where(line => !line.Contains("Obsolete(", StringComparison.Ordinal)
                           && !line.Contains("Exception(", StringComparison.Ordinal));

        foreach (var line in lines)
        {
            if (line.Contains("...", StringComparison.Ordinal))
            {
                yield return "«...» вместо «…»";
            }

            if (HasStraightQuoteNearCyrillic(line))
            {
                yield return "прямые кавычки вместо «ёлочек»";
            }

            foreach (var word in Words(line).Where(word => WordsWithYo.Contains(word)))
            {
                yield return $"«{word}» без ё";
            }
        }
    }

    private static bool HasStraightQuoteNearCyrillic(string line)
    {
        foreach (var quote in new[] { "\\\"", "&quot;" })
        {
            for (var index = line.IndexOf(quote, StringComparison.Ordinal);
                 index >= 0;
                 index = line.IndexOf(quote, index + 1, StringComparison.Ordinal))
            {
                var end = index + quote.Length;
                if ((index > 0 && IsCyrillic(line[index - 1])) || (end < line.Length && IsCyrillic(line[end])))
                {
                    return true;
                }
            }
        }

        return false;
    }

    /// <summary>
    /// Текстовые узлы разметки — то, что между <c>&gt;</c> и <c>&lt;</c> вне блока <c>@code</c>,
    /// без <c>@</c>-выражений. Эвристика: точный разбор Razor здесь не нужен.
    /// </summary>
    private static IEnumerable<string> FindMarkupTexts(string text)
    {
        var markup = RemoveDirectives(RemoveCodeBlocks(text));
        var position = 0;
        while (true)
        {
            var start = markup.IndexOf('>', position);
            if (start < 0)
            {
                yield break;
            }

            var end = markup.IndexOf('<', start + 1);
            if (end < 0)
            {
                yield break;
            }

            var node = string.Join(' ', markup[(start + 1)..end]
                .Split('\n')
                .Select(line => line.Trim())
                .Where(IsTextLine)
                .SelectMany(line => line.Split((char[])[' ', '\t'], StringSplitOptions.RemoveEmptyEntries))
                .Where(word => !word.Contains('@')));
            if (node.Any(char.IsLetter))
            {
                yield return node;
            }

            position = end;
        }
    }

    private static readonly string[] CodeKeywords = ["break;", "else", "return;"];

    private static readonly string[] CodeLinePrefixes = ["case ", "default:"];

    /// <summary>
    /// Строка между тегами — текст, а не код: кириллица в ней есть всегда только в тексте
    /// (или в строковом литерале, что для стандарта 23 то же самое), а латиница — если в строке
    /// нет пунктуации C#.
    /// </summary>
    private static bool IsTextLine(string line) =>
        line.Any(IsCyrillic)
        || (!line.StartsWith('@')
            && !CodeKeywords.Contains(line)
            && !CodeLinePrefixes.Any(prefix => line.StartsWith(prefix, StringComparison.Ordinal))
            && line.IndexOfAny(['(', ')', '{', '}', ';', '=', '"']) < 0);

    private static readonly string[] Directives =
    [
        "@attribute", "@implements", "@inherits", "@inject", "@layout", "@namespace", "@page", "@rendermode",
        "@typeparam", "@using",
    ];

    private static string RemoveDirectives(string text) =>
        string.Join('\n', text.Split('\n')
            .Select(line => Directives.Any(directive => line.TrimStart().StartsWith(directive + " ", StringComparison.Ordinal)) ? "" : line));

    private static string RemoveCodeBlocks(string text)
    {
        foreach (var keyword in new[] { "@code", "@functions" })
        {
            var index = text.IndexOf(keyword, StringComparison.Ordinal);
            while (index >= 0)
            {
                var open = text.IndexOf('{', index);
                if (open < 0)
                {
                    break;
                }

                var depth = 0;
                var close = open;
                for (; close < text.Length; close++)
                {
                    depth += text[close] switch { '{' => 1, '}' => -1, _ => 0 };
                    if (depth == 0)
                    {
                        break;
                    }
                }

                text = text[..index] + text[Math.Min(close + 1, text.Length)..];
                index = text.IndexOf(keyword, index, StringComparison.Ordinal);
            }
        }

        return text;
    }

    private static IEnumerable<string> LatinWords(string text) =>
        Words(text).Where(word => word.Length >= 3 && word.All(char.IsAsciiLetter));

    private static IEnumerable<string> Words(string text)
    {
        var start = -1;
        for (var index = 0; index <= text.Length; index++)
        {
            var isLetter = index < text.Length && char.IsLetter(text[index]);
            if (isLetter && start < 0)
            {
                start = index;
            }
            else if (!isLetter && start >= 0)
            {
                yield return text[start..index];
                start = -1;
            }
        }
    }

    private static bool IsCyrillic(char c) => c is >= 'А' and <= 'я' or 'Ё' or 'ё';

    private static bool IsIdentifierChar(char c) => char.IsLetterOrDigit(c) || c == '_';

    private sealed record SourceFile(string Path, string Name, string Text);

    /// <summary>Файлы папки без <c>obj/</c> и <c>bin/</c>, с вырезанными комментариями.</summary>
    private static List<SourceFile> ReadSources(string folder, params string[] extensions) =>
        Directory
            .EnumerateFiles(Path.Combine(RepositoryRoot, folder), "*", SearchOption.AllDirectories)
            .Where(path => extensions.Contains(Path.GetExtension(path), StringComparer.OrdinalIgnoreCase))
            .Select(path => Path.GetRelativePath(RepositoryRoot, path).Replace('\\', '/'))
            .Where(path => !path.Contains("/obj/", StringComparison.Ordinal) && !path.Contains("/bin/", StringComparison.Ordinal))
            .Select(path => new SourceFile(
                path,
                path[(folder.Length + 1)..],
                StripComments(File.ReadAllText(Path.Combine(RepositoryRoot, path)))))
            .ToList();

    /// <summary>
    /// Вырезает <c>@* *@</c>, <c>&lt;!-- --&gt;</c>, <c>/* */</c> и <c>//</c> до конца строки
    /// (кроме <c>://</c> в адресах), сохраняя переводы строк.
    /// </summary>
    private static string StripComments(string text)
    {
        text = RemoveDelimited(text, "@*", "*@");
        text = RemoveDelimited(text, "<!--", "-->");
        text = RemoveDelimited(text, "/*", "*/");

        return string.Join('\n', text.Split('\n').Select(line =>
        {
            for (var index = line.IndexOf("//", StringComparison.Ordinal);
                 index >= 0;
                 index = line.IndexOf("//", index + 2, StringComparison.Ordinal))
            {
                if (index == 0 || line[index - 1] != ':')
                {
                    return line[..index];
                }
            }

            return line;
        }));
    }

    private static string RemoveDelimited(string text, string open, string close)
    {
        var builder = new System.Text.StringBuilder(text.Length);
        var position = 0;
        while (true)
        {
            var start = text.IndexOf(open, position, StringComparison.Ordinal);
            if (start < 0)
            {
                break;
            }

            var end = text.IndexOf(close, start + open.Length, StringComparison.Ordinal);
            end = end < 0 ? text.Length : end + close.Length;
            builder.Append(text, position, start - position);
            builder.Append('\n', text[start..end].Count(c => c == '\n'));
            position = end;
        }

        return builder.Append(text, position, text.Length - position).ToString();
    }
}
