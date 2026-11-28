using ChilliSource.Core.Extensions;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Razor.TagHelpers;
using System.Text.Encodings.Web;

namespace ChilliCoreTemplate.Web.TagHelpers;

/// <summary>
/// Clickable card row with an image or icon, a title, a description and a right-hand slot for the content.
/// &lt;card-button icon="Edit" title="..." description="..."&gt;&lt;a ...&gt;&lt;/a&gt;&lt;/card-button&gt;
/// </summary>
[HtmlTargetElement("card-button")]
public class CardButtonTagHelper : TagHelper
{
    public string Image { get; set; }

    public IconType Icon { get; set; }

    public string IconClass { get; set; }

    public string Title { get; set; }

    public string Description { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var iconImage = Image != null
            ? $"<img src=\"{HtmlEncoder.Default.Encode(Image)}\" class=\"avatar rounded\">"
            : $"<i class=\"bi bi-{Icon.GetData<string>("Icon")} {IconClass}\" style=\"font-size: 1.5em;\"></i>";

        output.TagName = null;

        var pre = $"<div class=\"card clickable\"><div class=\"p-5\"><div class=\"justify-content-between align-items-center\"><div class=\"d-flex align-items-center\"><div>{iconImage}</div><div class=\"ms-4\"><span class=\"h5 mb-1\">{Title}</span> <span class=\"d-block text-sm text-muted\">{Description}</span></div><div class=\"ms-auto\">";

        output.PreContent.SetHtmlContent(new HtmlString(pre));

        var post = "</div></div></div></div></div>";
        output.PostContent.SetHtmlContent(new HtmlString(post));
    }
}
