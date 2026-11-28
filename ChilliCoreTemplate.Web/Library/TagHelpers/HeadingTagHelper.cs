using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Razor.TagHelpers;
using System;
using System.Linq;
using System.Text.Encodings.Web;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Web.TagHelpers
{
    internal static class HeadingTitle
    {
        /// <summary>
        /// HTML-encodes a heading title to prevent XSS, allowing only &lt;strong&gt; tags through.
        /// To allow more tags (&lt;b&gt; etc.), switch to a whitelist of tags here.
        /// </summary>
        public static string Encode(string title)
        {
            if (String.IsNullOrEmpty(title)) return "";

            return HtmlEncoder.Default.Encode(title)
                .Replace("&lt;strong&gt;", "<strong>")
                .Replace("&lt;/strong&gt;", "</strong>");
        }
    }

    public class HeadingsCardTagHelper : TagHelper
    {
        public HeadingSkin Skin { get; set; }

        public override void Init(TagHelperContext context)
        {
            context.Items.Add("Skin", Skin);
        }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            output.TagName = "div";
            output.Attributes.AppendAttribute("class", "card");
        }
    }

    public class HeadingsTitleTagHelper : TagHelper
    {
        public HeadingSkin Skin { get; set; }

        public override void Init(TagHelperContext context)
        {
            if (context.Items.ContainsKey("Skin"))
                Skin = (HeadingSkin)context.Items["Skin"];
            else
                context.Items.Add("Skin", Skin);
        }

        public string Title { get; set; }

        public string Description { get; set; }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            output.TagName = "div";
            output.Attributes.AppendAttribute("class", $"card-header d-flex align-items-center {(Skin == HeadingSkin.Compact ? "border-bottom h3" : "")}");

            output.PreContent.AppendHtml("<h5>").AppendHtml(HeadingTitle.Encode(Title)).AppendHtml(" ");
            if (!String.IsNullOrEmpty(Description))
            {
                output.PreContent.AppendHtml("<div class=\"text-sm text-muted\">").Append(Description).AppendHtml("</div>");
            }
            output.PreContent.AppendHtml("</h5>");
        }
    }

    /// <summary>
    /// Will create card wrapper if title passed in (shortcut instead of using headings-card and headings-title)
    /// </summary>
    public class HeadingsTagHelper : TagHelper
    {
        public HeadingSkin Skin { get; set; }

        public override void Init(TagHelperContext context)
        {
            if (context.Items.ContainsKey("Skin"))
                Skin = (HeadingSkin)context.Items["Skin"];
            else
                context.Items.Add("Skin", Skin);
        }

        public string Title { get; set; }

        public string Description { get; set; }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            output.TagName = null;

            var title = "";
            var hasTitle = !String.IsNullOrEmpty(Title);
            if (hasTitle)
            {
                var @class = context.AllAttributes.Any(x => x.Name == "class") ? context.AllAttributes["class"].Value : "";
                var encodedTitle = HeadingTitle.Encode(Title);

                title = Skin == HeadingSkin.Standard
                    ? $"<div class=\"card\"><div class=\"card-header {@class}\">{encodedTitle}</div>"
                    : $"<div class=\"card\"><div class=\"card-header border-bottom {@class}\"><h3 class=\"h3\">{encodedTitle}</h3></div>";
            }
            var wrapperClass = Skin == HeadingSkin.Standard ? "list-group" : "card-body";
            output.PreContent.SetHtmlContent($"{title}<div class=\"{wrapperClass}\">");
            output.PostContent.SetHtmlContent($"</div>{(hasTitle ? "</div>" : "")}");
        }
    }

    public class HeadingSubtitleTagHelper : TagHelper
    {
        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            var skin = (HeadingSkin)context.Items["Skin"];

            if (skin == HeadingSkin.Standard)
            {
                output.TagName = null;
            }
            else
            {
                output.TagName = "h4";
                output.Attributes.AppendAttribute("class", "h4 mb-2");
            }
        }
    }

    public class HeadingTagHelper : TagHelper
    {
        public string Title { get; set; }

        public bool PreWrap { get; set; }

        public HeadingFormat Format { get; set; }

        public string Tooltip { get; set; }

        public override void Init(TagHelperContext context)
        {
            context.Items[typeof(HeadingActionSlot)] = new HeadingActionSlot();
        }

        public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
        {
            if (ConditionTagHelper.IsFalse(context))
            {
                output.SuppressOutput();
                return;
            }

            var skin = context.Items.ContainsKey("Skin") ? (HeadingSkin)context.Items["Skin"] : HeadingSkin.Standard;
            output.TagName = null;
            var title = HeadingTitle.Encode(Title);

            //Children render first so a <heading-action> has filled the slot before the title is written.
            output.Content.SetHtmlContent(await output.GetChildContentAsync());
            var action = ActionHtml(((HeadingActionSlot)context.Items[typeof(HeadingActionSlot)]).Content);
            var titleLineClass = action == "" ? "" : " class=\"d-flex align-items-center\"";

            //Tooltip stays raw - bootstrap renders it with data-bs-html="true".
            var toolTipHtml = "";
            if (!String.IsNullOrEmpty(Tooltip))
            {
                toolTipHtml = $" <i class=\"bi bi-question-circle-fill\" data-bs-toggle=\"tooltip\" data-bs-original-title=\"{Tooltip}\" data-bs-html=\"true\"></i>";
            }

            if (Format == HeadingFormat.Inline)
            {
                var content = skin == HeadingSkin.Standard
                    ? $"<div class=\"list-group-item d-flex justify-content-between align-items-start\"><div class=\"ms-2\"><div{titleLineClass}><strong>{title}</strong>{toolTipHtml}{action}</div></div>{(PreWrap ? "<span style=\"white-space: pre-wrap\">" : "")}"
                    : $"<div class=\"row mb-2\"><div class=\"col-4 font-semibold{(action == "" ? "" : " d-flex align-items-center")}\">{title}{toolTipHtml}{action}</div><div class=\"col-8\">";

                output.PreContent.SetHtmlContent(content);
                output.PostContent.SetHtmlContent(skin == HeadingSkin.Standard ? $"{(PreWrap ? "</span>" : "")}</div>" : "</div></div>");
            }
            else
            {
                output.PreContent.SetHtmlContent($"<div class=\"list-group-item\"><div class=\"ms-2\"><div{titleLineClass}><strong>{title}</strong>{toolTipHtml}{action}</div></div><div class=\"ms-2 mt-4\">");
                output.PostContent.SetHtmlContent("</div></div>");
            }
        }

        private static string ActionHtml(IHtmlContent action)
        {
            if (action == null) return "";

            using var writer = new System.IO.StringWriter();
            action.WriteTo(writer, HtmlEncoder.Default);
            return $"<span class=\"ms-2\">{writer}</span>";
        }
    }

    // Shared through TagHelperContext.Items: the <heading> creates it, its <heading-action> child fills it.
    internal class HeadingActionSlot
    {
        public IHtmlContent Content { get; set; }
    }

    /// <summary>
    /// A row-level action (usually an icon Edit button) rendered straight after the heading's title, so it stays put
    /// however long the value is. Must be a direct child of &lt;heading&gt;.
    /// </summary>
    [HtmlTargetElement("heading-action", ParentTag = "heading")]
    public class HeadingActionTagHelper : TagHelper
    {
        public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
        {
            if (ConditionTagHelper.IsFalse(context))
            {
                output.SuppressOutput();
                return;
            }

            var content = await output.GetChildContentAsync();
            if (!content.IsEmptyOrWhiteSpace)
            {
                ((HeadingActionSlot)context.Items[typeof(HeadingActionSlot)]).Content = content;
            }
            output.SuppressOutput();
        }
    }

    public class HeadingItemsTagHelper : TagHelper
    {
        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            output.TagName = null;

            output.PreContent.SetHtmlContent($"<div class=\"d-flex flex-column\">");
            output.PostContent.SetHtmlContent($"</div>");
        }
    }

    public class HeadingItemTagHelper : TagHelper
    {
        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            output.TagName = null;

            output.PreContent.SetHtmlContent($"<div class=\"mb-1\">");
            output.PostContent.SetHtmlContent($"</div>");
        }
    }
}

namespace ChilliCoreTemplate.Web
{
    public enum HeadingSkin
    {
        Standard,
        Compact
    }

    public enum HeadingFormat
    {
        Inline,
        Under
    }
}
