using ChilliCoreTemplate.Web;
using Microsoft.AspNetCore.Razor.TagHelpers;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Xunit;

namespace ChilliCoreTemplate.Tests.Misc;

/// <summary>
/// Keeps the UI catalogue honest. The catalogue itself renders live components so it cannot drift,
/// but nothing stops a new tag helper landing without a demo - these tests do.
///
/// See ChilliCoreTemplate.Web/Library/Styleguide/UpdatePrompt.md when one of them fails.
/// </summary>
public class StyleguideCoverageTests
{
    private static IEnumerable<Type> ConcreteTagHelpers() =>
        typeof(StyleguideCatalogue).Assembly
            .GetTypes()
            .Where(t => typeof(TagHelper).IsAssignableFrom(t))
            .Where(t => t.IsClass && !t.IsAbstract && t.IsPublic)
            .OrderBy(t => t.Name);

    [Fact]
    public void EveryTagHelperIsCatalogued()
    {
        var covered = StyleguideCatalogue.Components.SelectMany(x => x.Covers).ToHashSet();
        var excluded = StyleguideCatalogue.Excluded.Keys.ToHashSet();

        var missing = ConcreteTagHelpers()
            .Where(t => !covered.Contains(t) && !excluded.Contains(t))
            .Select(t => t.Name)
            .ToList();

        Assert.True(missing.Count == 0,
            $"These tag helpers are not in the UI catalogue: {String.Join(", ", missing)}. " +
            "Add an entry to StyleguideCatalogue.Components with a demo partial, or add it to " +
            "StyleguideCatalogue.Excluded with a reason. See ChilliCoreTemplate.Web/Library/Styleguide/UpdatePrompt.md.");
    }

    [Fact]
    public void CatalogueOnlyReferencesRealTagHelpers()
    {
        var known = ConcreteTagHelpers().ToHashSet();

        var stale = StyleguideCatalogue.Components.SelectMany(x => x.Covers)
            .Concat(StyleguideCatalogue.Excluded.Keys)
            .Where(t => !known.Contains(t))
            .Select(t => t.Name)
            .Distinct()
            .ToList();

        Assert.True(stale.Count == 0,
            $"The catalogue references types that are no longer concrete tag helpers: {String.Join(", ", stale)}.");
    }

    [Fact]
    public void CatalogueEntriesAreWellFormed()
    {
        var entries = StyleguideCatalogue.Components;

        Assert.All(entries, e =>
        {
            Assert.False(String.IsNullOrWhiteSpace(e.Name), "Every entry needs a Name.");
            Assert.False(String.IsNullOrWhiteSpace(e.Anchor), $"{e.Name} needs an Anchor.");
            Assert.False(String.IsNullOrWhiteSpace(e.Partial), $"{e.Name} needs a Partial.");
            Assert.False(String.IsNullOrWhiteSpace(e.Summary), $"{e.Name} needs a Summary.");
            Assert.NotEmpty(e.Covers);
        });

        var duplicateAnchors = entries.GroupBy(x => x.Anchor, StringComparer.OrdinalIgnoreCase)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key)
            .ToList();

        Assert.True(duplicateAnchors.Count == 0,
            $"Anchors must be unique - they end up in shared URLs. Duplicated: {String.Join(", ", duplicateAnchors)}.");

        var duplicateTypes = entries.SelectMany(x => x.Covers)
            .GroupBy(x => x)
            .Where(g => g.Count() > 1)
            .Select(g => g.Key.Name)
            .ToList();

        Assert.True(duplicateTypes.Count == 0,
            $"A tag helper should be documented once. Listed by more than one entry: {String.Join(", ", duplicateTypes)}.");

        var bothCoveredAndExcluded = entries.SelectMany(x => x.Covers)
            .Intersect(StyleguideCatalogue.Excluded.Keys)
            .Select(x => x.Name)
            .ToList();

        Assert.True(bothCoveredAndExcluded.Count == 0,
            $"Catalogued and excluded at the same time: {String.Join(", ", bothCoveredAndExcluded)}.");

        Assert.All(StyleguideCatalogue.Excluded, x =>
            Assert.False(String.IsNullOrWhiteSpace(x.Value), $"{x.Key.Name} is excluded without a reason."));
    }

    [Fact]
    public void DemoPartialsAndCanonicalExamplesExist()
    {
        var root = FindRepositoryRoot();
        if (root == null) return; // Not running from the repo (e.g. a packaged test run) - nothing to check.

        var missingPartials = StyleguideCatalogue.Components
            .Where(e => !File.Exists(Path.Combine(root, "ChilliCoreTemplate.Web", "Areas", "Admin", "Views", "Styleguide", $"{e.Partial.Replace('/', Path.DirectorySeparatorChar)}.cshtml")))
            .Select(e => $"{e.Name} -> {e.Partial}")
            .ToList();

        Assert.True(missingPartials.Count == 0,
            $"Demo partials are missing: {String.Join("; ", missingPartials)}.");

        var missingExamples = StyleguideCatalogue.Components
            .Where(e => e.CanonicalExample != null)
            .Where(e => !File.Exists(Path.Combine(root, e.CanonicalExample.Replace('/', Path.DirectorySeparatorChar))))
            .Select(e => $"{e.Name} -> {e.CanonicalExample}")
            .ToList();

        Assert.True(missingExamples.Count == 0,
            $"CanonicalExample points at files that no longer exist: {String.Join("; ", missingExamples)}. " +
            "Re-establish the exemplar with git log and update StyleguideCatalogue.");
    }

    private static string FindRepositoryRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);

        while (dir != null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "ChilliCoreTemplate.sln"))) return dir.FullName;
            dir = dir.Parent;
        }

        return null;
    }
}
