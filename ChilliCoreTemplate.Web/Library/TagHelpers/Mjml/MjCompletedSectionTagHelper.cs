using ChilliCoreTemplate.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.DependencyInjection;

namespace ChilliCoreTemplate.Web.TagHelpers;

//A checklist line in an email: a tick (or empty circle) icon then the text.
//<mj-completed-section content="Account created" />
//<mj-incompleted-section content="Add your first user" />
//Requires the following style to be defined in the <mj-head> section of the template
//@section Head
//{
//    <mj-style inline="inline">
//        .small { max-width: 20px !important; }
//    </mj-style>
//}

[HtmlTargetElement("mj-completed-section")]
public class MjCompletedSectionTagHelper : TagHelper
{
    public const string CompletedIcon = "~/Images/Icons/completed.png";
    public const string IncompleteIcon = "~/Images/Icons/incomplete.png";

    public string Content { get; set; }

    /// <summary>Overrides the tick icon</summary>
    public string Icon { get; set; }

    [HtmlAttributeNotBound]
    [ViewContext]
    public ViewContext ViewContext { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var config = ViewContext.HttpContext.RequestServices.GetService<ProjectSettings>();

        output.TagName = "mj-section";
        output.TagMode = TagMode.StartTagAndEndTag;

        output.Attributes.SetAttribute("background-color", "#FFFFFF");
        output.Attributes.SetAttribute("padding", "0 0 0 25px");

        output.Content.SetHtmlContent(Render(config, Content, Icon ?? CompletedIcon));
    }

    public static string Render(ProjectSettings config, string content, string icon)
    {
        return
        $@"<mj-group>
            <mj-column width=""20%"" css-class=""small"">
                <mj-image src=""{config.ResolveUrl(icon)}"" width=""20px"" height=""20px"" padding=""10px 0 0 0""></mj-image>
            </mj-column>
            <mj-column width=""80%"">
                <mj-text mj-class=""paragraph"" padding=""5px 0 0 10px"">{content}</mj-text>
            </mj-column>
        </mj-group>";
    }
}

[HtmlTargetElement("mj-incompleted-section")]
public class MjIncompletedSectionTagHelper : TagHelper
{
    public string Content { get; set; }

    /// <summary>Overrides the empty circle icon</summary>
    public string Icon { get; set; }

    [HtmlAttributeNotBound]
    [ViewContext]
    public ViewContext ViewContext { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var config = ViewContext.HttpContext.RequestServices.GetService<ProjectSettings>();

        output.TagName = "mj-section";
        output.TagMode = TagMode.StartTagAndEndTag;

        output.Attributes.SetAttribute("background-color", "#FFFFFF");
        output.Attributes.SetAttribute("padding", "0 0 0 25px");

        output.Content.SetHtmlContent(MjCompletedSectionTagHelper.Render(config, Content, Icon ?? MjCompletedSectionTagHelper.IncompleteIcon));
    }
}
