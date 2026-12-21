using JoinRpg.Common.PrimitiveTypes;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Common.WebComponents.Test;

public class JoinUserLinkTest : IDisposable
{
    private static readonly string UserIconName = JoinIconDefinitions.Get(JoinIconType.User).IconName;

    private readonly BunitContext _ctx = new();
    private readonly FakeUserLinkLocator _locator = new();

    public JoinUserLinkTest() => _ctx.Services.AddSingleton<IUriLocator<UserLinkViewModel>>(_locator);

    public void Dispose() => _ctx.Dispose();

    private IRenderedComponent<JoinUserLink> Render(
        UserLinkViewModel model,
        Action<ComponentParameterCollectionBuilder<JoinUserLink>>? configure = null)
        => _ctx.Render<JoinUserLink>(p =>
        {
            p.Add(x => x.Model, model);
            configure?.Invoke(p);
        });

    public static TheoryData<UserLinkViewModel, string?> AllModes => new()
    {
        { new UserLinkViewModel(new UserIdentification(42), "Вася", ViewMode.Show), null },
        { new UserLinkViewModel(new UserIdentification(42), "Вася", ViewMode.ShowAsPrivate), "join-user-link--private" },
        { UserLinkViewModel.Hidden, "join-user-link--hidden" },
        { UserLinkViewModel.Deleted, "join-user-link--deleted" },
    };

    /// <summary>
    /// У корня во всех режимах — класс блока (стандарт 3): в режимах без ссылки раньше корня не было вовсе.
    /// </summary>
    [Theory]
    [MemberData(nameof(AllModes))]
    public void Root_HasBlockClassAndModeModifier(UserLinkViewModel model, string? modifier)
    {
        var cut = Render(model);

        var root = cut.Nodes.OfType<AngleSharp.Dom.IElement>().ShouldHaveSingleItem();
        root.ClassList.ShouldContain("join-user-link");
        var modifiers = root.ClassList.Where(c => c.StartsWith("join-user-link--", StringComparison.Ordinal)).ToList();
        if (modifier is null)
        {
            modifiers.ShouldBeEmpty();
        }
        else
        {
            modifiers.ShouldBe([modifier]);
        }
    }

    [Theory]
    [MemberData(nameof(AllModes))]
    public void AdditionalAttributes_ReachRoot_ClassIsAppended(UserLinkViewModel model, string? _)
    {
        var cut = Render(model, p => p
            .AddUnmatched("class", "extra")
            .AddUnmatched("data-test", "user"));

        var root = cut.Nodes.OfType<AngleSharp.Dom.IElement>().ShouldHaveSingleItem();
        root.ClassList.ShouldContain("join-user-link");
        root.ClassList.ShouldContain("extra");
        root.GetAttribute("data-test").ShouldBe("user");
    }

    [Fact]
    public void Show_RendersLinkToProfileWithName()
    {
        var cut = Render(new UserLinkViewModel(new UserIdentification(42), "Вася", ViewMode.Show));

        var link = cut.Find("a");
        link.GetAttribute("href").ShouldBe("https://example.com/user/42");
        link.ClassList.ShouldContain("join-user-link");
        link.TextContent.ShouldContain("Вася");
        cut.Markup.ShouldContain(UserIconName);
    }

    /// <summary>
    /// Slug едет в локатор внутри модели — решение, строить ссылку по id или по slug,
    /// принимает локатор хоста (issue #6302).
    /// </summary>
    [Fact]
    public void Show_PassesSlugToLocator()
    {
        _ = Render(new UserLinkViewModel(new UserIdentification(42), "Иванов", ViewMode.Show, "ivanov"));

        _locator.Calls.ShouldHaveSingleItem().Slug.ShouldBe("ivanov");
    }

    /// <summary>
    /// Приватность подсвечивается на самой ссылке (см. CharacterLink/CharacterGroupLink),
    /// а не на строке, в которую ссылка вставлена.
    /// </summary>
    [Fact]
    public void ShowAsPrivate_RendersLinkWithPrivateHighlight()
    {
        var cut = Render(new UserLinkViewModel(new UserIdentification(42), "Вася", ViewMode.ShowAsPrivate));

        var link = cut.Find("a");
        link.GetAttribute("href").ShouldBe("https://example.com/user/42");
        link.ClassList.ShouldContain("join-user-link--private");
        link.TextContent.ShouldContain("Вася");
    }

    /// <summary>
    /// «Занято» осмысленно только в сетке ролей; в остальных местах (например, скрытые авторы
    /// в расписании) скрытый пользователь — «скрыто» (#6540).
    /// </summary>
    [Fact]
    public void Hide_RendersSkrytoByDefault()
    {
        var cut = Render(UserLinkViewModel.Hidden);

        cut.FindAll("a").ShouldBeEmpty();
        cut.Find(".join-user-link i").TextContent.ShouldBe("скрыто");
        cut.Markup.ShouldNotContain("занято");
        cut.Markup.ShouldContain(UserIconName);
    }

    [Fact]
    public void Hide_RendersCustomHiddenLabel()
    {
        var cut = Render(UserLinkViewModel.Hidden, p => p.Add(x => x.HiddenLabel, "занято"));

        cut.Find(".join-user-link i").TextContent.ShouldBe("занято");
    }

    [Fact]
    public void Hide_DoesNotLeakUserName()
    {
        var cut = Render(new UserLinkViewModel(new UserIdentification(42), "Вася", ViewMode.Hide));

        cut.Markup.ShouldNotContain("Вася");
    }

    /// <summary>
    /// У скрытого пользователя ссылки на профиль нет, поэтому реальные локаторы
    /// (и в Portal, и в Blazor-клиенте) на запрос url в режиме Hide кидают исключение.
    /// Компонент обязан до них не доходить.
    /// </summary>
    [Fact]
    public void Hide_DoesNotAskLocatorForUrl()
    {
        _ = Render(UserLinkViewModel.Hidden);

        _locator.Calls.ShouldBeEmpty();
    }

    [Fact]
    public void Deleted_RendersExplanationWithoutLink()
    {
        var cut = Render(UserLinkViewModel.Deleted);

        cut.FindAll("a").ShouldBeEmpty();
        cut.Find(".join-user-link i").TextContent.ShouldBe("пользователь удалён");
        _locator.Calls.ShouldBeEmpty();
    }

    /// <summary>
    /// Старое имя компонента оставлено на один выпуск для bastilia-rating и рендерит то же самое.
    /// </summary>
    [Fact]
    public void ObsoleteUserLink_RendersAsJoinUserLink()
    {
#pragma warning disable CS0618 // старое имя проверяется намеренно
        var cut = _ctx.Render<UserLink>(p => p.Add(x => x.Model, UserLinkViewModel.Hidden));
#pragma warning restore CS0618

        cut.Find(".join-user-link i").TextContent.ShouldBe("скрыто");
    }

    private sealed class FakeUserLinkLocator : IUriLocator<UserLinkViewModel>
    {
        public List<UserLinkViewModel> Calls { get; } = [];

        public Uri GetUri(UserLinkViewModel target)
        {
            if (target.ViewMode == ViewMode.Hide)
            {
                throw new InvalidOperationException("Should not have url of hidden");
            }
            Calls.Add(target);
            return new Uri($"https://example.com/user/{target.UserId!.Value}");
        }
    }
}
