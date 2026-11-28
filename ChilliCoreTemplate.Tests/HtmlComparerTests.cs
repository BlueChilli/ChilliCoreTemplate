using ChilliCoreTemplate.Models;
using Xunit;

namespace ChilliCoreTemplate.Tests;

public class HtmlComparerTests
{
    [Theory]
    // Identical input.
    [InlineData("<p>Hello</p>", "<p>Hello</p>")]
    // Indentation collapsed by an editor.
    [InlineData("<p>One</p>            <p>Two</p>", "<p>One</p><p>Two</p>")]
    // Whole document wrapped by the editor.
    [InlineData("<p>Hello</p>", "<div class=\"rendered-content\"><p>Hello</p></div>")]
    // Per item ids injected on list items.
    [InlineData("<ul><li>One</li></ul>", "<ul><li data-list-item-id=\"ee3ae8f3e935c8a61\">One</li></ul>")]
    // External links hardened with rel.
    [InlineData("<a target=\"_blank\" href=\"https://example.com/terms/\">Terms</a>",
                "<a target=\"_blank\" rel=\"noopener noreferrer\" href=\"https://example.com/terms/\">Terms</a>")]
    // List items put on their own lines.
    [InlineData("<ul><li>One</li><li>Two</li></ul>", "<ul>\n<li>One</li>\n<li>Two</li>\n</ul>")]
    // Entities against their literal characters.
    [InlineData("<p>the customer’s other services</p>", "<p>the customer&rsquo;s other services</p>")]
    [InlineData("<p>Fees &amp; charges</p>", "<p>Fees & charges</p>")]
    [InlineData("<p>Total:&nbsp;$7,500</p>", "<p>Total: $7,500</p>")]
    // Attribute order and tag casing.
    [InlineData("<a href=\"https://example.com/\" target=\"_blank\">A</a>", "<a target=\"_blank\" href=\"https://example.com/\">A</a>")]
    [InlineData("<P>Hello</P>", "<p>Hello</p>")]
    // Comments stripped.
    [InlineData("<p>Hello</p>", "<p>Hello</p><!-- editor note -->")]
    public void SameHtml_Ignores_Editor_Formatting_Differences(string left, string right)
    {
        Assert.True(left.SameHtml(right));
        Assert.True(right.SameHtml(left));
    }

    [Theory]
    // Wording changed.
    [InlineData("<p>Reviews and audits</p>", "<p>Reviews and appeals</p>")]
    // Figure changed.
    [InlineData("<li>Total payable: $128.78</li>", "<li>Total payable: $128.87</li>")]
    // Link target changed.
    [InlineData("<a href=\"https://example.com/terms/\">Terms</a>", "<a href=\"https://example.org/terms/\">Terms</a>")]
    // A list item removed.
    [InlineData("<ul><li>One</li><li>Two</li></ul>", "<ul><li>One</li></ul>")]
    // List items reordered.
    [InlineData("<ul><li>One</li><li>Two</li></ul>", "<ul><li>Two</li><li>One</li></ul>")]
    // Structure changed.
    [InlineData("<ul><li>One</li></ul>", "<p>One</p>")]
    // Content against nothing.
    [InlineData("<p>Hello</p>", "")]
    // Word boundaries are preserved when whitespace is collapsed.
    [InlineData("<p>foo bar</p>", "<p>foobar</p>")]
    public void SameHtml_Detects_Content_And_Structure_Changes(string left, string right)
    {
        Assert.False(left.SameHtml(right));
        Assert.False(right.SameHtml(left));
    }

    [Theory]
    [InlineData(null, null)]
    [InlineData("", "")]
    [InlineData(null, "")]
    [InlineData("   ", "")]
    [InlineData("\r\n\t", null)]
    public void SameHtml_Treats_Null_Empty_And_Whitespace_As_Equivalent(string left, string right)
    {
        Assert.True(left.SameHtml(right));
        Assert.True(right.SameHtml(left));
    }

    [Fact]
    public void Normalize_Produces_A_Canonical_Form()
    {
        var html = "<div class=\"rendered-content\">\n"
            + "  <p>Read the  <a target=\"_blank\" rel=\"noopener\" href=\"https://example.com/\">terms</a>.</p>\n"
            + "  <!-- editor note -->\n"
            + "  <ul>\n"
            + "    <li data-list-item-id=\"e1\">Tax: $11.10</li>\n"
            + "  </ul>\n"
            + "</div>";

        var expected = "<p>Read the <a href=\"https://example.com/\">terms </a>. </p><ul><li>Tax: $11.10 </li></ul>";

        Assert.Equal(expected, HtmlComparer.Normalize(html));
    }
}
