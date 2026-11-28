using ChilliCoreTemplate.Models;
using Microsoft.AspNetCore.Http;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Web;

/// <summary>
/// Answers bot probes (Hosting:BannedPaths prefixes and Hosting:BannedFileExtensions) with an empty 204 before the rest
/// of the pipeline runs, so they cost nothing and don't fill the logs with 404s.
/// </summary>
public class BannedRequestMiddleware
{
    private readonly RequestDelegate _next;
    private readonly List<string> _bannedPaths;
    private readonly List<string> _bannedExtensions;

    public BannedRequestMiddleware(RequestDelegate next, ProjectSettings settings)
    {
        _next = next;
        _bannedPaths = settings.Hosting.BannedPaths ?? [];
        _bannedExtensions = settings.Hosting.BannedFileExtensions ?? [];
    }

    public async Task InvokeAsync(HttpContext context)
    {
        var path = context.Request.Path.Value ?? string.Empty;

        foreach (var bannedPath in _bannedPaths)
        {
            if (path.StartsWith(bannedPath, StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status204NoContent;
                return;
            }
        }

        foreach (var ext in _bannedExtensions)
        {
            if (path.EndsWith(ext, StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status204NoContent;
                return;
            }
        }

        await _next(context);
    }
}
