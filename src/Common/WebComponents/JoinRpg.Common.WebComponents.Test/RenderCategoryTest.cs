namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Стандарт 19: у каждого публичного компонента объявлена категория режима рендеринга
/// (<see cref="RenderCategoryAttribute"/>), а интерактивный покрыт тестом поведения до загрузки WebAssembly.
/// </summary>
public class RenderCategoryTest
{
    private const string TestProjectPath = "src/Common/WebComponents/JoinRpg.Common.WebComponents.Test";

    /// <summary>
    /// Интерактивные компоненты, у которых ещё нет теста с неинтерактивным <c>RendererInfo</c>.
    /// Список только сокращается: тест появился — компонент убрать отсюда, иначе тест упадёт.
    /// </summary>
    private static readonly string[] InteractiveWithoutPreWasmTest =
    [
        "AutoConfirmDialog",
        "JoinDialog",
        "JoinFormDialog",
        "JoinMessageDialog",
        "JoinPager",
        "JoinUserLinkEditor",
    ];

    [Fact]
    public void EveryPublicComponentDeclaresRenderCategory()
    {
        var undeclared = PackageComponents.All
            .Where(type => PackageComponents.DeclaredRenderCategory(type) is null)
            .Select(type => type.FullName)
            .ToList();

        undeclared.ShouldBeEmpty(
            "Объявите категорию атрибутом [RenderCategory(...)] (стандарт 19). Без категории:"
            + Environment.NewLine + string.Join(Environment.NewLine, undeclared));
    }

    [Fact]
    public void ComponentListIsNotEmpty()
        // Защита от молча пустого перечня (например, если поменяется способ поиска компонентов).
        => PackageComponents.All.ShouldContain(typeof(JoinAlert));

    [Fact]
    public void InheritedCategoryDoesNotCount()
        => PackageComponents.DeclaredRenderCategory(typeof(DerivedWithoutCategory)).ShouldBeNull();

    [Fact]
    public void InteractiveComponentsAreTestedBeforeWebAssemblyLoads()
    {
        var preWasmTests = ReadPreWasmTestSources();

        var untested = InteractiveComponentNames()
            .Except(InteractiveWithoutPreWasmTest)
            .Where(name => !preWasmTests.Any(source => MentionsIdentifier(source, name)))
            .ToList();

        untested.ShouldBeEmpty(
            "Интерактивный компонент покрывается тестом, который рендерит его с неинтерактивным RendererInfo"
            + " (SetRendererInfo(new RendererInfo(\"Static\", isInteractive: false))) — стандарт 19. Без теста:"
            + Environment.NewLine + string.Join(Environment.NewLine, untested));
    }

    [Fact]
    public void InteractiveWithoutPreWasmTestExceptionsAreStillNeeded()
    {
        var preWasmTests = ReadPreWasmTestSources();
        var interactive = InteractiveComponentNames().ToHashSet();

        var stale = InteractiveWithoutPreWasmTest
            .Where(name => !interactive.Contains(name)
                || preWasmTests.Any(source => MentionsIdentifier(source, name)))
            .ToList();

        stale.ShouldBeEmpty(
            "Эти компоненты уже покрыты тестом до загрузки WebAssembly или больше не интерактивные — уберите их из исключений:"
            + Environment.NewLine + string.Join(Environment.NewLine, stale));
    }

    private static IEnumerable<string> InteractiveComponentNames()
        => PackageComponents.All
            .Where(type => PackageComponents.DeclaredRenderCategory(type) == RenderCategory.Interactive)
            .Select(PackageComponents.NameOf);

    /// <summary>
    /// Тексты тестов, которые рендерят компонент с неинтерактивным <c>RendererInfo</c>.
    /// </summary>
    private static List<string> ReadPreWasmTestSources()
        => [.. Directory
            .EnumerateFiles(Path.Combine(RepositoryLocator.FindRoot(), TestProjectPath), "*Test.cs", SearchOption.TopDirectoryOnly)
            .Where(path => Path.GetFileName(path) != $"{nameof(RenderCategoryTest)}.cs")
            .Select(File.ReadAllText)
            .Where(text => text.Contains("SetRendererInfo", StringComparison.Ordinal)
                && (text.Contains("isInteractive: false", StringComparison.Ordinal)
                    || text.Contains("\"Static\"", StringComparison.Ordinal)))];

    /// <summary>
    /// Имя встречается как отдельный идентификатор: <c>JoinButton</c> не находится внутри
    /// <c>JoinButtonGroup</c>.
    /// </summary>
    private static bool MentionsIdentifier(string text, string name)
    {
        for (var index = text.IndexOf(name, StringComparison.Ordinal);
             index >= 0;
             index = text.IndexOf(name, index + 1, StringComparison.Ordinal))
        {
            var end = index + name.Length;
            if ((index == 0 || !IsIdentifierChar(text[index - 1]))
                && (end == text.Length || !IsIdentifierChar(text[end])))
            {
                return true;
            }
        }
        return false;
    }

    private static bool IsIdentifierChar(char c) => char.IsLetterOrDigit(c) || c == '_';

    private sealed class DerivedWithoutCategory : JoinAlert;
}
