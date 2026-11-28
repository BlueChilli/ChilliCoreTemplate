using ChilliCoreTemplate.Web.TagHelpers;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ChilliCoreTemplate.Web;

/// <summary>
/// One catalogued component on the UI catalogue's Components page.
/// </summary>
/// <param name="Name">Display name of the component.</param>
/// <param name="Anchor">Stable in-page anchor, also used by the side nav.</param>
/// <param name="Partial">Partial that renders the live demo, relative to Areas/Admin/Views/Styleguide.</param>
/// <param name="Summary">One line on what the component is for.</param>
/// <param name="Covers">Tag helper types this entry documents. Drives the coverage test.</param>
/// <param name="CanonicalExample">
/// Repo-relative path of the most recently committed view using this component. This is the
/// exemplar the demo was copied from - established with git log, not by picking any usage.
/// Null when no view uses the component yet.
/// </param>
/// <param name="Superseded">The older idiom this component replaced, where one is still in the codebase.</param>
/// <param name="Caveat">Anything a reader needs to know before copying the demo.</param>
public record StyleguideEntry(
    string Name,
    string Anchor,
    string Partial,
    string Summary,
    Type[] Covers,
    string CanonicalExample = null,
    string Superseded = null,
    string Caveat = null);

/// <summary>
/// The source of truth for the UI catalogue's Components page.
///
/// Every concrete TagHelper in this assembly must appear in <see cref="Components"/> or in
/// <see cref="Excluded"/> - StyleguideCoverageTests fails the build otherwise. See
/// Library/Styleguide/UpdatePrompt.md before adding to this list.
/// </summary>
public static class StyleguideCatalogue
{
    public static IReadOnlyList<StyleguideEntry> Components { get; } =
    [
        new("Page", "page", "Components/_Page",
            "Outer page shell. Sets the container width; Small and Medium centre the content.",
            [typeof(PageTagHelper)],
            CanonicalExample: "ChilliCoreTemplate.Web/Areas/Admin/Views/User/UsersDetails.cshtml"),

        new("Button", "button", "Components/_Button",
            "Anchor or button built from an IMvcActionDefinition. Style, Size, Icon and IconPlacement are enums.",
            [typeof(ButtonTagHelper), typeof(ButtonModalTagHelper), typeof(ButtonOffCanvasTagHelper),
             typeof(ButtonPostTagHelper), typeof(ButtonSubmitTagHelper), typeof(ButtonCloseTagHelper)],
            CanonicalExample: "ChilliCoreTemplate.Web/Areas/Admin/Views/User/UsersDetails.cshtml",
            Superseded: "Html.ButtonAsync(FieldTemplateHelper.ButtonModalDismissOptions) / ButtonOffCanvasDismissOptions for a footer's Cancel button - still in most modal views; <buttonclose> replaces it",
            Caveat: "The tag helper only binds when mvc-action, mvc-modal or mvc-offcanvas is present. A plain button element is left alone. <buttonclose> is always neutral and must sit inside modal-footer or off-canvas-footer, which tell it what to dismiss - anywhere else it throws at render time."),

        new("Anchor", "anchor", "Components/_Anchor",
            "The same four link flavours on an anchor instead of a button, for inline links.",
            [typeof(AnchorTagHelper), typeof(AnchorModalTagHelper), typeof(AnchorOffCanvasTagHelper),
             typeof(AnchorTagPostHelper)],
            CanonicalExample: "ChilliCoreTemplate.Web/Areas/Admin/Views/User/UsersDetails.cshtml"),

        new("Button dropdown", "button-dropdown", "Components/_ButtonDropdown",
            "Split-action menu for page headers. Items are links, modals, offcanvas or posts; submenus nest one level.",
            [typeof(ButtonDropdownTagHelper), typeof(ButtonDropdownSubmenuTagHelper),
             typeof(ButtonDropdownItemTagHelper), typeof(ButtonDropdownItemModalTagHelper),
             typeof(ButtonDropdownItemOffCanvasTagHelper), typeof(ButtonDropdownItemPostTagHelper),
             typeof(ButtonDropdownItemDividerTagHelper)],
            CanonicalExample: "ChilliCoreTemplate.Web/Areas/Admin/Views/User/UsersDetails.cshtml",
            Caveat: "RestrictChildren allows only item, itempost, item-divider and submenu. Anything else is a runtime error."),

        new("Alert", "alert", "Components/_Alert",
            "Inline message banner. AutoDismiss registers a script that fades it after 4 seconds.",
            [typeof(AlertTagHelper), typeof(AlertTitleTagHelper)],
            CanonicalExample: "ChilliCoreTemplate.Web/Views/EmailAccount/InviteResend.cshtml"),

        new("Box", "box", "Components/_Box",
            "The standard card container for a page section: optional title row, body and footer.",
            [typeof(BoxTagHelper), typeof(BoxTitleTagHelper), typeof(BoxContentTagHelper), typeof(BoxFooterTagHelper)],
            CanonicalExample: "ChilliCoreTemplate.Web/Areas/Admin/Views/User/UsersDetails.cshtml",
            Caveat: "box adds mb-10 unless you already supply an mb-* class."),

        new("Card", "card", "Components/_Card",
            "Bare card with a body wrapper. Use box when you need a title or footer.",
            [typeof(CardTagHelper)]),

        new("Card link", "card-link", "Components/_CardLink",
            "Whole-card click target with an icon, title and description. Navigates or opens a modal.",
            [typeof(CardLinkTagHelper), typeof(CardLinkModalTagHelper)],
            Caveat: "Must sit inside a row/column - the tag helper supplies no grid spacing of its own."),

        new("Card button", "card-button", "Components/_CardButton",
            "Card-shaped row with an icon, title, description and a slot on the right for controls.",
            [typeof(CardButtonTagHelper)],
            Caveat: "Prefer card-link unless you need the right-hand slot."),

        new("Accordion", "accordion", "Components/_Accordion",
            "Bootstrap accordion. Ids are generated, and the first item opens by default.",
            [typeof(AccordionTagHelper), typeof(AccordionItemTagHelper), typeof(AccordionHeaderTagHelper),
             typeof(AccordionBodyTagHelper)]),

        new("Tabs", "tabs", "Components/_Tabs",
            "Tab strip and panes. Page-level tabs usually come from PageHeaderOptions.Tabs instead.",
            [typeof(TabsContainerTagHelper), typeof(TabsTagHelper), typeof(TabTagHelper),
             typeof(TabContentTagHelper), typeof(TabPaneTagHelper)],
            CanonicalExample: "ChilliCoreTemplate.Web/Areas/Company/Views/Company/CompanyEdit.cshtml",
            Caveat: "Pane ids are integers and render as #tab-{id}. When PageHeaderOptions.Tabs drives the strip, declare tab-content only."),

        new("Table", "table", "Components/_Table",
            "The table element every DataTables list uses, plus the row action buttons.",
            [typeof(TableTagHelper), typeof(TableButtonTagHelper), typeof(TableButtonTagModalHelper),
             typeof(TableButtonTagOffCanvasHelper), typeof(TableButtonTagPostHelper)],
            CanonicalExample: "ChilliCoreTemplate.Web/Areas/Admin/Views/User/ErrorList.cshtml",
            Superseded: "A hand-written <a class=\"js-...\"> row button with a $('.table').on('click', ...) handler calling $.doPost - <tablebuttonpost> replaces it",
            Caveat: "tablebutton and tablebuttonpost emit a {0} placeholder for the row id, so they are meant to be used inside a DataTables render callback via .format(row.id). tablebuttonpost is a one-click full-page post with no confirmation; the action must redirect."),

        new("Table button dropdown", "tablebutton-dropdown", "Components/_TableButtonDropdown",
            "Three-dot row action menu for a DataTables actions column. Items are modals, offcanvas, links or posts.",
            [typeof(TableButtonDropdownTagHelper), typeof(TableButtonDropdownItemTagHelper),
             typeof(TableButtonDropdownItemModalTagHelper), typeof(TableButtonDropdownItemOffCanvasTagHelper),
             typeof(TableButtonDropdownItemPostTagHelper)],
            Caveat: "Output escapes single quotes for a JS string and carries {0} for the row id, so it only works inside a '...'.format(row.id) render callback. Rendered straight into markup the onclick handlers break. RestrictChildren allows only item and itempost."),

        new("Filter", "filter", "Components/_Filter",
            "Filter bar above a list: filters on the left, search pushed to the right.",
            [typeof(FilterTagHelper), typeof(FilterLeftTagHelper), typeof(FilterRightTagHelper)],
            CanonicalExample: "ChilliCoreTemplate.Web/Areas/Admin/Views/User/ErrorList.cshtml"),

        new("Modal", "modal", "Components/_Modal",
            "Modal shell declared by the host page; the loaded partial supplies its own header, body and footer.",
            [typeof(ModalTagHelper), typeof(ModalHeaderTagHelper), typeof(ModalBodyTagHelper),
             typeof(ModalFooterTagHelper)],
            Superseded: "Html.PartialAsync(Layout/_Modal, new ModalViewModel { Title = ... }) - still in most views, where the host page owns the title instead of the loaded partial",
            Caveat: "The modal tag helper has no title attribute by design. Put the title in the loaded partial's modal-header."),

        new("Offcanvas", "off-canvas", "Components/_OffCanvas",
            "Side panel shell, opened with mvc-offcanvas. Same host-page/loaded-partial split as the modal.",
            [typeof(OffCanvasTagHelper), typeof(OffCanvasHeaderTagHelper), typeof(OffCanvasBodyTagHelper),
             typeof(OffCanvasFooterTagHelper)],
            Superseded: "Html.PartialAsync(Layout/_OffCanvas, new OffCanvasViewModel { ... }) - still in ChilliCoreTemplate.Web/Areas/Admin/Views/User/UsersDetails.cshtml"),

        new("Icon", "icon", "Components/_Icon",
            "Bootstrap icon, either from the IconType enum or a raw glyph name.",
            [typeof(IconTagHelper)],
            CanonicalExample: "ChilliCoreTemplate.Web/Areas/Admin/Views/User/UsersDetails.cshtml",
            Caveat: "Prefer icon=IconType.X over type=raw-name so the icon set stays enumerable - see the Foundations page."),

        new("Label", "label", "Components/_Label",
            "Status badge. label-reverse is the soft-background variant.",
            [typeof(LabelTagHelper), typeof(LabelReverseTagHelper)],
            CanonicalExample: "ChilliCoreTemplate.Web/Areas/Admin/Views/User/UsersDetails.cshtml",
            Caveat: "The label tag helper only binds when the type attribute is present, so form labels are unaffected."),

        new("Headings", "headings", "Components/_Headings",
            "Label/value detail list used on detail pages. Standard renders a list group, Compact a two-column grid.",
            [typeof(HeadingsCardTagHelper), typeof(HeadingsTitleTagHelper), typeof(HeadingsTagHelper),
             typeof(HeadingSubtitleTagHelper), typeof(HeadingTagHelper), typeof(HeadingItemsTagHelper),
             typeof(HeadingItemTagHelper), typeof(HeadingActionTagHelper)],
            CanonicalExample: "ChilliCoreTemplate.Web/Areas/Admin/Views/User/UsersDetails.cshtml",
            Superseded: "A per-row edit hand-rolled into the value - a pencil icon inside the value's link, or an icon button after the value text - <heading-action> replaces it",
            Caveat: "Skin is set once on headings-card or headings and inherited through TagHelperContext.Items by every child. heading-action renders straight after the title, not at the end of the row, so values stay aligned whether or not a row has an action."),

        new("Sub title", "sub-title", "Components/_SubTitle",
            "Section heading with an optional muted description, for splitting up a long form.",
            [typeof(SubtitleTagHelper)]),

        new("Copy", "copy", "Components/_Copy",
            "Click-to-copy text. Use the text attribute to copy something other than what is displayed.",
            [typeof(CopyTagHelper)]),

        new("Select", "select", "Components/_Select",
            "Small standalone select for toolbars, populated from a SelectList. Not a form field.",
            [typeof(SelectTagHelper)],
            Caveat: "For a bound form field use Html.FieldTemplateForAsync with SelectFieldTemplateOptions - see the Forms page."),

        new("Readonly", "readonly", "Components/_Readonly",
            "Readonly input for a bound property. With text= it shows a friendly label and posts the real value in a hidden field.",
            [typeof(ReadonlyTagHelper)]),

        new("Required", "required", "Components/_Required",
            "Renders a Required badge when any of the supplied values is null or empty.",
            [typeof(RequiredTagHelper)]),

        new("Field help text", "field-help-text", "Components/_FieldHelpText",
            "Help text under a field, or as a tooltip icon. Field templates render this from [HelpText].",
            [typeof(FieldHelpTextTagHelper)],
            CanonicalExample: "ChilliCoreTemplate.Web/Views/Shared/FieldTemplateLayouts/VerticalField.cshtml"),

        new("Multiple file upload", "multiple-file-upload", "Components/_MultipleFileUpload",
            "Drag-and-drop multi-file dropzone with size and extension limits.",
            [typeof(MultipleFileUploadTagHelper)],
            Caveat: "Needs window.MultipleFileUploadInit from the script bundle; existing files post back as ExistingFiles[i].Guid."),

        new("Conditions", "conditions", "Components/_Conditions",
            "Recursive numbered list built from a ConditionModel tree, for terms, rules or other nested clauses.",
            [typeof(ConditionsTagHelper)]),

        new("Google maps", "google-maps", "Components/_GoogleMaps",
            "Injects the Google Maps script tag with the configured API key. Calls back to initGoogleMap.",
            [typeof(GoogleMapsTagHelper)],
            Caveat: "Described here rather than rendered - the catalogue does not load the real Google script."),
    ];

    /// <summary>
    /// Tag helpers deliberately left out of the catalogue, each with the reason why.
    /// </summary>
    public static IReadOnlyDictionary<Type, string> Excluded { get; } = new Dictionary<Type, string>
    {
        [typeof(ConditionTagHelper)] =
            "Control flow, not a component. condition=... suppresses the element it sits on; it is shown in use on the Button and Button dropdown demos.",

        [typeof(MjColoredSectionTagHelper)] = "MJML email template, not portal UI.",
        [typeof(MjCompletedSectionTagHelper)] = "MJML email template, not portal UI.",
        [typeof(MjIncompletedSectionTagHelper)] = "MJML email template, not portal UI.",
        [typeof(MjDividerTagHelper)] = "MJML email template, not portal UI.",
        [typeof(MjIconSectionTagHelper)] = "MJML email template, not portal UI.",
        [typeof(MjListTagHelper)] = "MJML email template, not portal UI.",
        [typeof(MjListItemTagHelper)] = "MJML email template, not portal UI.",
    };

    public static StyleguideEntry Find(string anchor) =>
        Components.FirstOrDefault(x => String.Equals(x.Anchor, anchor, StringComparison.OrdinalIgnoreCase));
}
