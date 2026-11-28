using DataTables.AspNet.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using System.Linq;

namespace ChilliCoreTemplate.Web;

/// <summary>
/// Turns away a list-data request that didn't come from a DataTables table. Without <c>draw</c> the binder leaves
/// the <see cref="IDataTablesRequest"/> null, and without <c>length</c> the services divide by zero when paging,
/// so every <c>ListData</c> action would crash on a typed or scanned address. Registered globally in Startup.
/// </summary>
public class DataTablesRequestFilter : IActionFilter
{
    public void OnActionExecuting(ActionExecutingContext context)
    {
        var invalid = context.ActionDescriptor.Parameters
            .Where(p => p.ParameterType == typeof(IDataTablesRequest))
            .Any(p => !IsValid(context.ActionArguments.TryGetValue(p.Name, out var value) ? value as IDataTablesRequest : null));

        if (invalid) context.Result = new BadRequestResult();
    }

    public void OnActionExecuted(ActionExecutedContext context) { }

    public static bool IsValid(IDataTablesRequest model) => model is { Length: > 0 };
}
