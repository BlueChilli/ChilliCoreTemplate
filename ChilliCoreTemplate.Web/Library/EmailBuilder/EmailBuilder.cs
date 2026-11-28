

using ChilliSource.Cloud.Web.MVC;
using HtmlAgilityPack;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Web;

namespace ChilliCoreTemplate.Web
{
    /// <summary>
    /// Email builder factory
    /// </summary>
    public static class EmailBuilder
    {
        /// <summary>
        /// Creates a default email builder.
        /// </summary>
        /// <param name="htmlHelper">A htmlHelper instance.</param>
        /// <param name="options">(Optional) An instance of DefaultEmailBuilderOptions</param>
        /// <returns>An email builder helper.</returns>
        public static DefaultEmailBuilder CreateDefault(IHtmlHelper htmlHelper, DefaultEmailBuilderOptions options = null)
        {
            options = options ?? new DefaultEmailBuilderOptions();

            return new DefaultEmailBuilder(htmlHelper, htmlHelper.GetUrlHelper(), options);
        }

        public static DefaultEmailBuilder CreateDefault(IHtmlHelper htmlHelper, IUrlHelper urlHelper, DefaultEmailBuilderOptions options = null)
        {
            options = options ?? new DefaultEmailBuilderOptions();

            return new DefaultEmailBuilder(htmlHelper, urlHelper, options);
        }

        /// <summary>
        /// Splits rich-text HTML (paragraphs and bullet lists) into paragraph strings for an MJML email.
        /// A paragraph starting with a line break starts a new paragraph; other paragraphs are joined with &lt;br&gt;.
        /// </summary>
        public static List<string> HtmlToMjmlParagraphs(HtmlDocument doc, string message)
        {
            var messageNodes = doc.DocumentNode.SelectNodes("//p | //ul");
            var content = new List<string>();

            var paragraph = String.Empty;
            if (messageNodes == null || messageNodes.Count == 0)
            {
                content.Add(message);

                return content;
            }
            foreach (var node in messageNodes)
            {
                if (node.Name == "p")
                {
                    if (paragraph == String.Empty)
                    {
                        paragraph = StartsWithEffectiveBr(node) ? InnerHtmlWithoutLeadingBr(node) : node.InnerHtml;
                    }
                    else if (StartsWithEffectiveBr(node))
                    {
                        content.Add(paragraph);
                        paragraph = String.IsNullOrEmpty(node.InnerText) ? String.Empty : InnerHtmlWithoutLeadingBr(node);
                    }
                    else
                    {
                        paragraph += $"<br>{node.InnerHtml}";
                    }
                }
                else if (node.Name == "ul")
                {
                    var listItems = node.SelectNodes("li");
                    if (listItems == null || listItems.Count == 0)
                    {
                        continue;
                    }
                    foreach (var listItem in listItems)
                    {
                        paragraph += $"<br>- {listItem.InnerText}";
                    }
                    content.Add(paragraph);
                    paragraph = String.Empty;
                }
            }
            if (!String.IsNullOrEmpty(paragraph))
            {
                content.Add(paragraph);
            }

            return content;
        }

        // Returns true when a node's only meaningful content is a <br>, even if wrapped
        // in inline elements (e.g. <b><br></b>, <span><br></span>).
        private static bool StartsWithEffectiveBr(HtmlNode node)
        {
            var first = node.FirstChild;
            while (first != null)
            {
                if (first.Name == "br") return true;
                // Drill into a single-child inline wrapper (no meaningful text of its own)
                if (string.IsNullOrWhiteSpace(first.InnerText) && first.ChildNodes.Count == 1)
                {
                    first = first.FirstChild;
                    continue;
                }
                return false;
            }
            return false;
        }

        // The node's inner HTML without the leading <br> that StartsWithEffectiveBr found, and without any inline wrapper
        // that held only that <br>: <b><br></b>Text gives Text.
        private static string InnerHtmlWithoutLeadingBr(HtmlNode node)
        {
            var clone = node.CloneNode(true);
            var current = clone.FirstChild;
            while (current != null && current.Name != "br")
            {
                current = current.FirstChild;
            }

            while (current != null && current != clone)
            {
                var parent = current.ParentNode;
                current.Remove();
                if (parent.HasChildNodes) break;
                current = parent;
            }

            return clone.InnerHtml;
        }
    }
}
