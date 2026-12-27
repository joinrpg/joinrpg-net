using System.Linq.Expressions;
using System.Reflection;
using JoinRpg.Common.PrimitiveTypes;
using Microsoft.AspNetCore.Components;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace JoinRpg.Common.WebComponents.Test;

/// <summary>
/// Храповик второй половины стандарта 7: у компонента, который перехватывает прочие атрибуты,
/// переданный <c>class</c> дописывается к собственному классу <c>join-*</c>, а не заменяет его и
/// не теряется, и на том же элементе оказываются остальные атрибуты (<c>data-*</c>). Рефлексией это не
/// проверить — компонент рендерится. Список исключений только сокращается.
/// </summary>
public class ComponentAdditionalAttributesClassTest
{
    private const string ConsumerClass = "consumer-class";
    private const string DataAttribute = "data-test";
    private const string DataValue = "consumer-data";

    private sealed class FormModel
    {
        public string Name { get; set; } = "";
        public bool Flag { get; set; }
    }

    private static readonly FormModel Model = new();

    private static readonly RenderFragment Content = builder => builder.AddContent(0, "содержимое");
    private static readonly RenderFragment<string> ItemContent = item => builder => builder.AddContent(0, item);
    private static readonly IReadOnlyList<string> Items = ["запись"];

    /// <summary>
    /// Как отрендерить компонент: закрытый тип (для generic) и минимальные обязательные параметры.
    /// Новому компоненту с прочими атрибутами нужен рецепт здесь. Рецепты остальных компонентов —
    /// в <see cref="ComponentRootClassTest"/>, он рендерит по обоим спискам.
    /// </summary>
    internal static readonly Dictionary<string, (Type Type, Dictionary<string, object?> Parameters)> Recipes = new()
    {
#pragma warning disable CS0618 // Устаревшие наследники со старыми именами тоже перехватывают прочие атрибуты
        ["DateRangeDisplay"] = (typeof(DateRangeDisplay), new() { ["Start"] = new DateOnly(2026, 3, 1), ["End"] = new DateOnly(2026, 3, 5) }),
#pragma warning restore CS0618
        ["JoinAlert"] = (typeof(JoinAlert), new() { ["ChildContent"] = Content }),
        ["JoinAvatar"] = (typeof(JoinAvatar), new() { ["Uri"] = new Uri("https://example.com/avatar.png"), ["SizePx"] = 32 }),
        ["JoinBadge"] = (typeof(JoinBadge), new() { ["Label"] = "бейдж" }),
        ["JoinButton"] = (typeof(JoinButton), new() { ["Label"] = "Кнопка" }),
        ["JoinButtonGroup"] = (typeof(JoinButtonGroup), new() { ["ChildContent"] = Content }),
        ["JoinCheckbox"] = (typeof(JoinCheckbox), new() { ["Value"] = false }),
        ["JoinCollapsePanel"] = (typeof(JoinCollapsePanel), new() { ["Header"] = Content, ["ChildContent"] = Content }),
        ["JoinCollapsePanelGroup"] = (typeof(JoinCollapsePanelGroup), new() { ["ChildContent"] = Content }),
        ["JoinCollapsibleText"] = (typeof(JoinCollapsibleText), new() { ["ChildContent"] = Content }),
        ["JoinContactLink"] = (typeof(JoinContactLink), new() { ["Icon"] = JoinIconType.Email, ["Href"] = "mailto:test@example.com" }),
        ["JoinDatePicker"] = (typeof(JoinDatePicker), new() { ["Value"] = new DateOnly(2026, 3, 1) }),
        ["JoinDateRange"] = (typeof(JoinDateRange), new() { ["Start"] = new DateOnly(2026, 3, 1), ["End"] = new DateOnly(2026, 3, 5) }),
        ["JoinDescription"] = (typeof(JoinDescription), new() { ["ChildContent"] = Content }),
        ["JoinDialog"] = (typeof(JoinDialog), new() { ["ChildContent"] = Content }),
        ["JoinDotsMenu"] = (typeof(JoinDotsMenu), new() { ["ChildContent"] = Content }),
        ["JoinDropdownButton"] = (typeof(JoinDropdownButton), new() { ["Label"] = "Меню", ["ChildContent"] = Content }),
        ["JoinEditForm"] = (typeof(JoinEditForm), new() { ["FormName"] = "Form", ["Model"] = Model, ["ChildContent"] = Content }),
        ["JoinEmailLink"] = (typeof(JoinEmailLink), new() { ["Contact"] = new Email("test@example.com") }),
        ["JoinEnumRadioGroup"] = (typeof(JoinEnumRadioGroup<VariationStyleEnum>), new() { ["Value"] = default(VariationStyleEnum) }),
        ["JoinEnumSelector"] = (typeof(JoinEnumSelector<VariationStyleEnum>), new() { ["Value"] = default(VariationStyleEnum) }),
        ["JoinEnumTypedSelector"] = (typeof(JoinEnumTypedSelector<VariationStyleEnum>), new() { ["Value"] = VariationStyleEnum.Info }),
        ["JoinErrorMessage"] = (typeof(JoinErrorMessage), []),
        ["JoinEventTime"] = (typeof(JoinEventTime), new() { ["Model"] = new DateTimeOffset(2026, 3, 1, 12, 0, 0, TimeSpan.Zero) }),
        ["JoinFormDialog"] = (typeof(JoinFormDialog<FormModel>), new() { ["Model"] = Model, ["FormName"] = "Form", ["SubmitButtonPreset"] = ButtonPreset.Save, ["ChildContent"] = Content }),
        ["JoinFormRow"] = (typeof(JoinFormRow), new() { ["Label"] = "Подпись" }),
        ["JoinFormRowFor"] = (typeof(JoinFormRowFor<string>), new() { ["For"] = (Expression<Func<string>>)(() => Model.Name) }),
        ["JoinHelpLink"] = (typeof(JoinHelpLink), new() { ["Link"] = "page" }),
        ["JoinIcon"] = (typeof(JoinIcon), new() { ["Icon"] = JoinIconType.Edit }),
        ["JoinIconButton"] = (typeof(JoinIconButton), new() { ["Icon"] = JoinIconType.Edit, ["Href"] = "/edit", ["Title"] = "Изменить" }),
        ["JoinInputNumber"] = (typeof(JoinInputNumber<int>), new() { ["Value"] = 0 }),
        ["JoinItemListPanel"] = (typeof(JoinItemListPanel<string>), new() { ["Header"] = Content, ["Items"] = Items, ["ItemContent"] = ItemContent }),
        ["JoinItemsTable"] = (typeof(JoinItemsTable<string>), new() { ["Items"] = Items, ["ItemTemplate"] = ItemContent }),
        ["JoinLiveJournalLink"] = (typeof(JoinLiveJournalLink), new() { ["Contact"] = new LiveJournalId("someuser") }),
        ["JoinLoadingMessage"] = (typeof(JoinLoadingMessage), []),
        ["JoinMarkdownTextArea"] = (typeof(JoinMarkdownTextArea), new() { ["Value"] = "" }),
        ["JoinMenuHeader"] = (typeof(JoinMenuHeader), new() { ["Label"] = "Раздел" }),
        ["JoinMenuItem"] = (typeof(JoinMenuItem), new() { ["Label"] = "Пункт", ["Href"] = "/item" }),
        ["JoinMessageDialog"] = (typeof(JoinMessageDialog), []),
        ["JoinPager"] = (typeof(JoinPager), new() { ["Page"] = 1, ["TotalPages"] = 3, ["PageHref"] = (Func<int, string>)(page => $"?page={page}") }),
        ["JoinPanel"] = (typeof(JoinPanel), new() { ["ChildContent"] = Content }),
        ["JoinPasswordInput"] = (typeof(JoinPasswordInput), new() { ["Value"] = "", ["Purpose"] = PasswordPurpose.Current }),
        ["JoinPhoneLink"] = (typeof(JoinPhoneLink), new() { ["Contact"] = new PhoneNumber("+79161234567") }),
        ["JoinPopover"] = (typeof(JoinPopover), new() { ["Id"] = "popover", ["Label"] = "Панель", ["ChildContent"] = Content }),
        ["JoinPrice"] = (typeof(JoinPrice), new() { ["Price"] = 1500m }),
        ["JoinPrintableBadge"] = (typeof(JoinPrintableBadge), new() { ["WidthMm"] = 90, ["HeightMm"] = 55, ["Lines"] = new[] { new PrintableBadgeLine("Геральт", OffsetMm: 18, MinFontPt: 12, MaxFontPt: 32, Bold: true) } }),
        ["JoinRegionBadge"] = (typeof(JoinRegionBadge), new() { ["Region"] = Region.Moskva }),
        ["JoinSiteBanner"] = (typeof(JoinSiteBanner), new() { ["ChildContent"] = Content }),
        ["JoinSupportInfoPanel"] = (typeof(JoinSupportInfoPanel), new() { ["RequestId"] = "request", ["PodName"] = "pod", ["Version"] = "2026.9.919" }),
        ["JoinTab"] = (typeof(JoinTabsTest.SingleTab), []),
        ["JoinTable"] = (typeof(JoinTable), new() { ["TableBody"] = Content }),
        ["JoinTabs"] = (typeof(JoinTabs), new() { ["Label"] = "Вкладки", ["ChildContent"] = Content }),
        ["JoinTelegramLink"] = (typeof(JoinTelegramLink), new() { ["UserName"] = "joinrpg" }),
        ["JoinTextArea"] = (typeof(JoinTextArea), new() { ["Value"] = "" }),
        ["JoinTextInput"] = (typeof(JoinTextInput), new() { ["Value"] = "" }),
        ["JoinTimePicker"] = (typeof(JoinTimePicker), new() { ["Value"] = new TimeOnly(12, 0) }),
        ["JoinTimeZoneSelector"] = (typeof(JoinTimeZoneSelector), []),
        ["JoinTooltip"] = (typeof(JoinTooltip), new() { ["Title"] = "Подсказка", ["ChildContent"] = Content }),
        ["JoinTypedDropdownButton"] = (typeof(JoinTypedDropdownButton<string, string>), new() { ["Label"] = "Меню", ["Items"] = new[] { "запись" }, ["ToListItem"] = (Func<string, TypedSelectListItem<string>>)(item => new(item, item)), ["ToLink"] = (Func<string, string>)(item => $"/{item}") }),
        ["JoinTypedSelector"] = (typeof(JoinTypedSelector<string, string>), new() { ["Items"] = new[] { "запись" }, ["KeySelector"] = (Func<string, string>)(item => item), ["ToListItem"] = (Func<string, TypedSelectListItem<string>>)(item => new(item, item)) }),
        ["JoinUserLink"] = (typeof(JoinUserLink), new() { ["Model"] = new UserLinkViewModel(new UserIdentification(42), "Вася", ViewMode.Show) }),
        ["JoinUserLinkEditor"] = (typeof(JoinUserLinkEditor), new() { ["Values"] = Array.Empty<string>() }),
        // Без ошибки в каскадном EditContext список ничего не выводит — рендерится обёртка с ошибкой модели.
        ["JoinValidationSummary"] = (typeof(JoinValidationSummaryTest.WithError), []),
        ["JoinVersionPanel"] = (typeof(JoinVersionPanel), new() { ["Version"] = "2026.9.919" }),
        ["JoinVkLink"] = (typeof(JoinVkLink), new() { ["Contact"] = new VkSocialLink(123, new PrefferedName("durov"), isVerified: true) }),
#pragma warning disable CS0618
        ["JoinRpgDatePicker"] = (typeof(JoinRpgDatePicker), new() { ["Value"] = new DateOnly(2026, 3, 1) }),
        ["SupportInfoPanel"] = (typeof(SupportInfoPanel), new() { ["RequestId"] = "request", ["PodName"] = "pod", ["Version"] = "2026.9.919" }),
        ["TelegramLink"] = (typeof(TelegramLink), new() { ["UserName"] = "joinrpg" }),
        ["Tooltip"] = (typeof(Tooltip), new() { ["Title"] = "Подсказка", ["ChildContent"] = Content }),
        ["UserLink"] = (typeof(UserLink), new() { ["Model"] = new UserLinkViewModel(new UserIdentification(42), "Вася", ViewMode.Show) }),
#pragma warning restore CS0618
    };

    /// <summary>
    /// Долг: переданный class затирает собственный класс компонента, теряется или у элемента
    /// с прочими атрибутами нет своего класса <c>join-*</c> (стандарт 3).
    /// </summary>
    private static readonly string[] ClassMergeDebt =
    [
        "JoinEditForm",
    ];

    public static TheoryData<string> CapturingComponents()
    {
        var data = new TheoryData<string>();
        foreach (var type in PackageComponents.All.Where(CapturesUnmatchedValues))
        {
            data.Add(PackageComponents.NameOf(type));
        }

        return data;
    }

    [Fact]
    public void ClassMergeDebtIsSorted()
        => ClassMergeDebt.ShouldBe(
            ClassMergeDebt.Order(StringComparer.Ordinal).Distinct(),
            "Список исключений должен быть отсортирован и без повторов — так параллельные PR не конфликтуют.");

    [Fact]
    public void RecipesAndExceptionsAreForCapturingComponentsOnly()
    {
        var capturing = PackageComponents.All
            .Where(CapturesUnmatchedValues)
            .Select(PackageComponents.NameOf)
            .ToHashSet(StringComparer.Ordinal);

        Recipes.Keys.Where(name => !capturing.Contains(name)).Order(StringComparer.Ordinal).ShouldBeEmpty(
            "Эти компоненты больше не перехватывают прочие атрибуты (или удалены) — уберите их рецепты.");
        ClassMergeDebt.Where(name => !capturing.Contains(name)).ShouldBeEmpty(
            "Эти компоненты больше не перехватывают прочие атрибуты (или удалены) — уберите их из исключений.");
    }

    [Theory]
    [MemberData(nameof(CapturingComponents))]
    public void ConsumerClassIsAppended(string component)
    {
        Recipes.ShouldContainKey(
            component,
            $"У {component} есть прочие атрибуты — добавьте рецепт рендера в {nameof(ComponentAdditionalAttributesClassTest)}.{nameof(Recipes)}");
        var (type, parameters) = Recipes[component];

        using var ctx = new BunitContext();
        ctx.JSInterop.Mode = JSRuntimeMode.Loose;
        ctx.Services.AddSingleton(typeof(ILogger<>), typeof(NullLogger<>));
        ctx.Services.AddSingleton<IUriLocator<UserLinkViewModel>>(new StubUserLinkLocator());
        ctx.SetRendererInfo(new RendererInfo("WebAssembly", isInteractive: true));

        var cut = ctx.Render(builder =>
        {
            builder.OpenComponent(0, type);
            var sequence = 1;
            foreach (var (name, value) in parameters)
            {
                builder.AddAttribute(sequence++, name, value);
            }

            builder.AddAttribute(sequence++, "class", ConsumerClass);
            builder.AddAttribute(sequence, DataAttribute, DataValue);
            builder.CloseComponent();
        });

        var merged = cut.FindAll("*").Any(element =>
            element.ClassList.Contains(ConsumerClass)
            && element.ClassList.Any(c => c.StartsWith("join-", StringComparison.Ordinal))
            && element.GetAttribute(DataAttribute) == DataValue);

        if (ClassMergeDebt.Contains(component))
        {
            merged.ShouldBeFalse($"{component} уже дописывает class — уберите его из {nameof(ClassMergeDebt)}.");
        }
        else
        {
            merged.ShouldBeTrue(
                $"{component}: переданный class должен дописываться к собственному join-* на том же элементе, что и data-*, а не заменять его (стандарт 7). Разметка:{Environment.NewLine}{cut.Markup}");
        }
    }

    internal sealed class StubUserLinkLocator : IUriLocator<UserLinkViewModel>
    {
        public Uri GetUri(UserLinkViewModel target) => new($"https://example.com/user/{target.UserId?.Value}");
    }

    private static bool CapturesUnmatchedValues(Type type)
        => PackageComponents.ParametersOf(type)
            .Any(p => p.GetCustomAttribute<ParameterAttribute>()!.CaptureUnmatchedValues);
}
