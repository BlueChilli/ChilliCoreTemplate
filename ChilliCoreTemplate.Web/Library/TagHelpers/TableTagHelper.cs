using ChilliCoreTemplate.Models;
using ChilliSource.Cloud.Web.MVC;
using ChilliSource.Core.Extensions;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.TagHelpers;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Web.TagHelpers
{
    [HtmlTargetElement("table-default")]
    public class TableTagHelper : TagHelper
    {
        public string Class { get; set; }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            output.TagName = "table";
            output.Attributes.SetAttribute("class", $"table table-light table-hover bg-white {Class}");
            output.Attributes.SetAttribute("width", "100%");
        }
    }

    [HtmlTargetElement("tablebutton", Attributes = ActionAttribute)]
    public class TableButtonTagHelper : ButtonBaseTagHelper
    {
        private const string ActionAttribute = "mvc-action";

        public TableButtonTagHelper(IUrlHelperFactory urlHelperFactory) : base(urlHelperFactory)
        {
        }

        [HtmlAttributeName(ActionAttribute)]
        public IMvcActionDefinition Action { get; set; }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            if (Action == null)
                return;

            output.TagName = "a";

            base.Process(context, output);
            output.Attributes.RemoveAll(ActionAttribute);

            var urlHelper = _urlHelperFactory.GetUrlHelper(ViewContext);

            RouteValues.Add("id", "$$$");
            var route = Action.GetRouteValueDictionary();
            route = route.AddRouteValues(RouteValues);

            var url = urlHelper.RouteUrl(route);
            output.Attributes.SetAttribute("href", new HtmlString(url.Replace("'", @"\'").Replace("$$$", "{0}")));
        }
    }

    //return '@{<tablebutton mvc-modal="Mvc.Admin.Widget_Detail" icon="View"></tablebutton>}'.format(row.id);
    [HtmlTargetElement("tablebutton", Attributes = ActionAttribute)]
    public class TableButtonTagModalHelper : ButtonBaseTagHelper
    {
        private const string ActionAttribute = "mvc-modal";

        public TableButtonTagModalHelper(IUrlHelperFactory urlHelperFactory) : base(urlHelperFactory)
        {
        }

        [HtmlAttributeName(ActionAttribute)]
        public IMvcActionDefinition Action { get; set; }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            if (Action == null)
                return;

            base.Process(context, output);
            output.Attributes.RemoveAll(ActionAttribute);

            output.TagName = "button";

            var urlHelper = _urlHelperFactory.GetUrlHelper(ViewContext);
            var url = urlHelper.ModelOpenCommand(Action, new MenuUrlValues { RouteValues = RouteValues }, data: "{id: $(this).data('id')} "); //Space is needed
            output.Attributes.SetAttribute("onclick", new HtmlString(url.Replace("'", @"\'")));
            output.Attributes.SetAttribute("data-id", "{0}");
        }
    }

    //return '@{<tablebutton mvc-offcanvas="Mvc.Admin.Widget_Detail" icon="View"></tablebutton>}'.format(row.id);
    [HtmlTargetElement("tablebutton", Attributes = ActionAttribute)]
    public class TableButtonTagOffCanvasHelper : ButtonBaseTagHelper
    {
        private const string ActionAttribute = "mvc-offcanvas";

        public TableButtonTagOffCanvasHelper(IUrlHelperFactory urlHelperFactory) : base(urlHelperFactory)
        {
        }

        [HtmlAttributeName(ActionAttribute)]
        public IMvcActionDefinition Action { get; set; }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            if (Action == null)
                return;

            base.Process(context, output);
            output.Attributes.RemoveAll(ActionAttribute);

            output.TagName = "button";

            var urlHelper = _urlHelperFactory.GetUrlHelper(ViewContext);
            var url = urlHelper.ModelOpenCommand(Action, new MenuUrlValues { RouteValues = RouteValues }, data: "{id: $(this).data('id')} ", type: "offcanvas"); //Space is needed
            output.Attributes.SetAttribute("onclick", new HtmlString(url.Replace("'", @"\'")));
            output.Attributes.SetAttribute("data-id", "{0}");
        }
    }

    /// <summary>
    /// One-click row action that posts to the action for the row ({0} is the row id), as buttonpost does. A full page
    /// post: the action redirects when it is done. Output is escaped for a single-quoted JS string, like the other
    /// tablebutton helpers.
    /// </summary>
    [HtmlTargetElement("tablebuttonpost", Attributes = ActionAttribute)]
    public class TableButtonTagPostHelper : ButtonBaseTagHelper
    {
        private const string ActionAttribute = "mvc-action";

        public TableButtonTagPostHelper(IUrlHelperFactory urlHelperFactory) : base(urlHelperFactory)
        {
        }

        [HtmlAttributeName(ActionAttribute)]
        public IMvcActionDefinition Action { get; set; }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            if (Action == null)
                return;

            output.TagName = "button";

            base.Process(context, output);
            output.Attributes.RemoveAll(ActionAttribute);

            var urlHelper = _urlHelperFactory.GetUrlHelper(ViewContext);

            RouteValues["id"] = "$$$";
            var route = Action.GetRouteValueDictionary().AddRouteValues(RouteValues);
            var url = urlHelper.RouteUrl(route).Replace("$$$", "{0}");

            output.Attributes.SetAttribute("onclick", new HtmlString($"$.doPost('{url}', '', null);".Replace("'", @"\'")));
        }
    }

    /// <summary>
    /// Row action menu for a DataTables render callback. Like tablebutton it emits {0} for the row id,
    /// and its output is made safe to sit inside a single-quoted JS string: one line, quotes escaped.
    /// </summary>
    [HtmlTargetElement("tablebutton-dropdown")]
    [RestrictChildren("item", "itempost")]
    public class TableButtonDropdownTagHelper : TagHelper
    {
        public ButtonStyle Style { get; set; }

        public IconType Icon { get; set; } = IconType.Menu;

        public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
        {
            var items = (await output.GetChildContentAsync()).GetContent();

            output.TagName = "div";
            output.Attributes.SetAttribute("class", new HtmlString("dropdown d-inline-block"));

            var button = $"<button class=\"btn btn-{Style.GetDescription().ToLower()} {ButtonSize.Small.GetData<string>("css")} btn-square\" type=\"button\" data-bs-toggle=\"dropdown\" aria-expanded=\"false\" aria-label=\"Actions\"><i class=\"bi bi-{Icon.GetData<string>("Icon")}\"></i></button>";
            var html = $"{button}<ul class=\"dropdown-menu dropdown-menu-end dropdown-menu-xs\">{items}</ul>";

            html = Regex.Replace(html, @"\s*[\r\n]+\s*", " ").Replace(@"\", @"\\").Replace("'", @"\'");
            output.Content.SetHtmlContent(html);
        }
    }

    public abstract class TableButtonDropdownItemBaseTagHelper : TagHelper
    {
        protected readonly IUrlHelperFactory _urlHelperFactory;

        protected TableButtonDropdownItemBaseTagHelper(IUrlHelperFactory urlHelperFactory)
        {
            _urlHelperFactory = urlHelperFactory;
        }

        [ViewContext, HtmlAttributeNotBound]
        public ViewContext ViewContext { get; set; }

        [HtmlAttributeName("asp-all-route-data", DictionaryAttributePrefix = "asp-route-")]
        public IDictionary<string, string> RouteValues { get; set; } = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);

        protected IUrlHelper UrlHelper => _urlHelperFactory.GetUrlHelper(ViewContext);

        // Route url with {0} where the row id goes
        protected string RowUrl(IMvcActionDefinition action)
        {
            RouteValues["id"] = "$$$";
            var route = action.GetRouteValueDictionary().AddRouteValues(RouteValues);
            return UrlHelper.RouteUrl(route).Replace("$$$", "{0}");
        }

        // Row id is read back from data-id, as tablebutton mvc-modal does
        protected string OpenCommand(TagHelperOutput output, IMvcActionDefinition action, string type)
        {
            output.Attributes.SetAttribute("data-id", "{0}");
            return UrlHelper.ModelOpenCommand(action, new MenuUrlValues { RouteValues = RouteValues }, data: "{id: $(this).data('id')} ", type: type); //Space is needed
        }

        protected void Render(TagHelperOutput output, string actionAttribute, string href, string onclick = null)
        {
            output.TagName = "a";
            output.TagMode = TagMode.StartTagAndEndTag;
            output.Attributes.RemoveAll(actionAttribute);
            output.AddClass("dropdown-item", NullHtmlEncoder.Create());
            output.Attributes.SetAttribute("href", new HtmlString(href));
            if (onclick != null) output.Attributes.SetAttribute("onclick", new HtmlString(onclick));
            output.PreElement.SetHtmlContent("<li>");
            output.PostElement.SetHtmlContent("</li>");
        }
    }

    [HtmlTargetElement("item", ParentTag = "tablebutton-dropdown", Attributes = ActionAttribute)]
    public class TableButtonDropdownItemTagHelper : TableButtonDropdownItemBaseTagHelper
    {
        private const string ActionAttribute = "mvc-action";

        public TableButtonDropdownItemTagHelper(IUrlHelperFactory urlHelperFactory) : base(urlHelperFactory)
        {
        }

        [HtmlAttributeName(ActionAttribute)]
        public IMvcActionDefinition Action { get; set; }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            if (Action == null)
                return;

            Render(output, ActionAttribute, RowUrl(Action));
        }
    }

    [HtmlTargetElement("item", ParentTag = "tablebutton-dropdown", Attributes = ActionAttribute)]
    public class TableButtonDropdownItemModalTagHelper : TableButtonDropdownItemBaseTagHelper
    {
        private const string ActionAttribute = "mvc-modal";

        public TableButtonDropdownItemModalTagHelper(IUrlHelperFactory urlHelperFactory) : base(urlHelperFactory)
        {
        }

        [HtmlAttributeName(ActionAttribute)]
        public IMvcActionDefinition Action { get; set; }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            if (Action == null)
                return;

            Render(output, ActionAttribute, "javascript: void(0);", OpenCommand(output, Action, "modal"));
        }
    }

    [HtmlTargetElement("item", ParentTag = "tablebutton-dropdown", Attributes = ActionAttribute)]
    public class TableButtonDropdownItemOffCanvasTagHelper : TableButtonDropdownItemBaseTagHelper
    {
        private const string ActionAttribute = "mvc-offcanvas";

        public TableButtonDropdownItemOffCanvasTagHelper(IUrlHelperFactory urlHelperFactory) : base(urlHelperFactory)
        {
        }

        [HtmlAttributeName(ActionAttribute)]
        public IMvcActionDefinition Action { get; set; }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            if (Action == null)
                return;

            Render(output, ActionAttribute, "javascript: void(0);", OpenCommand(output, Action, "offcanvas"));
        }
    }

    [HtmlTargetElement("itempost", ParentTag = "tablebutton-dropdown", Attributes = ActionAttribute)]
    public class TableButtonDropdownItemPostTagHelper : TableButtonDropdownItemBaseTagHelper
    {
        private const string ActionAttribute = "mvc-action";

        public TableButtonDropdownItemPostTagHelper(IUrlHelperFactory urlHelperFactory) : base(urlHelperFactory)
        {
        }

        [HtmlAttributeName(ActionAttribute)]
        public IMvcActionDefinition Action { get; set; }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            if (Action == null)
                return;

            Render(output, ActionAttribute, "javascript: void(0);", $"$.doPost('{RowUrl(Action)}', '', null);");
        }
    }
}
