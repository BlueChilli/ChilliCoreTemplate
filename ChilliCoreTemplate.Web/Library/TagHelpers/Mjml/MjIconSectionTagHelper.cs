using ChilliCoreTemplate.Models;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;

namespace ChilliCoreTemplate.Web.TagHelpers;

/// <summary>
/// An email section with an icon on the left and a title and text on the right.
/// &lt;mj-iconsection icon-path="~/Images/Icons/..." title="..." content="..." /&gt; (multi-content joins lines with &lt;br&gt;)
/// </summary>
[HtmlTargetElement("mj-iconsection")]
public class MjIconSectionTagHelper : TagHelper
{
    public string IconPath { get; set; }

    public string Title { get; set; }

    public List<string> MultiContent { get; set; }

    public string Content
    {
        get
        {
            return MultiContent != null ? String.Join("<br>", MultiContent) : null;
        }
        set
        {
            MultiContent = value == null ? null : [value];
        }
    }

    [HtmlAttributeNotBound]
    [ViewContext]
    public ViewContext ViewContext { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var config = ViewContext.HttpContext.RequestServices.GetService<ProjectSettings>();

        output.TagName = "mj-section";
        output.TagMode = TagMode.StartTagAndEndTag;

        output.Attributes.SetAttribute("background-color", "#FFFFFF");
        output.Attributes.SetAttribute("padding", "12px 0 0 0");

        var innerHtml = $@"
               <mj-column width=""40px"" padding=""0"">
                    <mj-image src=""{config.ResolveUrl(IconPath)}"" width=""31px"" height=""31px"" padding=""10px 0 0 0""></mj-image>
                </mj-column>
                <mj-column width=""510px"" padding=""10"">
                    <mj-text mj-class=""paragraph"" font-weight=""600"" padding=""10px 25px 0 25px"">{Title}</mj-text>
                    <mj-text mj-class=""paragraph"">{Content}</mj-text>
                </mj-column>";
        output.Content.SetHtmlContent(innerHtml);
    }
}
