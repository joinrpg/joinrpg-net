using AngleSharp.Dom;
using JoinRpg.Common.PrimitiveTypes;
using JoinRpg.Common.WebComponents.Badges;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Храповик второй половины стандарта 3: у корня компонента есть класс <c>join-*</c>, а у поля ввода —
/// на самом нативном контроле (<c>input</c>, <c>select</c>, <c>textarea</c>). Разметку текстом не проверить —
/// каждый публичный компонент рендерится с минимальными параметрами. Списки исключений только
/// сокращаются: когда компонент исправлен, его строку надо убрать — иначе тест тоже упадёт.
/// Селекторы без класса в scoped CSS (первая половина стандарта) — <see cref="ComponentMarkupFollowsStandardsTest"/>.
/// Ограничения: проверяется только префикс <c>join-</c> (не что это блок, а не BEM-элемент), только первый
/// верхний элемент и только интерактивный рендер с минимальными параметрами — остальное остаётся ревьюеру.
/// </summary>
public class ComponentRootClassTest
{
    private sealed record MoveItem(string Id) : IMoveableListItem
    {
        public string ParentId => "parent";
        public string DisplayText => Id;
        public string Subtext => "";
    }

    private sealed class NoMoveClient : IMoveClient
    {
        public Task<string[]> MoveAfterAsync(string selfId, string parentId, string? moveAfterId)
            => throw new NotSupportedException();
    }

    private sealed class FormModel
    {
        public string Name { get; set; } = "";
    }

    private static readonly RenderFragment Content = builder => builder.AddContent(0, "содержимое");
    private static readonly IList<MoveItem> MoveItems = [new("1"), new("2"), new("3")];
    private static readonly int[] Keys = [1, 2];

    /// <summary>
    /// Рецепты компонентов без прочих атрибутов. Рецепты компонентов с прочими атрибутами — в
    /// <see cref="ComponentAdditionalAttributesClassTest.Recipes"/>, и они главнее: когда компонент начинает
    /// перехватывать прочие атрибуты, его рецепт переезжает туда, а строку здесь можно убрать.
    /// </summary>
    private static readonly Dictionary<string, (Type Type, Dictionary<string, object?> Parameters)> Recipes = new()
    {
        ["AutoConfirmDialog"] = (typeof(AutoConfirmDialog), new() { ["ChildContent"] = Content, ["ConfirmButton"] = new DialogButton(ButtonPreset.Yes, DialogButtonAlignment.Centered) }),
        ["EnumSelector"] = (typeof(EnumSelector<VariationStyleEnum>), new() { ["SelectedValue"] = VariationStyleEnum.Info }),
        ["EnumTypedSelector"] = (typeof(EnumTypedSelector<VariationStyleEnum>), new() { ["Value"] = VariationStyleEnum.Info }),
        ["JoinAvatar"] = (typeof(JoinAvatar), new() { ["Uri"] = new Uri("https://example.com/avatar.png"), ["Size"] = 32 }),
        ["JoinDotsMenu"] = (typeof(JoinDotsMenu), new() { ["ChildContent"] = Content }),
        ["JoinDropdownButton"] = (typeof(JoinDropdownButton), new() { ["Label"] = "Действия", ["ChildContent"] = Content }),
        ["JoinFormDialog"] = (typeof(JoinFormDialog<FormModel>), new() { ["Model"] = new FormModel(), ["FormName"] = "Form", ["SubmitButtonPreset"] = ButtonPreset.Save, ["ChildContent"] = Content }),
        ["JoinMenuHeader"] = (typeof(JoinMenuHeader), new() { ["Label"] = "Раздел" }),
        ["JoinMenuItem"] = (typeof(JoinMenuItem), new() { ["Href"] = "/item", ["Label"] = "Пункт" }),
        ["JoinMessageDialog"] = (typeof(JoinMessageDialog), new() { ["Type"] = MessageDialogType.Confirmation, ["ChildContent"] = Content }),
        ["JoinMessageIcon"] = (typeof(JoinMessageIcon), new() { ["Type"] = MessageDialogType.Confirmation }),
        ["JoinMoveControl"] = (typeof(JoinMoveControl<MoveItem>), new() { ["Items"] = MoveItems, ["Self"] = MoveItems[1] }),
        ["JoinPager"] = (typeof(JoinPager), new() { ["Page"] = 2, ["TotalPages"] = 5, ["PageChanged"] = EventCallback.Factory.Create<int>(new object(), (int _) => { }) }),
        ["JoinRpgDatePicker"] = (typeof(JoinRpgDatePicker), new() { ["Name"] = "Date" }),
        ["JoinRpgTimePicker"] = (typeof(JoinRpgTimePicker), new() { ["Name"] = "Time" }),
        ["JoinTypedDropdownButton"] = (typeof(JoinTypedDropdownButton<int, int>), new() { ["Label"] = "Действия", ["Items"] = Keys, ["ToListItem"] = (Func<int, TypedSelectListItem<int>>)(key => TypedSelectList.CreateItem(key, $"Пункт {key}")), ["ToLink"] = (Func<int, string>)(key => $"/item/{key}") }),
        ["PrintableBadge"] = (typeof(PrintableBadge), new() { ["WidthMm"] = 90, ["HeightMm"] = 55, ["Lines"] = Array.Empty<PrintableBadgeLine>() }),
        ["SupportInfoPanel"] = (typeof(SupportInfoPanel), new() { ["RequestId"] = "request-1", ["PodName"] = "portal-1", ["Version"] = "1.2.3" }),
        ["TimeZoneSelector"] = (typeof(TimeZoneSelector), []),
        ["Tooltip"] = (typeof(Tooltip), new() { ["Title"] = "Подсказка", ["ChildContent"] = Content }),
        ["TypedSelector"] = (typeof(TypedSelector<int, int>), new() { ["Items"] = Keys, ["KeySelector"] = (Func<int, int>)(key => key), ["ToListItem"] = (Func<int, TypedSelectListItem<int>>)(key => TypedSelectList.CreateItem(key, $"Пункт {key}")) }),
        ["VersionPanel"] = (typeof(VersionPanel), new() { ["Version"] = "1.2.3" }),
    };

    /// <summary>Долг: у первого элемента разметки нет класса <c>join-*</c>. Номер — issue, который его снимает.</summary>
    private static readonly (string Component, int Issue)[] RootClassDebt =
    [
        ("EnumSelector", 6589),
        ("JoinAvatar", 6559),
        ("JoinEditForm", 6569),
        ("JoinInputNumber", 6541),
        ("JoinMenuItem", 6587),
        ("JoinPager", 6578),
        ("JoinPasswordInput", 6541),
        ("JoinRpgDatePicker", 6568),
        ("JoinRpgTimePicker", 6568),
        ("JoinTextInput", 6541),
    ];

    /// <summary>
    /// Долг: у нативного контрола поля ввода нет класса <c>join-*</c>. Номер — issue, который его снимает;
    /// у обёрток это issue вложенного поля.
    /// </summary>
    private static readonly (string Component, int Issue)[] ControlClassDebt =
    [
        ("EnumSelector", 6589),
        ("EnumTypedSelector", 6593), // радиокнопки TypedSelector
        ("JoinInputNumber", 6541),
        ("JoinMarkdownTextArea", 6541), // textarea JoinTextArea
        ("JoinPasswordInput", 6541),
        ("JoinRpgDatePicker", 6568),
        ("JoinRpgTimePicker", 6568),
        ("JoinTextArea", 6541),
        ("JoinTextInput", 6541),
        ("JoinUserLinkEditor", 6541), // поле JoinTextInput
        ("TimeZoneSelector", 6593), // радиокнопки TypedSelector
        ("TypedSelector", 6593),
    ];

    /// <summary>Компоненты без своего корня — те же, что не перехватывают прочие атрибуты.</summary>
    private static IEnumerable<string> NotApplicable
        => ComponentApiFollowsStandardsTest.AdditionalAttributesNotApplicable.Select(x => x.Component);

    public static TheoryData<string> Components()
    {
        var data = new TheoryData<string>();
        foreach (var name in PackageComponents.All.Select(PackageComponents.NameOf).Except(NotApplicable))
        {
            data.Add(name);
        }

        return data;
    }

    [Fact]
    public void ExceptionListsAreSorted()
    {
        foreach (var list in new[] { RootClassDebt, ControlClassDebt })
        {
            var names = list.Select(x => x.Component).ToList();
            names.ShouldBe(
                names.Order(StringComparer.Ordinal).Distinct(),
                "Список исключений должен быть отсортирован и без повторов — так параллельные PR не конфликтуют.");
        }
    }

    [Fact]
    public void RecipesAndExceptionsAreForExistingComponents()
    {
        var components = PackageComponents.All.Select(PackageComponents.NameOf).ToHashSet(StringComparer.Ordinal);

        Recipes.Keys.Where(name => !components.Contains(name)).Order(StringComparer.Ordinal).ShouldBeEmpty(
            "Этих компонентов больше нет — уберите их рецепты.");
        RootClassDebt.Concat(ControlClassDebt).Select(x => x.Component).Where(name => !components.Contains(name)).ShouldBeEmpty(
            "Этих компонентов больше нет — уберите их из исключений.");
    }

    [Theory]
    [MemberData(nameof(Components))]
    public void RootHasJoinClass(string component)
    {
        using var ctx = CreateContext();
        var cut = ctx.Render(Fragment(component));
        var root = cut.Nodes.OfType<IElement>().FirstOrDefault();
        var ok = root is not null && HasJoinClass(root);

        AssertRatchet(
            component,
            ok,
            RootClassDebt,
            nameof(RootClassDebt),
            $"{component}: у корня компонента должен быть класс join-* (стандарт 3). Разметка:{Environment.NewLine}{cut.Markup}");
    }

    [Theory]
    [MemberData(nameof(Components))]
    public void NativeControlsHaveJoinClass(string component)
    {
        using var ctx = CreateContext();
        var cut = ctx.Render(Fragment(component));
        var bare = cut.FindAll("input:not([type=hidden]), select, textarea").Where(element => !HasJoinClass(element)).ToList();

        AssertRatchet(
            component,
            bare.Count == 0,
            ControlClassDebt,
            nameof(ControlClassDebt),
            $"{component}: у нативного контрола поля ввода должен быть класс join-* (стандарт 3). Без класса:{Environment.NewLine}{string.Join(Environment.NewLine, bare.Select(e => e.OuterHtml))}");
    }

    private static void AssertRatchet(string component, bool ok, (string Component, int Issue)[] debt, string debtName, string message)
    {
        if (debt.Any(x => x.Component == component))
        {
            ok.ShouldBeFalse($"{component} уже соответствует стандарту 3 — уберите его из {debtName}.");
        }
        else
        {
            ok.ShouldBeTrue(message);
        }
    }

    private static bool HasJoinClass(IElement element)
        => element.ClassList.Any(c => c.StartsWith("join-", StringComparison.Ordinal));

    private static BunitContext CreateContext()
    {
        var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        ctx.Services.AddSingleton<IUriLocator<UserLinkViewModel>>(new ComponentAdditionalAttributesClassTest.StubUserLinkLocator());
        ctx.Services.AddSingleton<IMoveClient>(new NoMoveClient());
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));
        return ctx;
    }

    /// <summary>Компонент по рецепту из любого из двух списков.</summary>
    private static RenderFragment Fragment(string component)
    {
        var (type, parameters) = ComponentAdditionalAttributesClassTest.Recipes.TryGetValue(component, out var recipe)
            ? recipe
            : Recipes.GetValueOrDefault(component);
        type.ShouldNotBeNull(
            $"Добавьте рецепт рендера {component}: в {nameof(ComponentAdditionalAttributesClassTest)}.Recipes, если компонент перехватывает прочие атрибуты, иначе в {nameof(ComponentRootClassTest)}.{nameof(Recipes)}.");

        return builder =>
        {
            builder.OpenComponent(0, type);
            var sequence = 1;
            foreach (var (name, value) in parameters)
            {
                builder.AddAttribute(sequence++, name, value);
            }

            builder.CloseComponent();
        };
    }
}
