using Microsoft.AspNetCore.Html;
using Microsoft.AspNetCore.Mvc.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Web
{
    public static class MenuHtmlHelper
    {
        public static MenuElement GetCurrentMenu(this IHtmlHelper htmlHelper)
        {
            return MenuConfigByRole.GetCurrentMenu(htmlHelper.ViewContext.HttpContext);
        }

        /// <summary>
        /// Convert a standard string into a htmlstring for rendering in a view
        /// </summary>
        public static HtmlString ToHtmlString(this string value)
        {
            return new HtmlString(value);
        }
    }
}
