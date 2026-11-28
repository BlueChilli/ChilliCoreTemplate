using Microsoft.AspNetCore.Mvc.Filters;
using System;

namespace ChilliCoreTemplate.Web.Library;

/// <summary>
/// Excludes the request from the api log (HttpLogMiddleware).
/// Requests that end in an unhandled exception are still logged.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
public class HttpLogExemptAttribute : Attribute, IResourceFilter
{
    public const string HttpContextItemKey = "HttpLogExempt";

    //resource filter so the request is exempt even when it fails model binding / validation
    public void OnResourceExecuting(ResourceExecutingContext context)
    {
        context.HttpContext.Items[HttpContextItemKey] = true;
    }

    public void OnResourceExecuted(ResourceExecutedContext context)
    {
    }
}
