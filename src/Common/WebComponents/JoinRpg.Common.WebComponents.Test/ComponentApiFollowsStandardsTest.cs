using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.AspNetCore.Components;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Храповик стандартов API компонентов (STANDARDS.md, пункты 7, 8, 9, 27, 29) — по сборке пакета
/// рефлексией. Новые нарушения запрещены; списки исключений только сокращаются: когда компонент
/// исправлен, его строку надо убрать — иначе тест тоже упадёт. Списки отсортированы, по одному
/// элементу на строку: параллельные PR по разным компонентам вычёркивают разные строки и не конфликтуют.
/// Подстановка <c>class</c> в <c>AdditionalAttributes</c> (вторая половина стандарта 7) проверяется
/// рендером — <see cref="ComponentAdditionalAttributesClassTest"/>.
/// </summary>
public class ComponentApiFollowsStandardsTest
{
    // ---------- 7. Прочие атрибуты — AdditionalAttributes ----------

    /// <summary>Компоненты без одного корневого элемента: им некуда выводить прочие атрибуты.</summary>
    internal static readonly (string Component, string Reason)[] AdditionalAttributesNotApplicable =
    [
        ("JoinAdminAuthorizeView", "выводит либо ChildContent, либо сообщение об отказе — своего корня нет"),
        ("JoinInteractiveGate", "выводит либо ChildContent, либо сообщение о загрузке — своего корня нет"),
    ];

    /// <summary>Долг по стандарту 7: снимается PR'ами по issue компонентов.</summary>
    private static readonly string[] AdditionalAttributesDebt =
    [
        "AutoConfirmDialog",
        "EnumSelector",
        "EnumTypedSelector",
        "FormRow",
        "FormRowFor",
        "JoinAvatar",
        "JoinBadge",
        "JoinCheckbox",
        "JoinDotsMenu",
        "JoinDropdownButton",
        "JoinEditForm",
        "JoinFormDialog",
        "JoinInputNumber",
        "JoinMarkdownTextArea",
        "JoinMenuHeader",
        "JoinMenuItem",
        "JoinMessageDialog",
        "JoinMessageIcon",
        "JoinMoveControl",
        "JoinPager",
        "JoinPasswordInput",
        "JoinRpgDatePicker",
        "JoinRpgTimePicker",
        "JoinTextArea",
        "JoinTextInput",
        "JoinTypedDropdownButton",
        "PrintableBadge",
        "SupportInfoPanel",
        "TimeZoneSelector",
        "Tooltip",
        "TypedSelector",
        "VersionPanel",
    ];

    [Fact]
    public void AdditionalAttributesAreCaptured()
    {
        var violations = PackageComponents.All
            .Select(type => (Key: PackageComponents.NameOf(type), Problem: AdditionalAttributesProblem(type)))
            .Where(x => x.Problem is not null)
            .ToDictionary(x => x.Key, x => x.Problem!);

        AssertRatchet(
            "7",
            violations,
            AdditionalAttributesDebt,
            [.. AdditionalAttributesNotApplicable.Select(x => x.Component)]);
    }

    private static string? AdditionalAttributesProblem(Type type)
    {
        var captured = PackageComponents.ParametersOf(type)
            .SingleOrDefault(p => p.GetCustomAttribute<ParameterAttribute>()!.CaptureUnmatchedValues);
        if (captured is null)
        {
            return "нет [Parameter(CaptureUnmatchedValues = true)] AdditionalAttributes";
        }

        if (captured.Name != "AdditionalAttributes")
        {
            return $"прочие атрибуты перехватывает {captured.Name}, а не AdditionalAttributes";
        }

        if (captured.PropertyType != typeof(IReadOnlyDictionary<string, object>)
            || new NullabilityInfoContext().Create(captured).ReadState != NullabilityState.Nullable)
        {
            return $"тип {captured.PropertyType.Name}, а нужен IReadOnlyDictionary<string, object>?";
        }

        return null;
    }

    // ---------- 8. Обязательные параметры — [EditorRequired], не C# required ----------

    /// <summary>Долг по стандарту 8: параметры с C#-модификатором <c>required</c>.</summary>
    private static readonly string[] CsharpRequiredDebt =
    [
        "JoinFormDialog.ChildContent",
        "SupportInfoPanel.PodName",
        "SupportInfoPanel.RequestId",
        "SupportInfoPanel.Version",
        "VersionPanel.Version",
    ];

    [Fact]
    public void RequiredParametersUseEditorRequired()
    {
        var violations = PackageComponents.All
            .SelectMany(PackageComponents.ParametersOf)
            .Where(p => p.GetCustomAttribute<RequiredMemberAttribute>() is not null)
            .ToDictionary(
                PackageComponents.KeyOf,
                _ => "C#-модификатор required — используйте [Parameter, EditorRequired] и = null!/default!");

        AssertRatchet("8", violations, CsharpRequiredDebt);
    }

    // ---------- 9. Единый словарь параметров ----------

    /// <summary>
    /// Параметр <c>Id</c>, разрешённый стандартом 9: стабильный id, на который ссылаются снаружи
    /// (стандарт 21), выводится на элемент, на который ведёт внешняя ссылка.
    /// </summary>
    private static readonly (string Parameter, string Reason)[] ExternalIdParameters =
    [
        ("JoinCollapsePanel.Id", "якорь в адресе и ссылки на панель снаружи (стандарт 21)"),
    ];

    /// <summary>Долг по стандарту 9.</summary>
    private static readonly string[] ParameterVocabularyDebt =
    [
        "JoinAvatar.Size",
        "JoinBadge.Text",
        "JoinBadge.TooltipContent",
        "JoinButton.Link",
        "JoinButton.Style",
        "JoinDotsMenu.Size",
        "JoinDropdownButton.Style",
        "JoinHelpLink.Link",
        "JoinPanel.Body",
        "JoinSiteBanner.Text",
        "Tooltip.TooltipContent",
    ];

    /// <summary>Имена-синонимы и чем их заменить.</summary>
    private static readonly Dictionary<string, string> Synonyms = new(StringComparer.OrdinalIgnoreCase)
    {
        ["Body"] = "Label или ChildContent",
        ["Hint"] = "Title",
        ["Link"] = "Href",
        ["Text"] = "Label или ChildContent",
        ["Tooltip"] = "Title",
        ["TooltipContent"] = "TitleContent",
        ["Url"] = "Href",
    };

    [Fact]
    public void ParametersFollowVocabulary()
    {
        var violations = PackageComponents.All
            .SelectMany(PackageComponents.ParametersOf)
            .Select(p => (Key: PackageComponents.KeyOf(p), Problem: VocabularyProblem(p)))
            .Where(x => x.Problem is not null)
            .ToDictionary(x => x.Key, x => x.Problem!);

        AssertRatchet(
            "9",
            violations,
            ParameterVocabularyDebt,
            [.. ExternalIdParameters.Select(x => x.Parameter)]);
    }

    private static string? VocabularyProblem(PropertyInfo parameter)
    {
        var name = parameter.Name;
        if (Is(name, "Style") || Is(name, "Class") || Is(name, "Id"))
        {
            return $"{name} совпадает с глобальным атрибутом — его надо получать через AdditionalAttributes";
        }

        if (Is(name, "Size") && parameter.PropertyType != typeof(SizeStyleEnum?))
        {
            return parameter.PropertyType == typeof(SizeStyleEnum)
                ? "Size должен быть nullable — SizeStyleEnum? (стандарт 11)"
                : $"Size типа {parameter.PropertyType.Name} — размер в пикселях называется SizePx, Size только SizeStyleEnum?";
        }

        if (Is(name, "Variation") && parameter.PropertyType != typeof(VariationStyleEnum?))
        {
            return $"Variation типа {parameter.PropertyType.Name}, а нужен VariationStyleEnum?";
        }

        return Synonyms.TryGetValue(name, out var replacement)
            ? $"синоним — по словарю {replacement}"
            : null;

        static bool Is(string name, string expected) => string.Equals(name, expected, StringComparison.OrdinalIgnoreCase);
    }

    // ---------- 27. Префикс Join ----------

    /// <summary>Долг по стандарту 27: компоненты, ждущие переименования.</summary>
    private static readonly string[] JoinPrefixDebt =
    [
        "AutoConfirmDialog",
        "EnumSelector",
        "EnumTypedSelector",
        "FormRow",
        "FormRowFor",
        "JoinRpgDatePicker",
        "JoinRpgTimePicker",
        "PrintableBadge",
        "SupportInfoPanel",
        "TimeZoneSelector",
        "Tooltip",
        "TypedSelector",
        "VersionPanel",
    ];

    [Fact]
    public void ComponentNamesStartWithJoin()
    {
        var violations = PackageComponents.All
            // Наследник со старым именем на один выпуск (стандарт 27) — его срок стережёт ObsoleteMembersAreScheduledForRemoval.
            .Where(type => type.GetCustomAttribute<ObsoleteAttribute>() is null)
            .Select(PackageComponents.NameOf)
            .Where(name => !name.StartsWith("Join", StringComparison.Ordinal)
                           || name.StartsWith("JoinRpg", StringComparison.Ordinal))
            .ToDictionary(name => name, _ => "имя компонента начинается с Join (не JoinRpg)");

        AssertRatchet("27", violations, JoinPrefixDebt);
    }

    // ---------- 29. Без тестового и мёртвого кода ----------

    private static readonly string[] TestOnlyWords = ["Test", "Demo", "Debug", "Sample"];

    [Fact]
    public void NoTestComponents()
    {
        var violations = PackageComponents.All
            .Select(PackageComponents.NameOf)
            .Where(name => TestOnlyWords.Any(word => name.Contains(word, StringComparison.Ordinal)))
            .ToDictionary(name => name, _ => "тестовому и отладочному компоненту не место в пакете");

        AssertRatchet("29", violations);
    }

    /// <summary>
    /// Каждый публичный тип и член пакета с <see cref="ObsoleteAttribute"/> и когда его убрать.
    /// Версию пакета тест не сравнивает — список служит напоминанием и виден в диффе.
    /// </summary>
    private static readonly (string Member, string RemoveIn)[] ObsoleteMembers =
    [
        // Устаревшее после 2026.9.919 должно прожить один выпуск: удаляется во втором выпуске после него.
        ("DateRangeDisplay", "второй выпуск после 2026.9.919 (#6557)"),
        ("JoinButton.Link", "второй выпуск после 2026.9.919 (#6543)"),
        ("JoinButton.ProgressText", "ближайший выпуск — устарел ещё до 2026.9.919 (#3501)"),
        ("JoinButton.Style", "второй выпуск после 2026.9.919 (#6543)"),
        ("JoinDialog.DisableSumbit", "второй выпуск после 2026.9.919 (#6544)"),
        ("JoinPanel.Body", "второй выпуск после 2026.9.919 (#6580)"),
        ("TelegramLink", "второй выпуск после 2026.9.919 (#6555)"),
        ("UserLink", "второй выпуск после 2026.9.919 (#6566)"),
    ];

    [Fact]
    public void ObsoleteMembersAreScheduledForRemoval()
    {
        var violations = typeof(JoinButton).Assembly
            .GetExportedTypes()
            .SelectMany(ObsoleteMembersOf)
            .Distinct(StringComparer.Ordinal) // перегрузки метода — одна строка списка
            .ToDictionary(key => key, _ => "[Obsolete] без срока удаления — внесите в ObsoleteMembers");

        AssertRatchet("29", violations, [.. ObsoleteMembers.Select(x => x.Member)]);
    }

    private static IEnumerable<string> ObsoleteMembersOf(Type type)
    {
        var typeName = PackageComponents.NameOf(type);
        if (type.GetCustomAttribute<ObsoleteAttribute>() is not null)
        {
            yield return typeName;
        }

        var members = type
            .GetMembers(BindingFlags.Public | BindingFlags.Instance | BindingFlags.Static | BindingFlags.DeclaredOnly)
            // Конструкторы типов с required-членами компилятор сам помечает [Obsolete] — это не устаревание.
            .Where(member => member.GetCustomAttribute<CompilerFeatureRequiredAttribute>()?.FeatureName
                             != CompilerFeatureRequiredAttribute.RequiredMembers)
            .Where(member => member.GetCustomAttribute<ObsoleteAttribute>() is not null);
        foreach (var member in members)
        {
            yield return $"{typeName}.{member.Name}";
        }
    }

    // ---------- Общая проверка храповика ----------

    private static void AssertRatchet(
        string standard,
        Dictionary<string, string> violations,
        params string[][] exceptionLists)
    {
        foreach (var list in exceptionLists)
        {
            list.ShouldBe(
                list.Order(StringComparer.Ordinal).Distinct(),
                $"Списки исключений стандарта {standard} должны быть отсортированы и без повторов — так параллельные PR не конфликтуют.");
        }

        var exceptions = exceptionLists.SelectMany(list => list).ToHashSet(StringComparer.Ordinal);
        exceptions.Count.ShouldBe(
            exceptionLists.Sum(list => list.Length),
            $"Один и тот же элемент в нескольких списках исключений стандарта {standard} — оставьте его в одном.");

        var newViolations = violations
            .Where(x => !exceptions.Contains(x.Key))
            .Select(x => $"{x.Key}: {x.Value}")
            .Order(StringComparer.Ordinal)
            .ToList();
        var stale = exceptions
            .Where(x => !violations.ContainsKey(x))
            .Order(StringComparer.Ordinal)
            .ToList();

        newViolations.ShouldBeEmpty(
            $"Новые нарушения стандарта {standard} (STANDARDS.md):{Environment.NewLine}{string.Join(Environment.NewLine, newViolations)}");
        stale.ShouldBeEmpty(
            $"Эти исключения стандарта {standard} больше не нужны — уберите их из списка:{Environment.NewLine}{string.Join(Environment.NewLine, stale)}");
    }
}
