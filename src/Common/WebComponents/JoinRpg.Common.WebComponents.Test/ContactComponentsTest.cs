using JoinRpg.Common.PrimitiveTypes;

namespace JoinRpg.Common.WebComponents.Test;

public class ContactComponentsTest
{
    [Fact]
    public void ContactLink_RootHasBlockClassAndNoInlineStyle()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinContactLink>(p => p
            .Add(x => x.Icon, JoinIconType.Email)
            .Add(x => x.Href, "mailto:test@example.com")
            .AddChildContent("test@example.com"));
        var root = cut.Find(".join-contact-link");
        root.HasAttribute("style").ShouldBeFalse();
        cut.FindAll("[style]").Where(e => e.TagName != "svg").ShouldBeEmpty();
        cut.Find(".join-contact-link__link").GetAttribute("href").ShouldBe("mailto:test@example.com");
    }

    [Fact]
    public void ContactLink_AdditionalAttributes_GoToLink_ClassAppended()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinContactLink>(p => p
            .Add(x => x.Href, "https://example.com")
            .AddUnmatched("class", "extra")
            .AddUnmatched("target", "_blank")
            .AddChildContent("пример"));
        var link = cut.Find("a");
        link.GetAttribute("target").ShouldBe("_blank");
        link.ClassList.ShouldContain("join-contact-link__link");
        link.ClassList.ShouldContain("extra");
        cut.Find(".join-contact-link").ClassList.ShouldNotContain("extra");
    }

    [Fact]
    public void ContactLink_WithoutHref_AdditionalAttributesGoToRoot()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinContactLink>(p => p
            .AddUnmatched("class", "extra")
            .AddUnmatched("data-test", "1")
            .AddChildContent("Камелот"));
        var root = cut.Find(".join-contact-link");
        root.ClassList.ShouldContain("extra");
        root.GetAttribute("data-test").ShouldBe("1");
    }

    [Fact]
    public void ContactLink_Collapse_RendersOnlyIconLinkWithAccessibleName()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinContactLink>(p => p
            .Add(x => x.Icon, JoinIconType.Email)
            .Add(x => x.Href, "mailto:test@example.com")
            .Add(x => x.Title, "test@example.com")
            .Add(x => x.Collapse, true)
            .AddChildContent("test@example.com"));
        var link = cut.Find("a");
        link.GetAttribute("href").ShouldBe("mailto:test@example.com");
        link.GetAttribute("aria-label").ShouldBe("test@example.com");
        link.TextContent.Trim().ShouldBeEmpty();
        cut.Find(".join-contact-link").ClassList.ShouldContain("join-contact-link--collapsed");
    }

    [Fact]
    public void ContactLink_Collapse_AdditionalAttributesGoToLink()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinContactLink>(p => p
            .Add(x => x.Icon, JoinIconType.Telegram)
            .Add(x => x.Href, "https://t.me/joinrpg")
            .Add(x => x.Title, "Telegram: joinrpg")
            .Add(x => x.Collapse, true)
            .AddUnmatched("class", "extra")
            .AddUnmatched("target", "_blank")
            .AddChildContent("joinrpg"));
        var link = cut.Find("a");
        link.GetAttribute("target").ShouldBe("_blank");
        link.ClassList.ShouldContain("join-icon-button");
        link.ClassList.ShouldContain("extra");
        var root = cut.Find(".join-contact-link");
        root.ClassList.ShouldNotContain("extra");
        root.HasAttribute("target").ShouldBeFalse();
    }

    [Fact]
    public void ContactLink_CollapseWithoutHref_RendersText()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinContactLink>(p => p
            .Add(x => x.Icon, JoinIconType.Phone)
            .Add(x => x.Collapse, true)
            .AddChildContent("спросить у мастера"));
        cut.Markup.ShouldContain("спросить у мастера");
        cut.FindAll("a").ShouldBeEmpty();
    }

    [Theory]
    [InlineData("email", "mailto:test@example.com", "Почта: test@example.com", JoinIconType.Email)]
    [InlineData("phone", "tel:+79161234567", "Телефон: +79161234567", JoinIconType.Phone)]
    [InlineData("telegram", "https://t.me/joinrpg", "Telegram: joinrpg", JoinIconType.Telegram)]
    [InlineData("vk", "https://vk.com/id123", "ВК: durov", JoinIconType.Vk)]
    [InlineData("lj", "https://someuser.lj.ru", "ЖЖ: someuser", JoinIconType.LiveJournal)]
    public void FamilyLink_Collapse_RendersSingleIconLinkWithAccessibleName(
        string kind,
        string expectedHref,
        string expectedLabel,
        JoinIconType expectedIcon)
    {
        using var ctx = new BunitContext();
        // Неподтверждённые контакты: в свёрнутом виде значка «не подтверждён» быть не должно.
        var (markup, links) = kind switch
        {
            "email" => Collapsed(ctx.Render<JoinEmailLink>(p => p.Add(x => x.Contact, new Email("test@example.com")).Add(x => x.Collapse, true))),
            "phone" => Collapsed(ctx.Render<JoinPhoneLink>(p => p.Add(x => x.Contact, new PhoneNumber("+79161234567")).Add(x => x.Collapse, true))),
            "telegram" => Collapsed(ctx.Render<JoinTelegramLink>(p => p
                .Add(x => x.Contact, new TelegramSocialLink(null, new PrefferedName("joinrpg"), isVerified: false))
                .Add(x => x.Collapse, true))),
            "vk" => Collapsed(ctx.Render<JoinVkLink>(p => p
                .Add(x => x.Contact, new VkSocialLink(123, new PrefferedName("durov"), isVerified: false))
                .Add(x => x.Collapse, true))),
            "lj" => Collapsed(ctx.Render<JoinLiveJournalLink>(p => p.Add(x => x.Contact, new LiveJournalId("someuser")).Add(x => x.Collapse, true))),
            _ => throw new ArgumentOutOfRangeException(nameof(kind)),
        };
        var link = links.ShouldHaveSingleItem();
        link.GetAttribute("href").ShouldBe(expectedHref);
        link.GetAttribute("aria-label").ShouldBe(expectedLabel);
        link.TextContent.Trim().ShouldBeEmpty();
        markup.ShouldContain(JoinIconDefinitions.Get(expectedIcon).IconName);
        markup.ShouldNotContain(JoinIconDefinitions.Get(JoinIconType.Info).IconName);
    }

    private static (string Markup, IReadOnlyList<AngleSharp.Dom.IElement> Links) Collapsed<TComponent>(IRenderedComponent<TComponent> cut)
        where TComponent : Microsoft.AspNetCore.Components.IComponent
        => (cut.Markup, cut.FindAll("a"));

    [Fact]
    public void FamilyLink_AdditionalAttributes_ForwardedToLink()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinEmailLink>(p => p
            .Add(x => x.Contact, new Email("test@example.com"))
            .AddUnmatched("class", "extra")
            .AddUnmatched("id", "support-email"));
        var link = cut.Find("a");
        link.Id.ShouldBe("support-email");
        link.ClassList.ShouldContain("extra");
        link.ClassList.ShouldContain("join-contact-link__link");
    }

    [Fact]
    public void EmailLink_Null_RendersNothing()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinEmailLink>(p => p.Add(x => x.Contact, null));
        cut.Markup.Trim().ShouldBeEmpty();
    }

    [Fact]
    public void EmailLink_WithValue_RendersMailtoLink()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinEmailLink>(p => p.Add(x => x.Contact, new Email("test@example.com")));
        cut.Find("a").GetAttribute("href").ShouldBe("mailto:test@example.com");
        cut.Find("a").TextContent.ShouldBe("test@example.com");
        cut.Markup.ShouldContain(JoinIconDefinitions.Get(JoinIconType.Email).IconName);
    }

    [Fact]
    public void PhoneLink_Null_RendersNothing()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinPhoneLink>(p => p.Add(x => x.Contact, null));
        cut.Markup.Trim().ShouldBeEmpty();
    }

    [Fact]
    public void PhoneLink_WithValue_RendersPhoneNumber()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinPhoneLink>(p => p.Add(x => x.Contact, new PhoneNumber("+79161234567")));
        cut.Markup.ShouldContain("+79161234567");
        cut.Markup.ShouldContain(JoinIconDefinitions.Get(JoinIconType.Phone).IconName);
    }

    [Theory]
    [InlineData("+79161234567", "tel:+79161234567")]
    [InlineData("8 (916) 123-45-67, после 18:00", "tel:89161234567")]
    [InlineData(" +7 916 123-45-67", "tel:+79161234567")]
    public void PhoneLink_WithValue_RendersTelLinkWithDigitsOnly(string phone, string expectedHref)
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinPhoneLink>(p => p.Add(x => x.Contact, new PhoneNumber(phone)));
        cut.Find("a").GetAttribute("href").ShouldBe(expectedHref);
    }

    [Fact]
    public void PhoneLink_WithoutDigits_RendersTextWithoutLink()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinPhoneLink>(p => p.Add(x => x.Contact, new PhoneNumber("спросить у мастера")));
        cut.Markup.ShouldContain("спросить у мастера");
        cut.FindAll("a").ShouldBeEmpty();
    }

    [Fact]
    public void TelegramLink_Null_RendersNothing()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinTelegramLink>(p => p.Add(x => x.Contact, null));
        cut.Markup.Trim().ShouldBeEmpty();
    }

    [Fact]
    public void TelegramLink_WithoutUserName_RendersNothing()
    {
        using var ctx = new BunitContext();
        var contact = new TelegramSocialLink(new TelegramChatId(123456));
        var cut = ctx.Render<JoinTelegramLink>(p => p.Add(x => x.Contact, contact));
        cut.Markup.Trim().ShouldBeEmpty();
    }

    [Fact]
    public void TelegramLink_WithUserName_RendersLink()
    {
        using var ctx = new BunitContext();
        var contact = new TelegramSocialLink(new TelegramChatId(123456), new PrefferedName("joinrpg"), isVerified: true);
        var cut = ctx.Render<JoinTelegramLink>(p => p.Add(x => x.Contact, contact));
        cut.Find("a").GetAttribute("href").ShouldBe("https://t.me/joinrpg");
        cut.Markup.ShouldContain(JoinIconDefinitions.Get(JoinIconType.Telegram).IconName);
        cut.Markup.ShouldNotContain(JoinIconDefinitions.Get(JoinIconType.Info).IconName);
    }

    [Fact]
    public void TelegramLink_UserNameWinsOverContact()
    {
        using var ctx = new BunitContext();
        var contact = new TelegramSocialLink(null, new PrefferedName("player"), isVerified: true);
        var cut = ctx.Render<JoinTelegramLink>(p => p
            .Add(x => x.Contact, contact)
            .Add(x => x.UserName, "joinrpg_help_bot"));
        cut.Find("a").GetAttribute("href").ShouldBe("https://t.me/joinrpg_help_bot");
    }

    [Fact]
    public void TelegramLink_NotVerified_ShowsUnverifiedIcon()
    {
        using var ctx = new BunitContext();
        var contact = new TelegramSocialLink(null, new PrefferedName("joinrpg"), isVerified: false);
        var cut = ctx.Render<JoinTelegramLink>(p => p.Add(x => x.Contact, contact));
        cut.Markup.ShouldContain("https://t.me/joinrpg");
        cut.Markup.ShouldContain(JoinIconDefinitions.Get(JoinIconType.Info).IconName);
    }

    [Fact]
    public void TelegramLink_Collapse_HidesUnverifiedIcon()
    {
        using var ctx = new BunitContext();
        var contact = new TelegramSocialLink(null, new PrefferedName("joinrpg"), isVerified: false);
        var cut = ctx.Render<JoinTelegramLink>(p => p
            .Add(x => x.Contact, contact)
            .Add(x => x.Collapse, true));
        cut.Find("a").GetAttribute("href").ShouldBe("https://t.me/joinrpg");
        cut.Markup.ShouldNotContain(JoinIconDefinitions.Get(JoinIconType.Info).IconName);
    }

#pragma warning disable CS0618 // Проверяем устаревшее имя, которое оставлено на один выпуск
    [Fact]
    public void ObsoleteTelegramLink_StillRendersByContact()
    {
        using var ctx = new BunitContext();
        var contact = new TelegramSocialLink(null, new PrefferedName("joinrpg"), isVerified: true);
        var cut = ctx.Render<TelegramLink>(p => p.Add(x => x.Contact, contact));
        cut.Find("a").GetAttribute("href").ShouldBe("https://t.me/joinrpg");
    }
#pragma warning restore CS0618

    [Fact]
    public void LiveJournalLink_Null_RendersNothing()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinLiveJournalLink>(p => p.Add(x => x.Contact, null));
        cut.Markup.Trim().ShouldBeEmpty();
    }

    [Fact]
    public void LiveJournalLink_WithValue_RendersLjLinkWithIcon()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinLiveJournalLink>(p => p.Add(x => x.Contact, new LiveJournalId("someuser")));
        cut.Find("a").GetAttribute("href").ShouldBe("https://someuser.lj.ru");
        cut.Markup.ShouldContain(JoinIconDefinitions.Get(JoinIconType.LiveJournal).IconName);
        cut.Markup.ShouldNotContain("ЖЖ:");
    }

    [Fact]
    public void VkLink_Null_RendersNothing()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinVkLink>(p => p.Add(x => x.Contact, null));
        cut.Markup.Trim().ShouldBeEmpty();
    }

    [Fact]
    public void VkLink_WithValue_RendersVkLinkWithIcon()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinVkLink>(p => p.Add(x => x.Contact, new VkSocialLink(123, isVerified: true)));
        cut.Find("a").GetAttribute("href").ShouldBe("https://vk.com/id123");
        cut.Markup.ShouldContain(JoinIconDefinitions.Get(JoinIconType.Vk).IconName);
        cut.Markup.ShouldNotContain("ВК:");
        cut.Markup.ShouldNotContain(JoinIconDefinitions.Get(JoinIconType.Info).IconName);
    }

    [Fact]
    public void VkLink_ByUserName_RendersLink()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinVkLink>(p => p.Add(x => x.UserName, new VkId("joinrpg")));
        cut.Find("a").GetAttribute("href").ShouldBe("https://vk.com/joinrpg");
    }

    [Fact]
    public void VkLink_NotVerified_ShowsUnverifiedIcon()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinVkLink>(p => p.Add(x => x.Contact, new VkSocialLink(123, isVerified: false)));
        cut.Markup.ShouldContain("https://vk.com/id123");
        cut.Markup.ShouldContain(JoinIconDefinitions.Get(JoinIconType.Info).IconName);
    }

    [Fact]
    public void VkLink_WithIdAndPrettyName_HrefByIdTextByPrettyName()
    {
        using var ctx = new BunitContext();
        var cut = ctx.Render<JoinVkLink>(p => p.Add(x => x.Contact, new VkSocialLink(123, new PrefferedName("durov"))));
        cut.Markup.ShouldContain("https://vk.com/id123");
        cut.Markup.ShouldNotContain("vk.com/durov");
        cut.Markup.ShouldContain(">durov<");
    }
}
