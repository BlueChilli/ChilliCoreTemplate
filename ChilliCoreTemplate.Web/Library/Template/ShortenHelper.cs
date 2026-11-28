using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;

namespace ChilliCoreTemplate.Web;

public static class ShortenHelper
{
    /// <summary>
    /// Razor equivalent of shorten() in app.js: text longer than <paramref name="max"/> is cut to
    /// <paramref name="to"/> characters with the full value in a hover tooltip, so table rows keep their width.
    /// The page must call initTooltips() after the markup is in the DOM.
    /// </summary>
    public static IHtmlContent Shorten(this IHtmlHelper html, string text, int max = 25, int to = 20)
    {
        if (text == null || text.Length <= max)
        {
            return new StringHtmlContent(text ?? "");
        }

        var span = new TagBuilder("span");
        span.Attributes["data-bs-toggle"] = "tooltip";
        span.Attributes["data-bs-original-title"] = text;
        span.InnerHtml.Append(text[..to]).AppendHtml("&centerdot;&centerdot;&centerdot;");
        return span;
    }
}
