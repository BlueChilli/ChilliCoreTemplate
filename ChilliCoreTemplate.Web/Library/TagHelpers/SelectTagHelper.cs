using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Razor.TagHelpers;
using System.Net;
using System.Text;

namespace ChilliCoreTemplate.Web.TagHelpers;

/// <summary>
/// Renders a small select dropdown populated from a SelectList.
/// Usage: <select id="state-select" placeholder="Set state" select-list="Model.StateList" />
/// </summary>
[HtmlTargetElement("select", Attributes = "select-list")]
public class SelectTagHelper : TagHelper
{
    /// <summary>The id attribute for the rendered select element.</summary>
    public string Id { get; set; }

    /// <summary>The placeholder text shown as the first empty option.</summary>
    public string Placeholder { get; set; }

    /// <summary>The options to populate the dropdown with.</summary>
    public SelectList SelectList { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "select";
        output.TagMode = TagMode.StartTagAndEndTag;

        if (!string.IsNullOrEmpty(Id))
            output.Attributes.SetAttribute("id", Id);

        var existingClass = output.Attributes["class"]?.Value?.ToString() ?? string.Empty;
        var cssClass = string.IsNullOrWhiteSpace(existingClass)
            ? "form-select form-select-sm w-auto"
            : $"form-select form-select-sm w-auto {existingClass}";
        output.Attributes.SetAttribute("class", cssClass);

        var content = new StringBuilder();

        var promptText = Placeholder ?? "Select...";
        content.Append($"<option value=\"\">{WebUtility.HtmlEncode(promptText)}</option>");

        if (SelectList != null)
        {
            foreach (var item in SelectList)
            {
                var selected = item.Selected ? " selected" : string.Empty;
                var disabled = item.Disabled ? " disabled" : string.Empty;
                content.Append($"<option value=\"{WebUtility.HtmlEncode(item.Value)}\"{selected}{disabled}>{WebUtility.HtmlEncode(item.Text)}</option>");
            }
        }

        output.Content.SetHtmlContent(content.ToString());
    }
}
