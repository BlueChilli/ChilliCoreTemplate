using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using Microsoft.AspNetCore.Routing;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Web.TagHelpers
{
    [HtmlTargetElement(Attributes = "condition")]
    public class ConditionTagHelper : TagHelper
    {
        public bool Condition { get; set; }

        /// <summary>
        /// For a tag helper that renders its own children: true when the element's condition is false, so it can skip
        /// them (they often dereference what the condition guards) whether or not this helper has run yet.
        /// </summary>
        internal static bool IsFalse(TagHelperContext context)
        {
            return context.AllAttributes.TryGetAttribute("condition", out var condition) && condition.Value is false;
        }

        public override void Process(TagHelperContext context, TagHelperOutput output)
        {
            if (!Condition)
            {
                output.SuppressOutput();
            }
        }
    }
}
