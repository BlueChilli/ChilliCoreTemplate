using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace ChilliCoreTemplate.Web;

/// <summary>
/// Loads Library/Styleguide/UpdatePrompt.md, which is embedded in the assembly so it resolves the
/// same way in a published build as it does from the content root.
///
/// There is no markdown renderer in this solution and a styleguide page is not a good reason to add
/// one, so the Maintain page splits the document on its "## " headings and shows each body as
/// preformatted text. The markdown file stays the single source of truth - nothing is restated in
/// the view.
/// </summary>
public static class StyleguideDocs
{
    private const string ResourceSuffix = "UpdatePrompt.md";

    /// <summary>The whole document, as written.</summary>
    public static string Markdown { get; } = Load();

    /// <summary>
    /// The prompt itself - the text between the two horizontal rules in the "## The prompt" section.
    /// This is the part that has to be copied verbatim, so it is extracted rather than restated.
    /// </summary>
    public static string Prompt { get; } = ExtractPrompt(Markdown);

    /// <summary>The document split on its "## " headings, in file order.</summary>
    public static IReadOnlyList<StyleguideDocSection> Sections { get; } = SplitSections(Markdown);

    private static string Load()
    {
        var assembly = Assembly.GetExecutingAssembly();
        var name = assembly.GetManifestResourceNames()
            .FirstOrDefault(x => x.EndsWith(ResourceSuffix, StringComparison.OrdinalIgnoreCase));

        if (name == null)
        {
            return $"{ResourceSuffix} is not embedded in {assembly.GetName().Name}. Check the EmbeddedResource item in ChilliCoreTemplate.Web.csproj.";
        }

        using var stream = assembly.GetManifestResourceStream(name);
        using var reader = new StreamReader(stream);
        return reader.ReadToEnd();
    }

    private static string ExtractPrompt(string markdown)
    {
        var lines = markdown.Replace("\r\n", "\n").Split('\n');

        var start = -1;
        var end = -1;
        for (var i = 0; i < lines.Length; i++)
        {
            if (lines[i].Trim() != "---") continue;

            if (start == -1) start = i + 1;
            else { end = i; break; }
        }

        if (start == -1 || end == -1) return String.Empty;

        return String.Join("\n", lines[start..end]).Trim();
    }

    private static IReadOnlyList<StyleguideDocSection> SplitSections(string markdown)
    {
        var sections = new List<StyleguideDocSection>();
        var lines = markdown.Replace("\r\n", "\n").Split('\n');

        var heading = (string)null;
        var body = new List<string>();

        void Flush()
        {
            var text = String.Join("\n", body).Trim();
            if (heading != null || text.Length > 0)
            {
                sections.Add(new StyleguideDocSection(heading ?? "Overview", text));
            }
            body.Clear();
        }

        foreach (var line in lines)
        {
            if (line.StartsWith("## ", StringComparison.Ordinal))
            {
                Flush();
                heading = line[3..].Trim();
                continue;
            }

            if (line.StartsWith("# ", StringComparison.Ordinal)) continue;

            body.Add(line);
        }

        Flush();

        return sections;
    }
}

public record StyleguideDocSection(string Heading, string Body);
