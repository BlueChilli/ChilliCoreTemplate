using HtmlAgilityPack;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace ChilliCoreTemplate.Models;

/// <summary>
/// Compares two HTML fragments for semantic equivalence, tolerating the formatting rewrites that
/// third party editors apply on a round trip (re-indentation, wrapper elements, injected attributes
/// such as data-list-item-id or rel="noopener noreferrer") while still detecting changes to the
/// visible text, the element structure or a link target.
/// </summary>
public static class HtmlComparer
{
    /// <summary>Attributes that carry meaning for us. Everything else is treated as editor noise.</summary>
    private static readonly HashSet<string> ComparedAttributes = new(StringComparer.OrdinalIgnoreCase)
    {
        "href",
        "src"
    };

    /// <summary>Elements that contribute no meaning of their own; their children are emitted in their place.</summary>
    private static readonly HashSet<string> TransparentElements = new(StringComparer.OrdinalIgnoreCase)
    {
        "html",
        "head",
        "body",
        "div",
        "span"
    };

    private static readonly Regex WhitespaceRuns = new(@"\s+", RegexOptions.Compiled);

    /// <summary>
    /// Checks two HTML fragments are equivalent, ignoring formatting differences. Case insensitive.
    /// </summary>
    public static bool SameHtml(this string left, string right)
    {
        return String.Equals(Normalize(left), Normalize(right), StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Reduces an HTML fragment to a canonical form: whitespace collapsed, entities decoded, comments
    /// and transparent wrapper elements removed, and all attributes dropped except
    /// <see cref="ComparedAttributes"/>. Exposed so tests and debugging can see why two fragments differ.
    /// </summary>
    public static string Normalize(string html)
    {
        if (String.IsNullOrWhiteSpace(html)) return String.Empty;

        var document = new HtmlDocument();
        document.LoadHtml(html);

        var builder = new StringBuilder();
        AppendNode(document.DocumentNode, builder);
        return builder.ToString().Trim();
    }

    private static void AppendNode(HtmlNode node, StringBuilder builder)
    {
        switch (node.NodeType)
        {
            case HtmlNodeType.Comment:
                return;

            case HtmlNodeType.Text:
                var text = CollapseWhitespace(HtmlEntity.DeEntitize(node.InnerText));
                if (text.Length == 0) return;
                // Trailing space keeps adjacent text tokens apart once a transparent element between
                // them has been removed, so "foo bar" never collapses to "foobar".
                builder.Append(text).Append(' ');
                return;

            case HtmlNodeType.Document:
                AppendChildren(node, builder);
                return;

            default:
                if (TransparentElements.Contains(node.Name))
                {
                    AppendChildren(node, builder);
                    return;
                }

                builder.Append('<').Append(node.Name.ToLowerInvariant());
                foreach (var attribute in node.Attributes
                    .Where(x => ComparedAttributes.Contains(x.Name))
                    .OrderBy(x => x.Name, StringComparer.OrdinalIgnoreCase))
                {
                    builder.Append(' ')
                        .Append(attribute.Name.ToLowerInvariant())
                        .Append("=\"")
                        .Append(CollapseWhitespace(HtmlEntity.DeEntitize(attribute.Value)))
                        .Append('"');
                }
                builder.Append('>');

                AppendChildren(node, builder);

                builder.Append("</").Append(node.Name.ToLowerInvariant()).Append('>');
                return;
        }
    }

    private static void AppendChildren(HtmlNode node, StringBuilder builder)
    {
        foreach (var child in node.ChildNodes)
        {
            AppendNode(child, builder);
        }
    }

    private static string CollapseWhitespace(string value)
    {
        if (String.IsNullOrEmpty(value)) return String.Empty;
        // Non breaking spaces round trip inconsistently between editors, so treat them as plain spaces.
        return WhitespaceRuns.Replace(value.Replace((char)0xA0, ' '), " ").Trim();
    }
}
