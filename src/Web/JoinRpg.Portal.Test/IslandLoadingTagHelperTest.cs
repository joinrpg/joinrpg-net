using System.Text.Encodings.Web;
using AngleSharp.Html.Parser;
using JoinRpg.Portal.TagHelpers;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.FileProviders;

namespace JoinRpg.Portal.Test;

/// <summary>
/// Обёртка <c>&lt;island-loading&gt;</c>: до запуска WebAssembly на месте острова видно сообщение.
/// Прячет его правило site.css, которое опирается на то, что сообщение — единственный элемент обёртки.
/// </summary>
public class IslandLoadingTagHelperTest
{
    [Fact]
    public async Task MessageIsOnlyElement_UntilIslandRenders()
    {
        var services = new ServiceCollection();
        _ = services.AddLogging();
        _ = services.AddSingleton<IConfiguration>(new ConfigurationBuilder().Build());
        _ = services.AddSingleton<IWebHostEnvironment>(new FakeEnvironment());
        _ = services.AddRazorComponents();
        _ = services.AddMvcCore().AddViews();
        using var provider = services.BuildServiceProvider();
        using var scope = provider.CreateScope();
        var httpContext = new DefaultHttpContext { RequestServices = scope.ServiceProvider };
        httpContext.Request.Scheme = "https";
        httpContext.Request.Host = new HostString("joinrpg.ru");

        var tagHelper = new IslandLoadingTagHelper
        {
            Message = "Расходы загружаются…",
            ViewContext = new ViewContext { HttpContext = httpContext },
        };
        var output = new TagHelperOutput(
            "island-loading",
            [],
            (_, _) => Task.FromResult<TagHelperContent>(new DefaultTagHelperContent()));
        // Так приходит с сервера остров без пререндера — комментарием, а не элементом.
        _ = output.Content.SetHtmlContent("<!--Blazor:{}-->");

        await tagHelper.ProcessAsync(new TagHelperContext([], new Dictionary<object, object>(), "test"), output);

        var wrapper = new HtmlParser().ParseDocument(await WriteLikeRazorAsync(output)).QuerySelector("div.island-loading").ShouldNotBeNull();
        var message = wrapper.Children.ShouldHaveSingleItem();
        message.ClassList.ShouldContain("island-loading__message");
        message.GetAttribute("role").ShouldBe("status");
        message.TextContent.ShouldContain("Расходы загружаются…");
        wrapper.InnerHtml.ShouldContain("<!--Blazor:{}-->");
    }

    /// <summary>
    /// Пишет разметку как Razor: содержимое тег-хелпера перекладывается в буфер страницы, а компоненты
    /// Blazor пишутся асинхронно — синхронный <c>WriteTo</c> для них бросает исключение.
    /// </summary>
    private static async Task<string> WriteLikeRazorAsync(TagHelperOutput output)
    {
        var buffer = new EntryCollector();
        ((IHtmlContentContainer)output).MoveTo(buffer);

        using var writer = new StringWriter();
        foreach (var entry in buffer.Entries)
        {
            if (entry is IHtmlAsyncContent asyncContent)
            {
                await asyncContent.WriteToAsync(writer);
            }
            else
            {
                entry.WriteTo(writer, HtmlEncoder.Default);
            }
        }
        return writer.ToString();
    }

    /// <summary>Буфер страницы: просто список того, что в него переложили.</summary>
    private sealed class EntryCollector : IHtmlContentBuilder
    {
        public List<IHtmlContent> Entries { get; } = [];

        public IHtmlContentBuilder Append(string unencoded) => Add(new HtmlString(HtmlEncoder.Default.Encode(unencoded)));

        public IHtmlContentBuilder AppendHtml(string encoded) => Add(new HtmlString(encoded));

        public IHtmlContentBuilder AppendHtml(IHtmlContent content) => Add(content);

        public IHtmlContentBuilder Clear()
        {
            Entries.Clear();
            return this;
        }

        public void CopyTo(IHtmlContentBuilder builder) => throw new NotSupportedException();

        public void MoveTo(IHtmlContentBuilder builder) => throw new NotSupportedException();

        public void WriteTo(TextWriter writer, HtmlEncoder encoder) => throw new NotSupportedException();

        private EntryCollector Add(IHtmlContent content)
        {
            Entries.Add(content);
            return this;
        }
    }

    private sealed class FakeEnvironment : IWebHostEnvironment
    {
        public string WebRootPath { get; set; } = "";
        public IFileProvider WebRootFileProvider { get; set; } = new NullFileProvider();
        public string ApplicationName { get; set; } = "JoinRpg.Portal";
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
        public string ContentRootPath { get; set; } = "";
        public string EnvironmentName { get; set; } = "Production";
    }
}
