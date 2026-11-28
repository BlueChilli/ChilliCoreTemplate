using Microsoft.AspNetCore.Razor.TagHelpers;
using System;

namespace ChilliCoreTemplate.Web.TagHelpers;

/// <summary>
/// A coloured block inset from the email body: &lt;mj-colored-section color="#F2F7FF"&gt;...&lt;/mj-colored-section&gt;.
/// The side and bottom borders take the body colour so the block looks inset.
/// </summary>
[HtmlTargetElement("mj-colored-section")]
public class MjColoredSectionTagHelper : TagHelper
{
    [HtmlAttributeName("color")]
    public string Color { get; set; }

    /// <summary>The email body colour around the block</summary>
    [HtmlAttributeName("border-color")]
    public string BorderColor { get; set; } = "#FFFFFF";

    [HtmlAttributeName("side-border-width")]
    public string SideBorderWidth { get; set; } = "21px";

    [HtmlAttributeName("bottom-border-width")]
    public string BottomBorderWidth { get; set; } = "5px";

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (string.IsNullOrWhiteSpace(Color))
        {
            throw new ArgumentException("The 'color' attribute is required for <mj-colored-section>.");
        }

        output.TagName = "mj-section";
        output.TagMode = TagMode.StartTagAndEndTag;

        output.Attributes.SetAttribute("border-left", $"{SideBorderWidth} solid {BorderColor}");
        output.Attributes.SetAttribute("border-right", $"{SideBorderWidth} solid {BorderColor}");
        output.Attributes.SetAttribute("border-bottom", $"{BottomBorderWidth} solid {BorderColor}");
        output.Attributes.SetAttribute("background-color", Color);
        output.Attributes.SetAttribute("padding-top", "5px");
        output.Attributes.SetAttribute("padding-bottom", "5px");
    }
}
