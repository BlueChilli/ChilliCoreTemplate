# Updating the UI catalogue

The UI catalogue is a live page inside the portal: **Admin → UI catalogue**. It renders the real tag
helpers, so it cannot drift from the components it documents. It only stays *complete*, though, if
someone adds an entry when a component is added or changed.

It is a developer tool. `AppSettingsEnvironment.IsProduction` (the Release build) drops the menu entry
and makes every Styleguide action return 404.

Most of it maintains itself. The variant grids on Foundations loop `Enum.GetValues<T>()`, so adding a
member to `IconType`, `ButtonStyle`, `ButtonSize`, `LabelType` or `ModalSize` needs no edit at all — the
new variant appears on the next page load. A new **tag helper** is the case that needs a human, because
its demo has to be written by hand.

`StyleguideCoverageTests` fails the build if a concrete `TagHelper` in `ChilliCoreTemplate.Web` is neither
catalogued nor explicitly excluded, so you will find out either way — this file is how to do it well.

## Where things live

| What | Where |
| --- | --- |
| Source of truth | `ChilliCoreTemplate.Web/Library/Styleguide/StyleguideCatalogue.cs` |
| Demo partials | `ChilliCoreTemplate.Web/Areas/Admin/Views/Styleguide/Components/_*.cshtml` |
| Pages | `ChilliCoreTemplate.Web/Areas/Admin/Views/Styleguide/*.cshtml` |
| Controller | `ChilliCoreTemplate.Web/Areas/Admin/Controllers/StyleguideController.cs` |
| Sample models | `ChilliCoreTemplate.Models/Admin/StyleguideModels.cs` |
| Coverage test | `ChilliCoreTemplate.Tests/Misc/StyleguideCoverageTests.cs` |

## The prompt

Paste this into Claude Code, replacing the component name.

---

Update the UI catalogue for `<COMPONENT>` in this portal.

Read `ChilliCoreTemplate.Web/Library/Styleguide/UpdatePrompt.md` first, then:

1. **Work out the element name before searching.** Without an explicit `[HtmlTargetElement]`, the element
   is the class name minus `TagHelper`, kebab-cased — `OffCanvasTagHelper` is `<off-canvas>`. Check the
   class for an `[HtmlTargetElement("...")]` that overrides that: `<sub-title>`, `<table-default>`,
   `<card-link>` and `<googleMaps>` all do. Derive the whole set at once with:

   ```bash
   grep -rhoE '^\s*public\s+class\s+[A-Za-z0-9_]+TagHelper' ChilliCoreTemplate.Web --include=*.cs \
     | sed -E 's/.*class\s+//' | sort -u | while read cls; do
       base=${cls%TagHelper}
       kebab=$(echo "$base" | sed -E 's/([a-z0-9])([A-Z])/\1-\2/g' | tr '[:upper:]' '[:lower:]')
       printf '%-40s <%s>\n' "$cls" "$kebab"
     done
   ```

2. **Find the exemplar by recency, not by convenience.** The codebase can carry both current and
   superseded forms of the same component, because a new helper lands and only some call sites get
   migrated. Do not copy the first usage you find. Instead:

   ```bash
   grep -rlE '<the-tag' ChilliCoreTemplate.Web/Areas ChilliCoreTemplate.Web/Views --include=*.cshtml
   ```

   then, for each hit:

   ```bash
   git log -1 --format='%h %ad' --date=short -- <file>
   ```

   The newest file is the exemplar. Copy that one, and record its path in `CanonicalExample`.

   If there are **no** usages, leave `CanonicalExample` null rather than inventing a precedent — the page
   then says that no view uses it yet, which is a real fact about the codebase the reader needs to know.

3. **Record what it replaced.** If the component supersedes an older idiom that is still present, put it
   in `Superseded` so a reader recognises legacy code when they meet it. Two known cases:

   - `<modal menu="..." />` in the host page, with the loaded partial supplying its own
     `<modal-header>` — supersedes `Html.PartialAsync("Layout/_Modal", new ModalViewModel { Title = ... })`.
   - DataTables filters passed as named parameters in the ajax `data` callback and bound as optional
     action parameters — supersedes `api.column(N).search(...)` paired with `c.Field == "status"` in the
     service, which breaks silently whenever a column is inserted.

4. **Add the entry** to `StyleguideCatalogue.Components` — `Name`, `Anchor` (kebab-case, unique),
   `Partial`, `Summary` (one line), `Covers` (every tag helper class the entry documents, including the
   child helpers), plus `CanonicalExample` / `Superseded` / `Caveat` where they apply.

5. **Write the demo partial** at `ChilliCoreTemplate.Web/Areas/Admin/Views/Styleguide/Components/_<Name>.cshtml`.
   Keep it short and real: show the variants that differ meaningfully, not every permutation. Where a
   variant comes from an enum, loop `Enum.GetValues<T>()` so the demo keeps up on its own. Demos have no
   model — use `Mvc.Admin.Styleguide_Components` for any action a link or button needs. Sample data is
   neutral: "Jane Citizen", `example.com`, `REF-1000`.

6. **Or exclude it**, if it genuinely has nothing to render — control-flow helpers, MJML email helpers.
   Add it to `StyleguideCatalogue.Excluded` with a written reason. "Not worth it" is not a reason.

7. **Verify:**

   ```bash
   dotnet build
   ```

   ```bash
   dotnet test ChilliCoreTemplate.Tests --filter Styleguide
   ```

   Then load Admin → UI catalogue → Components as an Administrator and check the new section renders.

---

## Things that are easy to get wrong

- **`Covers` must list the child helpers too.** `<box>` is four classes, `<headings>` is eight. Missing
  one leaves the coverage test failing with a type you did not expect.
- **Anchors are permanent.** They are in URLs people paste at each other. Renaming a component is fine;
  changing its anchor breaks links.
- **Demos share one model.** The Components page passes the same `StyleguideFormModel` to every partial,
  so a demo that binds (`readonly`, `multiple-file-upload`) declares `@model StyleguideFormModel` and the
  rest ignore it. Anything else a demo needs, it builds inline.
- **A modal or offcanvas shell takes its DOM id from its action.** Showing the same component at several
  sizes therefore needs one action per size — see `Styleguide_ModalSmall` and friends.
- **Prefer `<button mvc-action="...">` to a hand-written `<a class="btn">`,** even though the tag helper
  emits an anchor. Style, size, icon and tooltip then come from the enums rather than a class string.
- **`Mvc.*` fields are parsed, not declared.** Adding a `Styleguide_Something` field to `AdminActions`
  without a matching controller method compiles fine and fails at runtime.
- **The page title comes from `MenuConfigByRole`**, not from the `.cshtml`.
