using ChilliCoreTemplate.Models;
using ChilliSource.Cloud.Web.MVC;
using ChilliSource.Core.Extensions;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ChilliCoreTemplate.Web.TagHelpers;

[HtmlTargetElement("button", Attributes = ActionAttribute)]
public class ButtonTagHelper : ButtonBaseTagHelper
{
    private const string ActionAttribute = "mvc-action";

    public ButtonTagHelper(IUrlHelperFactory urlHelperFactory) : base(urlHelperFactory)
    {
    }

    [HtmlAttributeName(ActionAttribute)]
    public IMvcActionDefinition Action { get; set; }

    [HtmlAttributeName("asp-fragment")]
    public string Fragment { get; set; }

    public ButtonWindow Window { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (Action == null)
            return;

        output.TagName = Type == ButtonType.Button ? "a" : "button";
        if (Window == ButtonWindow.New)
        {
            output.Attributes.SetAttribute("target", "_blank");
        }

        base.Process(context, output);
        output.Attributes.RemoveAll(ActionAttribute);

        var urlHelper = _urlHelperFactory.GetUrlHelper(ViewContext);

        var route = Action.GetRouteValueDictionary();
        route = route.AddRouteValues(RouteValues);

        var url = urlHelper.RouteUrl(null, route, null, null, Fragment);

        if (Type == ButtonType.Button)
        {
            output.Attributes.SetAttribute("href", url);
        }
        else
        {
            output.Attributes.SetAttribute("formaction", $"{url}");
        }
    }
}

public enum ButtonWindow
{
    Current,
    New
}

[HtmlTargetElement("button", Attributes = ActionAttribute)]
public class ButtonModalTagHelper : ButtonBaseTagHelper
{
    private const string ActionAttribute = "mvc-modal";

    public ButtonModalTagHelper(IUrlHelperFactory urlHelperFactory) : base(urlHelperFactory)
    {
    }

    [HtmlAttributeName(ActionAttribute)]
    public IMvcActionDefinition Action { get; set; }

    public string JsonData { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (Action == null)
            return;

        base.Process(context, output);
        output.Attributes.RemoveAll(ActionAttribute);

        var urlHelper = _urlHelperFactory.GetUrlHelper(ViewContext);
        var url = urlHelper.ModelOpenCommand(Action, new MenuUrlValues { RouteValues = RouteValues }, data: JsonData ?? "null");
        output.Attributes.SetAttribute("onclick", new HtmlString(url));
    }
}

[HtmlTargetElement("button", Attributes = ActionAttribute)]
public class ButtonOffCanvasTagHelper : ButtonBaseTagHelper
{
    private const string ActionAttribute = "mvc-offcanvas";

    public ButtonOffCanvasTagHelper(IUrlHelperFactory urlHelperFactory) : base(urlHelperFactory)
    {
    }

    [HtmlAttributeName(ActionAttribute)]
    public IMvcActionDefinition Action { get; set; }

    [HtmlAttributeName("asp-fragment")]
    public string Fragment { get; set; }

    public string JsonData { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (Action == null)
            return;

        base.Process(context, output);
        output.Attributes.RemoveAll(ActionAttribute);

        var urlHelper = _urlHelperFactory.GetUrlHelper(ViewContext);
        if (Fragment != null)
        {
            RouteValues = RouteValues ?? new Dictionary<string, string>();
            RouteValues["fragment"] = Fragment;
        }
        var url = urlHelper.ModelOpenCommand(Action, new MenuUrlValues { RouteValues = RouteValues }, data: JsonData ?? "null", type: "offcanvas");
        output.Attributes.SetAttribute("onclick", new HtmlString(url));
    }
}

[HtmlTargetElement("buttonpost", Attributes = ActionAttribute)]
public class ButtonPostTagHelper : ButtonBaseTagHelper
{
    private const string ActionAttribute = "mvc-action";

    public ButtonPostTagHelper(IUrlHelperFactory urlHelperFactory) : base(urlHelperFactory)
    {
    }

    [HtmlAttributeName(ActionAttribute)]
    public IMvcActionDefinition Action { get; set; }

    public string JsonData { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (Action == null)
            return;

        output.TagName = "button";

        base.Process(context, output);
        output.Attributes.RemoveAll(ActionAttribute);
        var urlHelper = _urlHelperFactory.GetUrlHelper(ViewContext);

        var route = Action.GetRouteValueDictionary();
        route = route.AddRouteValues(RouteValues);

        var url = urlHelper.RouteUrl(route);
        var target = "";
        if (output.Attributes.ContainsName("target"))
        {
            target = output.Attributes["target"].Value.ToString();
            output.Attributes.RemoveAll("target");
        }
        var jsonDataValue = JsonData != null ? $"{JsonData}()" : "null";
        output.Attributes.SetAttribute("onclick", $"$.doPost('{url}', '{target}', {jsonDataValue});");
    }
}

public abstract class ButtonBaseTagHelper : TagHelper
{
    protected readonly IUrlHelperFactory _urlHelperFactory;

    public ButtonBaseTagHelper(IUrlHelperFactory urlHelperFactory)
    {
        _urlHelperFactory = urlHelperFactory;
    }

    [ViewContext, HtmlAttributeNotBound]
    public ViewContext ViewContext { get; set; }

    public ButtonType Type { get; set; } = ButtonType.Button;

    public ButtonStyle Style { get; set; }

    public ButtonSize Size { get; set; } = ButtonSize.Small;

    public IconType Icon { get; set; }

    [HtmlAttributeName("icon-placement")]
    public IconPlacement IconPlacement { get; set; }

    public string Tooltip { get; set; }

    [HtmlAttributeName("asp-all-route-data", DictionaryAttributePrefix = "asp-route-")]
    public IDictionary<string, string> RouteValues { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (output.TagName == "button") output.Attributes.SetAttribute("type", Type.ToString().ToLower());

        var iconStyle = String.Empty;
        if (Icon != IconType.None)
        {
            iconStyle = IconPlacement == IconPlacement.None ? "btn-square" : "";
            // Only icon-only buttons need a tooltip; a labelled button already says what it does
            if (IconPlacement == IconPlacement.None)
            {
                output.Attributes.SetAttribute("data-bs-toggle", "tooltip");
                output.Attributes.SetAttribute("data-bs-original-title", Tooltip ?? Icon.GetDescription());
            }
            var icon = $"<i class=\"bi bi-{Icon.GetData<string>("Icon")}\"></i>";
            if (IconPlacement == IconPlacement.None)
                output.Content.SetHtmlContent(icon);
            else if (IconPlacement == IconPlacement.Left)
            {
                output.PreContent.SetHtmlContent($"<span class=\"pe-3\">{icon}</span>");
            }
            else
                output.PostContent.SetHtmlContent(icon);
        }

        output.Attributes.AppendAttribute("class", $"btn btn-{Style.GetDescription().ToLower()} {Size.GetData<string>("css")} {iconStyle}");
    }
}

[HtmlTargetElement("buttonsubmit")]
public class ButtonSubmitTagHelper : TagHelper
{
    public ButtonSubmitTagHelper()
    {
    }

    public IMvcActionDefinition Form { get; set; }

    public ButtonStyle Style { get; set; } = ButtonStyle.Primary;

    public ButtonSize Size { get; set; } = ButtonSize.Small;

    public bool ShowSpinner { get; set; }

    [HtmlAttributeName("asp-all-route-data", DictionaryAttributePrefix = "asp-route-")]
    public IDictionary<string, string> RouteValues { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        output.TagName = "button";
        output.Attributes.Add("type", "submit");

        if (Form != null)
        {
            output.Attributes.Add("form", Form.GetFormId());
        }

        if (RouteValues.Count > 0)
        {
            var first = RouteValues.First();
            output.Attributes.Add("name", first.Key);
            output.Attributes.Add("value", first.Value);
        }

        output.Attributes.AppendAttribute("class", $"btn btn-{Style.GetDescription().ToLower()} {Size.GetData<string>("css")}");

        if (ShowSpinner)
        {
            //Hidden until the form is submitted (ajaxForm in jquery.bluechilli-mvc.js shows and hides it)
            output.PostContent.SetHtmlContent("<span class=\"spinner-border spinner-border-sm ms-2 hide\"></span>");
        }
    }
}

/// <summary>
/// Cancel/close button for a &lt;modal-footer&gt; or &lt;off-canvas-footer&gt;: &lt;buttonclose&gt;Cancel&lt;/buttonclose&gt;.
/// The enclosing footer tells it which component to dismiss; the style is always neutral.
/// </summary>
[HtmlTargetElement("buttonclose")]
public class ButtonCloseTagHelper : TagHelper
{
    // Set by ModalFooterTagHelper and OffCanvasFooterTagHelper to the data-bs-dismiss value.
    internal const string DismissKey = "buttonclose-dismiss";

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        if (!context.Items.TryGetValue(DismissKey, out var dismiss))
            throw new InvalidOperationException("<buttonclose> must be inside <modal-footer> or <off-canvas-footer>.");

        output.TagName = "button";
        output.TagMode = TagMode.StartTagAndEndTag;
        output.Attributes.SetAttribute("type", "button");
        output.Attributes.SetAttribute("data-bs-dismiss", dismiss);
        output.Attributes.AppendAttribute("class", $"btn btn-{ButtonStyle.Neutral.GetDescription().ToLower()} {ButtonSize.Small.GetData<string>("css")}");
    }
}
