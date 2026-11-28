using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ChilliCoreTemplate.Web.TagHelpers;

//<readonly asp-for="ManagerId" text="John" /> => outputs a readonly input with value "John" and a hidden input with the actual value of ManagerId. This allows displaying a user-friendly name while still posting the actual value back to the server.
//<readonly asp-for="ManagerId" /> => outputs a readonly input with the formatted value of ManagerId and the name/id attributes set to ManagerId, allowing it to be included in form submissions without needing a hidden input.
[HtmlTargetElement("readonly", Attributes = ForAttributeName)]
public class ReadonlyTagHelper : TagHelper
{
    private const string ForAttributeName = "asp-for";

    private readonly IHtmlGenerator _htmlGenerator;

    public ReadonlyTagHelper(IHtmlGenerator htmlGenerator)
    {
        _htmlGenerator = htmlGenerator;
    }

    [HtmlAttributeName(ForAttributeName)]
    public ModelExpression For { get; set; }

    public string Text { get; set; }

    [HtmlAttributeNotBound]
    [ViewContext]
    public ViewContext ViewContext { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (For == null)
        {
            output.SuppressOutput();
            return;
        }

        var fullName = ViewContext.ViewData.TemplateInfo.GetFullHtmlFieldName(For.Name);
        var id = TagBuilder.CreateSanitizedId(fullName, "_");
        var modelValue = For.ModelExplorer.Model;
        var formattedValue = GetFormattedValue(modelValue);
        var additionalAttributes = GetAdditionalAttributes(output);

        var content = new HtmlContentBuilder();
        var hasText = Text != null;

        content.AppendHtml(BuildReadonlyInput(hasText ? Text : formattedValue, additionalAttributes, hasText ? null : (fullName, id)));

        if (hasText)
        {
            var hidden = _htmlGenerator.GenerateHidden(ViewContext, For.ModelExplorer, For.Name, modelValue, useViewData: false, htmlAttributes: null);
            content.AppendHtml(hidden);
        }

        output.TagName = null;
        output.Content.SetHtmlContent(content);
    }

    private static TagBuilder BuildReadonlyInput(string value, IDictionary<string, object> attributes, (string Name, string Id)? nameAndId)
    {
        var tag = new TagBuilder("input")
        {
            TagRenderMode = TagRenderMode.SelfClosing
        };

        tag.Attributes["type"] = "text";
        tag.Attributes["readonly"] = "readonly";
        tag.Attributes["value"] = value ?? string.Empty;
        tag.AddCssClass("form-control");
        tag.AddCssClass("form-control-readonly");

        if (nameAndId.HasValue)
        {
            tag.Attributes["name"] = nameAndId.Value.Name;
            tag.Attributes["id"] = nameAndId.Value.Id;
        }

        foreach (var attribute in attributes)
        {
            if (attribute.Key.Equals("class", StringComparison.OrdinalIgnoreCase))
            {
                tag.AddCssClass(attribute.Value?.ToString());
                continue;
            }

            if (attribute.Key.Equals("id", StringComparison.OrdinalIgnoreCase) || attribute.Key.Equals("name", StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            tag.Attributes[attribute.Key] = attribute.Value?.ToString();
        }

        return tag;
    }

    private string GetFormattedValue(object modelValue)
    {
        if (modelValue == null)
        {
            return string.Empty;
        }

        var format = For.Metadata.DisplayFormatString;
        if (!string.IsNullOrWhiteSpace(format))
        {
            if (format.Contains("{0"))
            {
                return string.Format(format, modelValue);
            }

            return string.Format("{0:" + format + "}", modelValue);
        }

        return modelValue.ToString();
    }

    private static IDictionary<string, object> GetAdditionalAttributes(TagHelperOutput output)
    {
        return output.Attributes
            .Where(a =>
                !a.Name.Equals(ForAttributeName, StringComparison.OrdinalIgnoreCase) &&
                !a.Name.Equals("text", StringComparison.OrdinalIgnoreCase))
            .ToDictionary(a => a.Name, a => a.Value, StringComparer.OrdinalIgnoreCase);
    }
}
