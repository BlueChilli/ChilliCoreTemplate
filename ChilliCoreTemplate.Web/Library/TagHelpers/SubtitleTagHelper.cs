using Microsoft.AspNetCore.Razor.TagHelpers;
using System;

namespace ChilliCoreTemplate.Web.TagHelpers;

/// <summary>
/// Section heading with an optional muted description underneath: &lt;sub-title description="..." level="4"&gt;Title&lt;/sub-title&gt;
/// </summary>
[HtmlTargetElement("sub-title")]
public class SubtitleTagHelper : TagHelper
{
    public string Description { get; set; }

    public int Level { get; set; } = 4;

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "div";
        output.Attributes.Add("class", "mb-3");
        var descriptionText = String.IsNullOrEmpty(Description) ? "" : $"<p class=\"text-muted text-multiline mb-0\">{Description}</p>";

        output.PreContent.SetHtmlContent($"<h{Level}>");
        output.PostContent.SetHtmlContent($"</h{Level}>{descriptionText}");
    }
}
