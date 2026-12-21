using JoinRpg.Common.WebInfrastructure;
using JoinRpg.Common.WebInfrastructure.HtmlSanitize;
using Microsoft.Extensions.DependencyInjection;

namespace JoinRpg.Common.Telegram.Test;

public class TelegramHtmlSanitizerParityTest
{
    [Theory]
    [InlineData("<b>bold</b><strong>strong</strong><i>italic</i><em>emphasis</em><u>underline</u><ins>inserted</ins><s>strike</s><strike>strike</strike><del>deleted</del><code>code</code>")]
    [InlineData("<blockquote>quote</blockquote>")]
    [InlineData("<pre>code</pre>")]
    [InlineData("<h1>heading</h1>")]
    [InlineData("<unsupported>text</unsupported><script>alert(1)</script><img src=\"https://example.com/image.png\">")]
    [InlineData("<a href=\"https://example.com/?a=1&amp;b=2\" target=\"_self\" rel=\"opener\" onclick=\"alert(1)\">Example</a>")]
    [InlineData("<a href=\"javascript:alert(1)\" class=\"unsupported\">unsafe</a>")]
    [InlineData("<b class=\"unsupported\" data-id=\"1\">bold</b><span title=\"unsupported\">text</span>")]
    public void Prepare_WithInlineMarkup_MatchesTransitionalSanitizer(string html)
    {
        var expected = SanitizeWithTransitionalSanitizer(html);

        var actual = new TelegramHtmlPreparer().Prepare(html).Contents;

        actual.ShouldBe(expected);
    }

    [Fact]
    public void Prepare_WithBlocks_AddsNewlinesBeyondTransitionalSanitizer()
    {
        const string html = "<p>one</p><p>two</p>";
        SanitizeWithTransitionalSanitizer(html).ShouldBe("onetwo");

        var actual = new TelegramHtmlPreparer().Prepare(html).Contents;

        actual.ShouldBe("one\n\ntwo");
    }

    [Fact]
    public void Prepare_WithLongText_TruncatesBeyondTransitionalSanitizer()
    {
        var html = new string('x', 4097);
        SanitizeWithTransitionalSanitizer(html).ShouldBe(html);

        var actual = new TelegramHtmlPreparer().Prepare(html).Contents;

        actual.ShouldBe(new string('x', 4093) + "...");
    }

    private static string SanitizeWithTransitionalSanitizer(string html)
    {
        using var provider = new ServiceCollection().AddJoinHtmlSanitizers().BuildServiceProvider();
#pragma warning disable CS0618 // Проверка совместимости до удаления переходного санитайзера
        var sanitizer = provider.GetRequiredService<IJoinTelegramHtmlSanitizer>();
#pragma warning restore CS0618
        return sanitizer.Sanitize(html);
    }
}
