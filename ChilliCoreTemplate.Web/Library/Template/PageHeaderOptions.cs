using ChilliSource.Cloud.Web;
using ChilliSource.Cloud.Web.MVC;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Web;
using ChilliCoreTemplate.Models;
using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc;
using ChilliSource.Core.Extensions;
using Microsoft.AspNetCore.Http;

namespace ChilliCoreTemplate.Web
{
    public class PageHeaderOptions
    {
        List<BreadcrumbPathItem> _pathItems = new List<BreadcrumbPathItem>();

        /// <summary>
        /// Override the name of the last item in the breadcrumb, usually to set the name of the entity or the action like Create
        /// Title = Model.Id == 0 ? "Create" : Model.Page
        /// </summary>
        public string Title { get; set; }

        /// <summary>
        /// Heading defaults to title if not set
        /// </summary>
        public string Heading { get; set; }

        /// <summary>
        /// General page description or instructions (can contain html)
        /// </summary>
        public string Description { get; set; }

        /// <summary>
        /// Status labels which are rendered after the page title 
        /// </summary>
        public List<PageHeaderStatus> Status { get; set; } = [];

        /// <summary>
        /// Step indicator shown in the header (e.g. a setup wizard). Steps before the active one show as completed.
        /// </summary>
        public List<PageHeaderStep> Steps { get; set; } = [];

        public List<string> Tabs { get; set; } = new List<string>();

        /// <summary>
        /// Zero-based index of the active tab
        /// </summary>
        public int TabActiveId { get; set; }

        /// <summary>
        /// Buttons shown on the right of the tab bar, per tab (TabButton.TabId is the tab id: index + 1)
        /// </summary>
        public List<TabButton> TabButtons { get; set; } = [];

        /// <summary>
        /// Tab id (index + 1) from which tabs are aligned to the right
        /// </summary>
        public int? TabSplitId { get; set; }

        public IReadOnlyList<BreadcrumbPathItem> PathItems { get { return _pathItems; } } 

        public void AddPath(string text, string url = null)
        {
            this.AddPath(new BreadcrumbPathItem()
            {
                Text = text,
                Url = url
            });
        }

        public void AddPath(BreadcrumbPathItem item)
        {
            if (item == null)
                throw new ArgumentNullException(nameof(item));

            this._pathItems.Add(item);
        }

        public void AddPath(IUrlHelper urlHelper, IMvcActionDefinition action, string text, string url = null, BreadCrumbPath path = BreadCrumbPath.Before)
        {
            var item = new BreadcrumbPathItem()
            {
                Text = text,
                Url = url
            };
            var index = PathItems.IndexOf(x => x.Url == action.Url(urlHelper));
            if (index < 0) AddPath(item);
            else _pathItems.Insert(index + (path == BreadCrumbPath.Before ? 0 : 1), item);
        }

        public void AddPath(string textMatch, BreadCrumbPath path, string text, string url = null)
        {
            var item = new BreadcrumbPathItem()
            {
                Text = text,
                Url = url
            };
            var index = PathItems.IndexOf(x => x.Text == textMatch);
            if (index < 0) AddPath(item);
            else _pathItems.Insert(index + (path == BreadCrumbPath.Before ? 0 : 1), item);
        }

        public void AlterPath(IUrlHelper urlHelper, IMvcActionDefinition action, string text, string url = null)
        {
            var item = new BreadcrumbPathItem()
            {
                Text = text,
                Url = url
            };
            var index = PathItems.IndexOf(x => x.Url == action.Url(urlHelper));
            if (index < 0) AddPath(item);
            else _pathItems[index] = item;
        }

        /// <summary>
        /// Changes the url of the breadcrumb item with this text
        /// </summary>
        public void AlterPath(string textMatch, string url)
        {
            var index = PathItems.IndexOf(x => x.Text == textMatch);
            if (index >= 0) _pathItems[index].Url = url;
        }

        public void RemovePath(IUrlHelper urlHelper, IMvcActionDefinition action)
        {
            var index = PathItems.IndexOf(x => x.Url == action.Url(urlHelper));
            if (index >= 0) _pathItems.RemoveAt(index);
        }
    }

    public class PageHeaderStatus
    {
        public PageHeaderStatus(string status, LabelType labelType, IconType? iconType = null)
        {
            Status = status;
            LabelType = labelType;
            IconType = iconType;
        }

        /// <summary>
        /// From an enum value with [Data("LabelType", ...)] and optionally [Data("IconType", ...)]; the text is its description
        /// </summary>
        public static PageHeaderStatus Create<T>(T status) where T : struct, Enum
        {
            var labelType = status.GetData<LabelType>("LabelType");
            var iconType = status.GetData<IconType?>("IconType");
            return new PageHeaderStatus(status.GetDescription(), labelType, iconType);
        }

        public LabelType LabelType { get; set; }
        private string Status { get; set; }
        private IconType? IconType { get; set; }

        public IHtmlContent GetTitle()
        {
            var iconClass = IconType?.GetData<string>("Icon");
            var iconHtml = string.IsNullOrEmpty(iconClass) ? "" : $"<i class=\"bi bi-{iconClass}\"></i> ";
            return new HtmlString($"{iconHtml}{System.Net.WebUtility.HtmlEncode(Status)}");
        }
    }

    public static class PageHeaderStatusExtensions
    {
        public static void Add(this List<PageHeaderStatus> list, string status, LabelType labelType)
        {
            list.Add(new PageHeaderStatus(status, labelType));
        }
    }

    public class TabButton
    {
        /// <summary>
        /// Tab id (index + 1)
        /// </summary>
        public int TabId { get; set; }

        public List<IHtmlContent> Buttons { get; set; } = [];
    }

    public class PageHeaderStep
    {
        public string Name { get; set; }
        public bool Active { get; set; }
    }

    public class BreadcrumbPathItem
    {
        public string Text { get; set; }
        public string Url { get; set; }
    }

    public static class BreadcrumbOptionsExtensions
    {
        public static void AddPath(this PageHeaderOptions options, IUrlHelper urlHelper, string text, IMvcActionDefinition mvcAction)
        {
            var url = mvcAction.Url(urlHelper);
            options.AddPath(new BreadcrumbPathItem() { Text = text, Url = url });
        }

        public static void AddDefaultBreadcrumbItems(this PageHeaderOptions options, HttpContext httpContext)
        {
            var currentMenu = MenuConfigByRole.GetCurrentMenu(httpContext);
            if (currentMenu != null)
            {
                var ancestry = currentMenu.GetAncestry(includeSelf: true).Where(a => !a.BreadcrumbHidden).ToList();
                if (ancestry.Count > 0)
                {
                    for (int i = 0; i < ancestry.Count - 1; i++)
                    {
                        var menu = ancestry[i];
                        options.AddPath(new BreadcrumbPathItem() { Text = menu.Title, Url = menu.Url });
                    }

                    //last item
                    var lastItem = ancestry[ancestry.Count - 1];
                    options.AddPath(new BreadcrumbPathItem() { Text = options.Title.DefaultTo(lastItem.Title ?? ""), Url = lastItem.Url });
                }
            }
            else if (!String.IsNullOrEmpty(options.Title))
            {
                options.AddPath(new BreadcrumbPathItem() { Text = options.Title });
            }
        }

        public static LabelType ToLabelType(this string status)
        {
            switch (status)
            {
                case "danger": return LabelType.Danger;
                case "info": return LabelType.Info;
                //case "plain": return LabelType.Plain;
                //case "primary": return LabelType.Primary;
                case "success": return LabelType.Success;
            }
            return LabelType.Warning;
        }
    }

    public enum BreadCrumbPath
    {
        Before,
        After
    }
}