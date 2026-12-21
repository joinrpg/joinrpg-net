using System.Net;
using System.Text.Json;
using JoinRpg.Common.PrimitiveTypes;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace JoinRpg.Common.Telegram.Test;

public class TelegramHtmlPreparerTest
{
    [Fact]
    public void Prepare_WithParagraphs_NormalizesBlocksAndNewlines()
    {
        var result = Prepare("<p>Добрый день!</p>\n<p>Тест</p>");

        result.Contents.ShouldBe("Добрый день!\n\nТест");
    }

    [Fact]
    public void Prepare_WithAdjacentBlocksAndBreaks_AddsRequiredNewlines()
    {
        var result = Prepare("<div>one<br>two</div><ul><li>three</li><li>four</li></ul><p>five</p>");

        result.Contents.ShouldBe("one\ntwo\n\n• three\n• four\n\nfive");
    }

    [Fact]
    public void Prepare_WithSupportedBlockMarkup_PreservesMarkupAndSeparation()
    {
        var result = Prepare("<blockquote>quote</blockquote><pre>code</pre>");

        result.Contents.ShouldBe("<blockquote>quote</blockquote>\n\n<pre>code</pre>");
    }

    [Fact]
    public void Prepare_WithMarkdigParagraphsAndLists_AddsMarkersAndEmptyLines()
    {
        // Markdig: "Абзац\n\n- один\n- два\n\n1. три"
        var result = Prepare("<p>Абзац</p>\n<ul>\n<li>один</li>\n<li>два</li>\n</ul>\n<ol>\n<li>три</li>\n</ol>\n");

        result.Contents.ShouldBe("Абзац\n\n• один\n• два\n\n1. три");
    }

    [Fact]
    public void Prepare_WithOrderedListStart_NumbersFromStart()
    {
        var result = Prepare("<ol start=\"3\">\n<li>три</li>\n<li>четыре</li>\n</ol>\n");

        result.Contents.ShouldBe("3. три\n4. четыре");
    }

    [Fact]
    public void Prepare_WithNestedLists_MarksEveryLevelWithoutEmptyLines()
    {
        var result = Prepare(
            "<ul>\n<li>a\n<ol>\n<li>b</li>\n<li>c</li>\n</ol>\n</li>\n<li>d</li>\n</ul>\n<p>после</p>\n");

        result.Contents.ShouldBe("• a\n1. b\n2. c\n• d\n\nпосле");
    }

    [Fact]
    public void Prepare_WithLooseList_PutsMarkerBeforeItemText()
    {
        // Markdig кладёт текст пунктов «рыхлого» списка в <p>.
        var result = Prepare("<ul>\n<li>\n<p>один</p>\n</li>\n<li>\n<p>два</p>\n</li>\n</ul>\n<p>после</p>\n");

        result.Contents.ShouldBe("• один\n• два\n\nпосле");
    }

    [Fact]
    public void Prepare_WithMarkdigHardBreak_DoesNotDoubleNewline()
    {
        var result = Prepare("<p>строка<br />\nперенос</p>\n");

        result.Contents.ShouldBe("строка\nперенос");
    }

    [Fact]
    public void Prepare_WithMarkdigCodeBlock_KeepsNewlinesInsidePre()
    {
        var result = Prepare("<p>код:</p>\n<pre><code>one\n\n\n\ntwo\n</code></pre>\n<p>после</p>\n");

        result.Contents.ShouldBe("код:\n\n<pre><code>one\n\n\n\ntwo\n</code></pre>\n\nпосле");
    }

    [Fact]
    public void Prepare_WithItemStartingWithNestedList_DoesNotAddEmptyMarker()
    {
        var result = Prepare("<ul><li><ul><li>x</li></ul></li><li>y</li></ul>");

        result.Contents.ShouldBe("• x\n• y");
    }

    [Fact]
    public void Prepare_WithBreakAtEndOfInlineElement_DoesNotDoubleNewline()
    {
        var result = Prepare("<p><strong>a<br></strong>\nb</p>");

        result.Contents.ShouldBe("<strong>a</strong>\nb");
    }

    [Theory]
    [InlineData("<p></p><p>a</p>")]
    [InlineData("<h1>Заголовок</h1>\n<p>a</p>")]
    public void Prepare_WithRemovedLeadingBlock_DoesNotStartWithNewlines(string html)
    {
        var result = Prepare(html);

        result.Contents.ShouldBe("a");
    }

    [Fact]
    public void Prepare_WithManyEmptyLines_CollapsesToOneEmptyLine()
    {
        var result = Prepare("one\n\n\n\ntwo<br><br><br>three");

        result.Contents.ShouldBe("one\n\ntwo\n\nthree");
    }

    [Fact]
    public void Prepare_WithWindowsNewlines_NormalizesToLf()
    {
        var result = Prepare("one\r\ntwo\rthree");

        result.Contents.ShouldBe("one\ntwo\nthree");
    }

    [Fact]
    public void Prepare_WithXss_RemovesActiveContentAndUnsafeUrls()
    {
        var result = Prepare(
            "<script>alert(1)</script><style>body{display:none}</style>" +
            "<b onclick=\"alert(2)\">safe</b><a href=\"javascript:alert(3)\">bad</a>");

        result.Contents.ShouldBe("<b>safe</b>bad");
    }

    [Fact]
    public void Prepare_WithAllowedLink_PreservesHrefAndEnforcesSafeAttributes()
    {
        var result = Prepare(
            "<a href=\"https://example.com/?a=1&amp;b=2\" target=\"_self\" rel=\"opener\" onclick=\"alert(1)\">Example</a>");

        result.Contents.ShouldBe(
            "<a href=\"https://example.com/?a=1&amp;b=2\" target=\"_blank\" rel=\"nofollow\">Example</a>");
    }

    [Fact]
    public void Prepare_WithUnsupportedAttributes_RemovesOnlyAttributes()
    {
        var result = Prepare("<b class=\"unsupported\" data-id=\"1\">bold</b><span title=\"unsupported\">text</span>");

        result.Contents.ShouldBe("<b>bold</b>text");
    }

    [Fact]
    public void Prepare_WithNestedInlineTags_PreservesValidNesting()
    {
        var result = Prepare("<b>bold <i>both</i></b>");

        result.Contents.ShouldBe("<b>bold <i>both</i></b>");
    }

    [Fact]
    public void Prepare_WithEntities_CountsDecodedTextAndKeepsEntitiesValid()
    {
        var result = Prepare("&lt;b&gt; &amp; &#x1F600;");

        WebUtility.HtmlDecode(result.Contents).ShouldBe("<b> & 😀");
        result.Contents.ShouldContain("&lt;b&gt;");
        result.Contents.ShouldContain("&amp;");
    }

    [Fact]
    public void Prepare_WithExactly4096VisibleCharacters_DoesNotTruncate()
    {
        var input = new string('x', 4096);

        var result = Prepare(input);

        result.Contents.ShouldBe(input);
    }

    [Fact]
    public void Prepare_With4097VisibleCharacters_TruncatesTo4096IncludingSuffix()
    {
        var result = Prepare(new string('x', 4097));

        result.Contents.ShouldBe(new string('x', 4093) + "...");
        result.Contents.Length.ShouldBe(4096);
    }

    [Fact]
    public void Prepare_WithLongPlainText_EndsWithSuffix()
    {
        var result = Prepare(new string('x', 5000));

        result.Contents.ShouldEndWith("...");
        result.Contents.Length.ShouldBe(4096);
    }

    [Fact]
    public void Prepare_WithEmojiEndingAt4096Utf16Units_DoesNotTruncate()
    {
        var input = new string('x', 4094) + "😀";

        var result = Prepare(input);

        WebUtility.HtmlDecode(result.Contents).ShouldBe(input);
    }

    [Fact]
    public void Prepare_WithEmojiExceeding4096Utf16Units_Truncates()
    {
        var input = new string('x', 4095) + "😀";

        var result = Prepare(input);

        WebUtility.HtmlDecode(result.Contents).ShouldBe(new string('x', 4093) + "...");
    }

    [Fact]
    public void Prepare_WithManyEmoji_LimitsLengthInUtf16Units()
    {
        // 4060 code points, но 4120 UTF-16 code units — Telegram такое отклонит (#6479).
        var input = new string('x', 4000) + string.Concat(Enumerable.Repeat("😀", 60));

        var result = Prepare(input);

        WebUtility.HtmlDecode(result.Contents)
            .ShouldBe(new string('x', 4000) + string.Concat(Enumerable.Repeat("😀", 46)) + "...");
    }

    [Fact]
    public void Prepare_WithEmojiEntityInsideTagAtTruncationBoundary_DoesNotSplitSurrogatePair()
    {
        var input = $"<b>{new string('x', 4092)}&#128512;overflow</b>";

        var result = Prepare(input);

        result.Contents.ShouldBe($"<b>{new string('x', 4092)}</b>...");
    }

    [Fact]
    public void Prepare_WithEmojiFittingBeforeSuffix_KeepsEmoji()
    {
        var input = new string('x', 4091) + "😀" + "overflow";

        var result = Prepare(input);

        WebUtility.HtmlDecode(result.Contents).ShouldBe(new string('x', 4091) + "😀...");
        WebUtility.HtmlDecode(result.Contents).Length.ShouldBe(4096);
    }

    [Fact]
    public void Prepare_WithEmojiAtTruncationBoundary_DoesNotSplitSurrogatePair()
    {
        var input = new string('x', 4092) + "😀" + "overflow";

        var result = Prepare(input);

        WebUtility.HtmlDecode(result.Contents).ShouldBe(new string('x', 4092) + "...");
        result.Contents.ShouldNotContain("\uFFFD");
    }

    [Fact]
    public void Prepare_WithEntityAtTruncationBoundary_DoesNotBreakEntity()
    {
        var input = new string('x', 4092) + "&amp;overflow";

        var result = Prepare(input);

        result.Contents.ShouldBe(new string('x', 4092) + "&amp;...");
    }

    [Fact]
    public void Prepare_WithTruncationInsideLink_PreservesUrlAndPlacesSuffixOutsideLink()
    {
        var url = "https://example.com/a/very/long/path?first=1&amp;second=2";
        var input = $"<a href=\"{url}\">{new string('x', 5000)}</a>";

        var result = Prepare(input);

        result.Contents.ShouldBe(
            $"<a href=\"{url}\" target=\"_blank\" rel=\"nofollow\">{new string('x', 4093)}</a>...");
        result.Contents.ShouldContain(url);
    }

    [Fact]
    public void Prepare_WithTruncationInsideNestedTags_ClosesTagsBeforeSuffix()
    {
        var input = $"<b><i>{new string('x', 5000)}</i></b>";

        var result = Prepare(input);

        result.Contents.ShouldBe($"<b><i>{new string('x', 4093)}</i></b>...");
    }

    [Fact]
    public void Prepare_WithTruncationAcrossInlineElements_RemovesEmptyTrailingElement()
    {
        var input = $"<b>{new string('x', 4093)}</b><i>overflow</i>";

        var result = Prepare(input);

        result.Contents.ShouldBe($"<b>{new string('x', 4093)}</b>...");
    }

    [Fact]
    public void Prepare_DoesNotChangeInputString()
    {
        var input = $"<b>{new string('x', 5000)}</b>";
        var original = new string(input.AsSpan());

        _ = Prepare(input);

        input.ShouldBe(original);
    }

    [Fact]
    public void AddJoinRpgTelegram_RegistersSingletonPreparerSafeForConcurrentCalls()
    {
        using var provider = new ServiceCollection()
            .AddJoinRpgTelegram(CreateConfiguration())
            .BuildServiceProvider();
        var preparer = provider.GetRequiredService<ITelegramHtmlPreparer>();

        preparer.ShouldBeSameAs(provider.GetRequiredService<ITelegramHtmlPreparer>());
        _ = Parallel.For(0, 100, index =>
        {
            var input = $"<p>message {index}</p><script>alert({index})</script>";
            preparer.Prepare(input).Contents.ShouldBe($"message {index}");
        });
    }

    [Fact]
    public async Task SendAsync_DoesNotCallPreparer()
    {
        var handler = new TelegramBotApiTestHandler(
            HttpStatusCode.OK,
            """{"ok":true,"result":{"message_id":456,"date":1700000000,"chat":{"id":123456789,"type":"private"}}}""");
        var services = new ServiceCollection()
            .AddLogging()
            .AddJoinRpgTelegram(CreateConfiguration());
        services.Replace(ServiceDescriptor.Singleton<ITelegramHtmlPreparer>(new ThrowingTelegramHtmlPreparer()));
        _ = services.AddHttpClient(TelegramHttpClientFactory.HttpClientName)
            .ConfigurePrimaryHttpMessageHandler(() => handler);
        using var provider = services.BuildServiceProvider();
        var text = "<unsupported>" + new string('x', 5000) + "</unsupported>";
        var message = new TelegramOutgoingMessage(
            new TelegramChatId(123456789),
            text,
            TelegramTextFormat.Html);

        var result = await provider.GetRequiredService<ITelegramServiceFactory>().GetSender().SendAsync(message);

        result.ShouldBe(new TelegramSendSucceeded(456));
        var request = handler.Requests.ShouldHaveSingleItem();
        using var json = JsonDocument.Parse(request.Content.ShouldNotBeNull());
        json.RootElement.GetProperty("text").GetString().ShouldBe(text);
    }

    private static TelegramHtmlString Prepare(string html) => new TelegramHtmlPreparer().Prepare(html);

    private static IConfiguration CreateConfiguration()
        => new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Telegram:BotId"] = "123",
            ["Telegram:BotSecret"] = "bot-secret",
        }).Build();

    private sealed class ThrowingTelegramHtmlPreparer : ITelegramHtmlPreparer
    {
        public TelegramHtmlString Prepare(string html)
            => throw new InvalidOperationException("SendAsync must not prepare HTML.");
    }
}
