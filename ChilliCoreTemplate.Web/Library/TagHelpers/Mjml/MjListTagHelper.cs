using Microsoft.AspNetCore.Razor.TagHelpers;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Web.TagHelpers;

/// <summary>
/// Bullet list in an MJML email, rendered as mj-raw table markup:
/// &lt;mj-list&gt;&lt;mj-list-item&gt;First&lt;/mj-list-item&gt;&lt;mj-list-item text="Second" /&gt;&lt;/mj-list&gt;
/// </summary>
[HtmlTargetElement("mj-list")]
public class MjListTagHelper : TagHelper
{
    // Left padding of the list container inside the table cell
    public string PaddingLeft { get; set; } = "50px";

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        // Render as mj-raw to preserve HTML for list structure inside MJML
        output.TagName = "mj-raw";
        output.TagMode = TagMode.StartTagAndEndTag;

        // Get inner content from mj-list-item children
        var childContent = await output.GetChildContentAsync();
        var itemsHtml = childContent.GetContent();

        var html = $@"
<tr>
    <td style=""vertical-align:top;padding-left:{PaddingLeft};"">
        <table border=""0"" cellpadding=""0"" cellspacing=""0"" role=""presentation"" width=""100%"">
            {itemsHtml}
        </table>
    </td>
</tr>";
        output.Content.SetHtmlContent(html);
    }
}

[HtmlTargetElement("mj-list-item", ParentTag = "mj-list")]
public class MjListItemTagHelper : TagHelper
{
    // If provided, used as the item's text; otherwise, child content is used
    public string Text { get; set; }

    // Bullet type (disc, circle, square)
    public string Type { get; set; } = "disc";

    public string Align { get; set; } = "left";

    // Defaults match the paragraph mj-class in _MjmlLayout; mj-raw content doesn't get mj-attributes
    public string FontFamily { get; set; } = "Open Sans, Helvetica, Arial";

    public string Color { get; set; } = "#000000";

    public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "mj-raw";
        output.TagMode = TagMode.StartTagAndEndTag;

        var content = Text;
        if (string.IsNullOrWhiteSpace(content))
        {
            var child = await output.GetChildContentAsync();
            content = child.GetContent();
        }

        var itemHtml = $@"
<tr>
    <td vertical-align=""top"" style=""font-size:0px;word-break:break-word;"">
        <ul role=""presentation"" class=""list-item-wrap"" align=""{Align}"" type=""{Type}""
            style=""color:{Color};font-family:{FontFamily};font-size:16px;font-weight:400;mso-line-height-rule:exactly;line-height:1.7;margin-top:0;margin-bottom:0;padding:0;"">
            <li role=""list-item"" class=""list-item"" style=""margin:0;padding:0;padding-left:3px;"">
                <span class=""list-item-text"" style=""color:{Color};text-align:{Align};"">{content}</span>
            </li>
        </ul>
    </td>
</tr>";

        output.Content.SetHtmlContent(itemHtml);
    }
}
