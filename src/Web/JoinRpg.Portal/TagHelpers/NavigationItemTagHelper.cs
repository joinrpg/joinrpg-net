using Microsoft.AspNetCore.Mvc.TagHelpers;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;

namespace JoinRpg.Portal.TagHelpers;

// Adapted from  https://raw.githubusercontent.com/dpaquette/TagHelperSamples/289d6afefeb88dd09ee83a191b57ee2f9e3b1e54/TagHelperSamples/src/TagHelperSamples.Bootstrap/NavLinkTagHelper.cs
public class NavLinkTagHelper : AnchorTagHelper
{
    public NavLinkTagHelper(IHtmlGenerator generator)
        : base(generator)
    {
    }

    public override async void Process(TagHelperContext context, TagHelperOutput output)
    {
        base.Process(context, output);

        var childContent = await output.GetChildContentAsync();
        var content = childContent.GetContent();
        output.TagName = "li";
        var hrefAttr = output.Attributes.FirstOrDefault(a => a.Name == "href");
        if (hrefAttr != null)
        {
            _ = output.Content.SetHtmlContent($@"<a href=""{hrefAttr.Value}"">{content}</a>");
            _ = output.Attributes.Remove(hrefAttr);
        }
        else
        {
            _ = output.Content.SetHtmlContent(content);
        }

        if (ShouldBeActive())
        {
            MakeActive(output);
        }
    }

    private bool ShouldBeActive()
    {
        var currentController = ViewContext.RouteData.Values["Controller"]?.ToString();
        var currentAction = ViewContext.RouteData.Values["Action"]?.ToString();
        var currentPage = ViewContext.RouteData.Values["page"]?.ToString();

        // Ссылка на Razor-страницу активна только на этой странице
        if (!string.IsNullOrWhiteSpace(Page) && !Page.Equals(currentPage, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(Controller) && !Controller.Equals(currentController?.ToLower(), StringComparison.CurrentCultureIgnoreCase))
        {
            return false;
        }

        if (!string.IsNullOrWhiteSpace(Action) && !Action.Equals(currentAction?.ToLower(), StringComparison.CurrentCultureIgnoreCase))
        {
            return false;
        }

        foreach (KeyValuePair<string, string> routeValue in RouteValues)
        {
            if (!ViewContext.RouteData.Values.ContainsKey(routeValue.Key) || ViewContext.RouteData.Values[routeValue.Key]?.ToString() != routeValue.Value)
            {
                return false;
            }
        }

        return true;
    }

    private void MakeActive(TagHelperOutput output)
    {
        var classAttr = output.Attributes.FirstOrDefault(a => a.Name == "class");
        if (classAttr == null)
        {
            classAttr = new TagHelperAttribute("class", "active");
            output.Attributes.Add(classAttr);
        }
        else if (classAttr.Value?.ToString()?.Contains("active") != true)
        {
            output.Attributes.SetAttribute("class", classAttr.Value == null
                ? "active"
                : classAttr.Value.ToString() + " active");
        }
    }

}
