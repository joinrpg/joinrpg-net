using System.Text;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Храповик стандартов оформления компонентов (STANDARDS.md, пункты 1, 3, 4, 5): текстовый разбор
/// <c>*.razor</c> и <c>*.razor.css</c> пакета. Новые нарушения запрещены, а список исключений
/// только сокращается: когда компонент приведён к стандарту, его файл надо убрать из исключений —
/// иначе тест тоже упадёт. Исключение снимается в PR по issue компонента.
/// </summary>
/// <remarks>
/// Разбор грубый, это не парсер CSS и Razor. Комментарии (<c>/* */</c>, <c>@* *@</c>, <c>&lt;!-- --&gt;</c>)
/// перед разбором вырезаются — пометки «значения из Bootstrap 3» в них законны.
/// </remarks>
public class ComponentMarkupFollowsStandardsTest
{
    private const string PackageFolder = "src/Common/WebComponents/JoinRpg.Common.WebComponents";

    /// <summary>Файл пакета (путь от папки пакета), которому пока разрешено нарушать стандарт.</summary>
    /// <param name="File">Путь от папки пакета, через <c>/</c>.</param>
    /// <param name="Issue">Issue компонента, в котором нарушение будет исправлено.</param>
    private sealed record Exemption(string File, string Issue);

    // Списки исключений — по одному файлу на строку и по алфавиту: PR компонентов вычёркивают
    // свои строки параллельно и не должны конфликтовать.

    private static readonly Exemption[] NoBootstrapClassesExemptions =
    [
        new("JoinButtonGroup.razor.css", "#6542"),
    ];

    private static readonly Exemption[] NoBareElementSelectorsExemptions =
    [
        new("EnumSelector.razor.css", "#6589"),
        new("JoinBadge.razor.css", "#6560"),
        new("JoinInputNumber.razor.css", "#6541"),
        new("JoinPasswordInput.razor.css", "#6541"),
        new("JoinRpgDatePicker.razor.css", "#6568"),
        new("JoinRpgTimePicker.razor.css", "#6568"),
        new("JoinTextArea.razor.css", "#6572"),
        new("JoinTextInput.razor.css", "#6541"),
    ];

    private static readonly Exemption[] NoLiteralColorsExemptions =
    [
        new("Badges/PrintableBadge.razor.css", "#6581"),
        new("Dialog/JoinDialog.razor.css", "#6544"),
        new("EnumSelector.razor.css", "#6589"),
        new("JoinAvatar.razor", "#6559"),
        new("JoinBadge.razor.css", "#6560"),
        new("JoinCollapsePanel.razor.css", "#6580"),
        new("JoinDescription.razor.css", "#6575"),
        new("JoinDropdownButton.razor.css", "#6587"),
        new("JoinInputNumber.razor.css", "#6541"),
        new("JoinItemListPanel.razor.css", "#6576"),
        new("JoinPager.razor.css", "#6578"),
        new("JoinPanel.razor.css", "#6580"),
        new("JoinPasswordInput.razor.css", "#6541"),
        new("JoinRpgDatePicker.razor.css", "#6568"),
        new("JoinRpgTimePicker.razor.css", "#6568"),
        new("JoinTable.razor.css", "#6579"),
        new("JoinTextArea.razor.css", "#6572"),
        new("JoinTextInput.razor.css", "#6541"),
        new("Tooltip.razor.css", "#6565"),
        new("TypedSelector.razor.css", "#6593"),
    ];

    private static readonly Exemption[] NoStaticInlineStylesExemptions =
    [
        new("JoinAvatar.razor", "#6559"),
    ];

    private sealed record Violation(string File, int Line, string Detail);

    private sealed record Rule(
        int Standard,
        string Title,
        string Advice,
        Func<SourceFile, IEnumerable<Violation>> Find,
        Exemption[] Exemptions);

    private static readonly Rule[] Rules =
    [
        new(1, "Без Bootstrap 3",
            "Не выводите и не стилизуйте классы Bootstrap 3 — заведите свой класс join-* и scoped CSS.",
            FindBootstrapClasses, NoBootstrapClassesExemptions),
        new(3, "Стабильный класс вместо селектора по тегу",
            "Не пишите голых селекторов элементов в scoped CSS — повесьте на элемент класс join-* и стилизуйте его.",
            FindBareElementSelectors, NoBareElementSelectorsExemptions),
        new(4, "Цвета — только из палитры",
            "Берите цвет из переменной --join-* (css/variations.css), без литерального фолбэка; нужного цвета нет — добавьте переменную.",
            FindLiteralColors, NoLiteralColorsExemptions),
        new(5, "Без inline-стилей для статического оформления",
            "Постоянное оформление — в scoped CSS; style=\"…\" только для значений, вычисляемых из параметров.",
            FindStaticInlineStyles, NoStaticInlineStylesExemptions),
    ];

    private static readonly IReadOnlyList<SourceFile> Sources = ReadSources();

    public static TheoryData<int> Standards => [.. Rules.Select(rule => rule.Standard)];

    [Theory]
    [MemberData(nameof(Standards))]
    public void NoNewViolations(int standard)
    {
        var rule = Rules.Single(r => r.Standard == standard);

        var offenders = Sources
            .Where(source => !rule.Exemptions.Any(e => e.File == source.Path))
            .SelectMany(rule.Find)
            .Select(v => $"{PackageFolder}/{v.File}:{v.Line}: {v.Detail}")
            .ToList();

        offenders.ShouldBeEmpty(
            $"Нарушен стандарт {rule.Standard} «{rule.Title}» (STANDARDS.md). {rule.Advice}{Environment.NewLine}"
            + $"Нарушители:{Environment.NewLine}{string.Join(Environment.NewLine, offenders)}");
    }

    [Theory]
    [MemberData(nameof(Standards))]
    public void ExemptFilesStillViolate(int standard)
    {
        var rule = Rules.Single(r => r.Standard == standard);

        var stale = rule.Exemptions
            .Where(e => !Sources.Any(source => source.Path == e.File && rule.Find(source).Any()))
            .Select(e => $"{e.File} ({e.Issue})")
            .ToList();

        stale.ShouldBeEmpty(
            $"Эти файлы уже соответствуют стандарту {rule.Standard} «{rule.Title}» (или удалены) — "
            + $"уберите их из исключений:{Environment.NewLine}{string.Join(Environment.NewLine, stale)}");
    }

    [Fact]
    public void ExemptionListsAreSortedAndUnique()
    {
        foreach (var rule in Rules)
        {
            var files = rule.Exemptions.Select(e => e.File).ToList();
            files.ShouldBe(files.Distinct().Order(StringComparer.Ordinal).ToList(),
                $"Исключения стандарта {rule.Standard} держите по одному файлу и по алфавиту — так параллельные PR не конфликтуют.");
        }
    }

    // ---------- Стандарт 1 ----------

    private static readonly string[] BootstrapClasses =
    [
        "active", "badge", "btn", "caret", "control-label", "disabled", "form-control", "form-group",
        "help-block", "hidden", "label", "pagination", "small", "sr-only",
    ];

    private static readonly string[] BootstrapClassPrefixes =
    [
        "alert", "btn-", "col-", "dropdown", "glyphicon", "input-group", "label-", "list-group", "panel",
        "pull-", "table", "text-",
    ];

    private static bool IsBootstrapClass(string name)
        => BootstrapClasses.Contains(name, StringComparer.Ordinal)
        || BootstrapClassPrefixes.Any(prefix => name.StartsWith(prefix, StringComparison.Ordinal));

    private static IEnumerable<Violation> FindBootstrapClasses(SourceFile source)
    {
        if (source.IsCss)
        {
            return CssSelectors(source)
                .SelectMany(selector => ClassNamesInSelector(selector.Text)
                    .Where(IsBootstrapClass)
                    .Select(name => new Violation(source.Path, selector.Line, $"селектор «{selector.Text}» стилизует класс Bootstrap «{name}»")));
        }

        return RazorAttributes(source, "class")
            .SelectMany(attribute => attribute.LiteralText
                .Split((char[])[' ', '\t', '\r', '\n'], StringSplitOptions.RemoveEmptyEntries)
                .Where(IsBootstrapClass)
                .Select(name => new Violation(source.Path, attribute.Line, $"class выводит класс Bootstrap «{name}»")));
    }

    private static IEnumerable<string> ClassNamesInSelector(string selector)
    {
        for (var i = 0; i < selector.Length; i++)
        {
            if (selector[i] != '.')
            {
                continue;
            }

            var end = i + 1;
            while (end < selector.Length && IsIdentifierChar(selector[end]))
            {
                end++;
            }

            if (end > i + 1)
            {
                yield return selector[(i + 1)..end];
            }

            i = end - 1;
        }
    }

    // ---------- Стандарт 3 ----------

    private static IEnumerable<Violation> FindBareElementSelectors(SourceFile source)
    {
        if (!source.IsCss)
        {
            yield break;
        }

        // Селектор должен держаться хотя бы за один класс: «a.join-pager__link», «.join-x ::deep input»
        // и «fieldset:disabled .join-x» — можно, «input», «span::after», «textarea[readonly]» — нельзя.
        // Грубо: класс внутри :not(...) тоже засчитывается.
        foreach (var selector in CssSelectors(source))
        {
            foreach (var part in SplitSelectorList(selector.Text))
            {
                if (part.Length > 0 && !ClassNamesInSelector(part).Any())
                {
                    yield return new Violation(source.Path, selector.Line, $"селектор без класса «{part}»");
                }
            }
        }
    }

    /// <summary>Делит список селекторов по запятым верхнего уровня — не внутри <c>:is(a, b)</c>.</summary>
    private static IEnumerable<string> SplitSelectorList(string selectorList)
    {
        var depth = 0;
        var start = 0;
        for (var i = 0; i <= selectorList.Length; i++)
        {
            if (i == selectorList.Length || (selectorList[i] == ',' && depth == 0))
            {
                var part = selectorList[start..i].Trim();
                if (part.Length > 0)
                {
                    yield return part;
                }

                start = i + 1;
            }
            else if (selectorList[i] is '(' or '[')
            {
                depth++;
            }
            else if (selectorList[i] is ')' or ']')
            {
                depth--;
            }
        }
    }

    // ---------- Стандарт 4 ----------

    private static readonly HashSet<string> NamedColors = new(
    [
        "aliceblue", "antiquewhite", "aqua", "aquamarine", "azure", "beige", "bisque", "black", "blanchedalmond",
        "blue", "blueviolet", "brown", "burlywood", "cadetblue", "chartreuse", "chocolate", "coral",
        "cornflowerblue", "cornsilk", "crimson", "cyan", "darkblue", "darkcyan", "darkgoldenrod", "darkgray",
        "darkgreen", "darkgrey", "darkkhaki", "darkmagenta", "darkolivegreen", "darkorange", "darkorchid",
        "darkred", "darksalmon", "darkseagreen", "darkslateblue", "darkslategray", "darkslategrey",
        "darkturquoise", "darkviolet", "deeppink", "deepskyblue", "dimgray", "dimgrey", "dodgerblue", "firebrick",
        "floralwhite", "forestgreen", "fuchsia", "gainsboro", "ghostwhite", "gold", "goldenrod", "gray", "green",
        "greenyellow", "grey", "honeydew", "hotpink", "indianred", "indigo", "ivory", "khaki", "lavender",
        "lavenderblush", "lawngreen", "lemonchiffon", "lightblue", "lightcoral", "lightcyan",
        "lightgoldenrodyellow", "lightgray", "lightgreen", "lightgrey", "lightpink", "lightsalmon",
        "lightseagreen", "lightskyblue", "lightslategray", "lightslategrey", "lightsteelblue", "lightyellow",
        "lime", "limegreen", "linen", "magenta", "maroon", "mediumaquamarine", "mediumblue", "mediumorchid",
        "mediumpurple", "mediumseagreen", "mediumslateblue", "mediumspringgreen", "mediumturquoise",
        "mediumvioletred", "midnightblue", "mintcream", "mistyrose", "moccasin", "navajowhite", "navy", "oldlace",
        "olive", "olivedrab", "orange", "orangered", "orchid", "palegoldenrod", "palegreen", "paleturquoise",
        "palevioletred", "papayawhip", "peachpuff", "peru", "pink", "plum", "powderblue", "purple",
        "rebeccapurple", "red", "rosybrown", "royalblue", "saddlebrown", "salmon", "sandybrown", "seagreen",
        "seashell", "sienna", "silver", "skyblue", "slateblue", "slategray", "slategrey", "snow", "springgreen",
        "steelblue", "tan", "teal", "thistle", "tomato", "turquoise", "violet", "wheat", "white", "whitesmoke",
        "yellow", "yellowgreen",
    ], StringComparer.OrdinalIgnoreCase);

    private static readonly string[] ColorFunctions = ["rgb", "rgba", "hsl", "hsla", "hwb", "lab", "lch", "oklab", "oklch", "color"];

    private static IEnumerable<Violation> FindLiteralColors(SourceFile source)
    {
        if (source.IsCss)
        {
            return CssDeclarations(source)
                .SelectMany(declaration => LiteralColorsIn(declaration.Value)
                    .Select(color => new Violation(source.Path, declaration.Line, $"литеральный цвет «{color}» в «{declaration.Text}»")));
        }

        return RazorAttributes(source, "style")
            .SelectMany(attribute => LiteralColorsIn(attribute.LiteralText)
                .Select(color => new Violation(source.Path, attribute.Line, $"литеральный цвет «{color}» в style")));
    }

    private static IEnumerable<string> LiteralColorsIn(string value)
    {
        var i = 0;
        while (i < value.Length)
        {
            if (value[i] == '#')
            {
                var end = i + 1;
                while (end < value.Length && Uri.IsHexDigit(value[end]))
                {
                    end++;
                }

                var digits = end - i - 1;
                if (digits is 3 or 4 or 6 or 8 && (end == value.Length || !IsIdentifierChar(value[end])))
                {
                    yield return value[i..end];
                }

                i = end;
                continue;
            }

            if (IsIdentifierChar(value[i]))
            {
                var end = i;
                while (end < value.Length && IsIdentifierChar(value[end]))
                {
                    end++;
                }

                var word = value[i..end];
                var isFunction = end < value.Length && value[end] == '(';
                if (isFunction ? ColorFunctions.Contains(word, StringComparer.OrdinalIgnoreCase) : NamedColors.Contains(word))
                {
                    yield return isFunction ? word + "(" : word;
                }

                i = end;
                continue;
            }

            i++;
        }
    }

    // ---------- Стандарт 5 ----------

    private static IEnumerable<Violation> FindStaticInlineStyles(SourceFile source)
    {
        if (source.IsCss)
        {
            return [];
        }

        // Грубая эвристика: каждое объявление style должно содержать вычисляемое @-выражение.
        return RazorAttributes(source, "style")
            .SelectMany(attribute => attribute.ValueWithExpressionMarkers
                .Split(';')
                .Select(declaration => declaration.Trim())
                .Where(declaration => declaration.Length > 0 && !declaration.Contains('@'))
                .Select(declaration => new Violation(source.Path, attribute.Line, $"статический inline-стиль «{declaration}»")));
    }

    // ---------- Разбор CSS ----------

    private sealed record CssSelector(string Text, int Line);

    private sealed record CssDeclaration(string Text, string Value, int Line);

    private static List<CssSelector> CssSelectors(SourceFile source)
        => ParseCss(source).Selectors;

    private static List<CssDeclaration> CssDeclarations(SourceFile source)
        => ParseCss(source).Declarations;

    private enum CssBlock
    {
        /// <summary>Тело правила или at-правила с объявлениями.</summary>
        Declarations,

        /// <summary>At-правило с вложенными правилами (@media, @supports…).</summary>
        NestedRules,

        /// <summary>@keyframes: внутри шаги анимации, а не селекторы.</summary>
        Keyframes,
    }

    private static readonly string[] NestedRuleAtRules = ["@media", "@supports", "@container", "@layer", "@document", "@scope"];

    private static (List<CssSelector> Selectors, List<CssDeclaration> Declarations) ParseCss(SourceFile source)
    {
        var text = source.Text;
        var selectors = new List<CssSelector>();
        var declarations = new List<CssDeclaration>();
        var blocks = new Stack<CssBlock>();
        var segmentStart = 0;

        for (var i = 0; i < text.Length; i++)
        {
            switch (text[i])
            {
                case '{':
                    var prelude = Segment(text, segmentStart, i);
                    var parent = blocks.TryPeek(out var top) ? top : CssBlock.NestedRules;
                    CssBlock block;
                    if (prelude.Text.StartsWith('@'))
                    {
                        // @media, @supports и т. п. содержат правила; @font-face, @page, @property — объявления.
                        block = prelude.Text.Contains("keyframes", StringComparison.OrdinalIgnoreCase)
                            ? CssBlock.Keyframes
                            : NestedRuleAtRules.Any(rule => prelude.Text.StartsWith(rule, StringComparison.OrdinalIgnoreCase))
                                ? CssBlock.NestedRules
                                : CssBlock.Declarations;
                    }
                    else
                    {
                        // Шаги анимации (from, to, 50%) — не селекторы.
                        if (parent != CssBlock.Keyframes && prelude.Text.Length > 0)
                        {
                            selectors.Add(new CssSelector(prelude.Text, source.LineOf(prelude.Offset)));
                        }

                        block = CssBlock.Declarations;
                    }

                    blocks.Push(block);
                    segmentStart = i + 1;
                    break;
                case ';':
                case '}':
                    if (blocks.TryPeek(out var current) && current == CssBlock.Declarations)
                    {
                        var declaration = Segment(text, segmentStart, i);
                        var colon = declaration.Text.IndexOf(':');
                        if (colon > 0)
                        {
                            declarations.Add(new CssDeclaration(
                                declaration.Text, declaration.Text[(colon + 1)..].Trim(), source.LineOf(declaration.Offset)));
                        }
                    }

                    if (text[i] == '}')
                    {
                        blocks.TryPop(out _);
                    }

                    segmentStart = i + 1;
                    break;
            }
        }

        return (selectors, declarations);
    }

    private static (string Text, int Offset) Segment(string text, int start, int end)
    {
        var offset = start;
        while (offset < end && char.IsWhiteSpace(text[offset]))
        {
            offset++;
        }

        return (text[offset..end].Trim(), offset);
    }

    // ---------- Разбор атрибутов Razor ----------

    /// <summary>Значение атрибута разметки.</summary>
    /// <param name="Line">Строка, на которой начинается атрибут.</param>
    /// <param name="LiteralText">Литеральные части значения и строковые литералы из @-выражений, через пробел.</param>
    /// <param name="ValueWithExpressionMarkers">Значение, в котором каждое @-выражение заменено символом <c>@</c>.</param>
    private sealed record RazorAttribute(int Line, string LiteralText, string ValueWithExpressionMarkers);

    private static IEnumerable<RazorAttribute> RazorAttributes(SourceFile source, string name)
    {
        var text = source.Text;
        var marker = name + "=";
        var index = text.IndexOf(marker, StringComparison.Ordinal);
        while (index >= 0)
        {
            var valueStart = index + marker.Length;
            if (index > 0 && char.IsWhiteSpace(text[index - 1])
                && valueStart < text.Length && text[valueStart] is '"' or '\'')
            {
                yield return ReadAttributeValue(source, index, valueStart);
            }

            index = text.IndexOf(marker, index + marker.Length, StringComparison.Ordinal);
        }
    }

    private static RazorAttribute ReadAttributeValue(SourceFile source, int attributeStart, int quoteIndex)
    {
        var text = source.Text;
        var quote = text[quoteIndex];
        var literal = new StringBuilder();
        var withMarkers = new StringBuilder();
        var i = quoteIndex + 1;

        while (i < text.Length && text[i] != quote)
        {
            if (text[i] != '@')
            {
                _ = literal.Append(text[i]);
                _ = withMarkers.Append(text[i]);
                i++;
                continue;
            }

            if (i + 1 < text.Length && text[i + 1] == '@')
            {
                _ = literal.Append('@');
                _ = withMarkers.Append('@');
                i += 2;
                continue;
            }

            _ = literal.Append(' ');
            _ = withMarkers.Append('@');
            i++;
            if (i < text.Length && text[i] == '(')
            {
                i = SkipParenthesized(text, i, literal);
                continue;
            }

            // Неявное выражение: @Name, @Name.Member, @Method(args)
            while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] is '_' or '.'))
            {
                i++;
                if (i < text.Length && text[i] == '(')
                {
                    i = SkipParenthesized(text, i, literal);
                }
            }

            _ = literal.Append(' ');
        }

        return new RazorAttribute(source.LineOf(attributeStart), literal.ToString(), withMarkers.ToString());
    }

    /// <summary>
    /// Пропускает C#-выражение в скобках, начиная с <c>(</c>; содержимое строковых литералов дописывает в
    /// <paramref name="literals"/>. Возвращает индекс за закрывающей скобкой.
    /// </summary>
    private static int SkipParenthesized(string text, int openIndex, StringBuilder literals)
    {
        var depth = 0;
        var i = openIndex;
        while (i < text.Length)
        {
            var c = text[i];
            if (c is '"' or '\'')
            {
                i++;
                _ = literals.Append(' ');
                while (i < text.Length && text[i] != c)
                {
                    if (text[i] == '\\')
                    {
                        i++;
                    }
                    else
                    {
                        _ = literals.Append(text[i]);
                    }

                    i++;
                }

                _ = literals.Append(' ');
                i++;
                continue;
            }

            if (c == '(')
            {
                depth++;
            }
            else if (c == ')' && --depth == 0)
            {
                return i + 1;
            }

            i++;
        }

        return i;
    }

    // ---------- Файлы ----------

    private static bool IsIdentifierChar(char c) => char.IsLetterOrDigit(c) || c is '-' or '_';

    private sealed class SourceFile(string path, string text)
    {
        private readonly int[] lineStarts = [0, .. text.Select((c, i) => (c, i)).Where(p => p.c == '\n').Select(p => p.i + 1)];

        public string Path { get; } = path;

        /// <summary>Текст с вырезанными комментариями; переводы строк сохранены, чтобы номера строк не съехали.</summary>
        public string Text { get; } = text;

        public bool IsCss => Path.EndsWith(".css", StringComparison.Ordinal);

        public int LineOf(int offset)
        {
            var index = Array.BinarySearch(lineStarts, offset);
            return (index >= 0 ? index : ~index - 1) + 1;
        }
    }

    private static List<SourceFile> ReadSources()
    {
        var packageRoot = System.IO.Path.Combine(RepositoryLocator.FindRoot(), PackageFolder);

        return Directory
            .EnumerateFiles(packageRoot, "*", SearchOption.AllDirectories)
            .Where(path => path.EndsWith(".razor", StringComparison.OrdinalIgnoreCase)
                || path.EndsWith(".razor.css", StringComparison.OrdinalIgnoreCase))
            .Select(path => (Full: path, Relative: System.IO.Path.GetRelativePath(packageRoot, path).Replace('\\', '/')))
            .Where(p => !p.Relative.StartsWith("obj/", StringComparison.OrdinalIgnoreCase)
                && !p.Relative.StartsWith("bin/", StringComparison.OrdinalIgnoreCase))
            .Select(p =>
            {
                var raw = File.ReadAllText(p.Full);
                var stripped = p.Relative.EndsWith(".css", StringComparison.OrdinalIgnoreCase)
                    ? BlankOut(raw, ("/*", "*/"))
                    : BlankOut(raw, ("@*", "*@"), ("<!--", "-->"));
                return new SourceFile(p.Relative, stripped);
            })
            .OrderBy(source => source.Path, StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>Заменяет комментарии пробелами, сохраняя переводы строк.</summary>
    private static string BlankOut(string text, params (string Open, string Close)[] comments)
    {
        var chars = text.ToCharArray();
        foreach (var (open, close) in comments)
        {
            var start = text.IndexOf(open, StringComparison.Ordinal);
            while (start >= 0)
            {
                var end = text.IndexOf(close, start + open.Length, StringComparison.Ordinal);
                end = end < 0 ? text.Length : end + close.Length;
                for (var i = start; i < end; i++)
                {
                    if (chars[i] is not ('\r' or '\n'))
                    {
                        chars[i] = ' ';
                    }
                }

                start = text.IndexOf(open, end, StringComparison.Ordinal);
            }

            text = new string(chars);
        }

        return text;
    }
}
