using ChilliSource.Cloud.Web.MVC;
using ChilliSource.Core.Extensions;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.TagHelpers;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using System;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Web.TagHelpers
{
    /// <summary>
    /// https://getbootstrap.com/docs/5.0/components/dropdowns/
    /// </summary>
    [HtmlTargetElement("button-dropdown")]
    [RestrictChildren("item", "itempost", "item-divider", "submenu")]
    public class ButtonDropdownTagHelper : TagHelper
    {
        public string Title { get; set; }

        public IconType Icon { get; set; }

        public override async Task ProcessAsync(TagHelperContext context, TagHelperOutput output)
        {
            // Shared with child tag helpers (TagHelperContext.Items flows down to children)
            var state = new ButtonDropdownState();
            context.Items[typeof(ButtonDropdownState)] = state;

            // Run the children first so a <submenu> can set the flag
            await output.GetChildContentAsync();

            output.TagName = "div";
            output.AddClass("dropdown", NullHtmlEncoder.Create());

            var icon = String.Empty;
            if (Icon != IconType.None)
            {
                icon = $"<span class=\"pe-3\"><i class=\"bi bi-{Icon.GetData<string>("Icon")}\"></i></span>";
            }

            // Keep the menu open while a submenu is used
            var autoClose = state.HasSubmenu ? " data-bs-auto-close=\"outside\"" : String.Empty;

            var button = $"<button class=\"btn btn-sm btn-neutral dropdown-toggle\" type=\"button\" data-bs-toggle=\"dropdown\"{autoClose}>{icon}{Title}</button>";
            var list = $"<ul class=\"dropdown-menu dropdown-menu-xs\">";

            output.PreContent.SetHtmlContent(button + list);
            output.PostContent.SetHtmlContent("</ul>");
        }
    }

    /// <summary>
    /// A submenu inside a button-dropdown, opening a nested dropdown list on hover.
    /// Direction defaults to dropstart but can be set to dropend.
    /// </summary>
    [HtmlTargetElement("submenu", ParentTag = "button-dropdown")]
    [RestrictChildren("item", "itempost", "item-divider")]
    public class ButtonDropdownSubmenuTagHelper : TagHelper
    {
        [HtmlAttributeNotBound]
        [ViewContext]
        public ViewContext ViewContext { get; set; }

        public string Title { get; set; }

        public SubmenuDropDirection Direction { get; set; } = SubmenuDropDirection.Dropstart;

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            // Tell the parent a submenu exists
            if (context.Items.TryGetValue(typeof(ButtonDropdownState), out var value) && value is ButtonDropdownState state)
            {
                state.HasSubmenu = true;
            }

            output.TagName = "li";
            output.AddClass(Direction == SubmenuDropDirection.Dropstart ? "dropstart" : "dropend", NullHtmlEncoder.Create());

            var toggle = $"<a class=\"dropdown-item dropdown-toggle\" data-bs-toggle=\"dropdown\" href=\"#\">{Title}</a>";
            var list = "<ul class=\"dropdown-menu\">";

            output.PreContent.SetHtmlContent(toggle + list);
            output.PostContent.SetHtmlContent("</ul>");

            var script = "<script>$(function(){$('.dropdown-menu .dropstart, .dropdown-menu .dropend').each(function(){var $li=$(this);var $toggle=$li.find('[data-bs-toggle=\"dropdown\"]').first();var $menu=$li.find('.dropdown-menu').first();var inst=null;var hideTimer=null;function cancelHide(){if(hideTimer){clearTimeout(hideTimer);hideTimer=null;}}function scheduleHide(){hideTimer=setTimeout(function(){if(inst){inst.hide();}},150);}$li.on('mouseenter',function(){cancelHide();inst=bootstrap.Dropdown.getOrCreateInstance($toggle[0]);inst.show();});$li.on('mouseleave',function(){scheduleHide();});$menu.on('mouseenter',function(){cancelHide();});$menu.on('mouseleave',function(){scheduleHide();});});});</script>";
            CustomScriptsHelper.RegisterCustomScripts(ViewContext, new Guid("9e627691-1683-4613-9956-049b8d84c76c"), script);
        }
    }

    // Item tag helpers target both "button-dropdown" and "submenu" as parent

    [HtmlTargetElement("item", ParentTag= "button-dropdown", Attributes = ActionAttribute)]
    [HtmlTargetElement("item", ParentTag = "submenu", Attributes = ActionAttribute)]
    public class ButtonDropdownItemModalTagHelper : AnchorModalTagHelper
    {
        public ButtonDropdownItemModalTagHelper(IUrlHelperFactory urlHelperFactory) : base(urlHelperFactory)
        {
        }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            output.TagName = "a";
            output.AddClass("dropdown-item", NullHtmlEncoder.Create());
            base.Process(context, output);
            output.PreElement.SetHtmlContent("<li>");
            output.PostElement.SetHtmlContent("</li>");
        }
    }

    [HtmlTargetElement("item", ParentTag = "button-dropdown", Attributes = ActionAttribute)]
    [HtmlTargetElement("item", ParentTag = "submenu", Attributes = ActionAttribute)]
    public class ButtonDropdownItemTagHelper : AnchorTagHelper
    {
        public ButtonDropdownItemTagHelper(IUrlHelperFactory urlHelperFactory) : base(urlHelperFactory)
        {
        }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            output.TagName = "a";
            output.AddClass("dropdown-item", NullHtmlEncoder.Create());
            base.Process(context, output);
            output.PreElement.SetHtmlContent("<li>");
            output.PostElement.SetHtmlContent("</li>");
        }
    }

    [HtmlTargetElement("item", ParentTag = "button-dropdown", Attributes = ActionAttribute)]
    [HtmlTargetElement("item", ParentTag = "submenu", Attributes = ActionAttribute)]
    public class ButtonDropdownItemOffCanvasTagHelper : AnchorOffCanvasTagHelper
    {
        public ButtonDropdownItemOffCanvasTagHelper(IUrlHelperFactory urlHelperFactory) : base(urlHelperFactory)
        {
        }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            output.TagName = "a";
            output.AddClass("dropdown-item", NullHtmlEncoder.Create());
            base.Process(context, output);
            output.PreElement.SetHtmlContent("<li>");
            output.PostElement.SetHtmlContent("</li>");
        }
    }

    [HtmlTargetElement("itempost", ParentTag = "button-dropdown")]
    [HtmlTargetElement("itempost", ParentTag = "submenu")]
    public class ButtonDropdownItemPostTagHelper : ButtonPostTagHelper
    {
        public ButtonDropdownItemPostTagHelper(IUrlHelperFactory urlHelperFactory) : base(urlHelperFactory)
        {
        }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            output.TagName = "a";
            output.AddClass("dropdown-item", NullHtmlEncoder.Create());
            base.Process(context, output);
            output.PreElement.SetHtmlContent("<li>");
            output.PostElement.SetHtmlContent("</li>");
        }
    }

    [HtmlTargetElement("item-divider", ParentTag = "button-dropdown")]
    [HtmlTargetElement("item-divider", ParentTag = "submenu")]
    public class ButtonDropdownItemDividerTagHelper : TagHelper
    {
        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            output.TagName = "hr";
            output.TagMode = TagMode.StartTagOnly;
            output.AddClass("dropdown-divider", NullHtmlEncoder.Create());
            base.Process(context, output);
            output.PreElement.SetHtmlContent("<li>");
            output.PostElement.SetHtmlContent("</li>");
        }
    }

    public enum SubmenuDropDirection
    {
        Dropstart,
        Dropend
    }

    /// <summary>
    /// Flag shared through TagHelperContext.Items between a button-dropdown and its submenu children.
    /// </summary>
    internal class ButtonDropdownState
    {
        public bool HasSubmenu { get; set; }
    }
}
