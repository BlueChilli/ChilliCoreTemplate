using ChilliCoreTemplate.Models;
using ChilliSource.Cloud.Core;
using ChilliSource.Cloud.Web.MVC;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Mvc.ViewFeatures;
using Microsoft.AspNetCore.Razor.TagHelpers;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Threading;

namespace ChilliCoreTemplate.Web.TagHelpers;

/// <summary>
/// Drag-and-drop dropzone for several files, with size and extension limits, already uploaded files and an unobtrusive
/// "required" rule. Script: wwwroot/Scripts/includeAll/multiple-file-upload.js.
/// &lt;multiple-file-upload destination="Files" existing-files="Model.ExistingFiles" supported=".pdf,.docx" max-size="10485760" is-required="true" /&gt;
/// Kept files post back as ExistingFiles[i].Guid.
/// </summary>
[HtmlTargetElement("multiple-file-upload")]
public class MultipleFileUploadTagHelper : TagHelper
{
    private const string DestinationAttributeName = "destination";
    private const string MaxSizeAttributeName = "max-size";
    private const string SupportedAttributeName = "supported"; // comma separated list of extensions (.pdf)

    [HtmlAttributeName(DestinationAttributeName)]
    public ModelExpression Destination { get; set; }

    public IEnumerable<IExistingFile> ExistingFiles { get; set; } = [];

    public bool IsRequired { get; set; }

    [HtmlAttributeName(MaxSizeAttributeName)]
    public long MaxSizeBytes { get; set; } = 10 * 1024 * 1024; // 10MB default

    [HtmlAttributeName(SupportedAttributeName)]
    public string SupportedRaw { get; set; }

    private static int _sequence;

    [HtmlAttributeNotBound]
    [ViewContext]
    public ViewContext ViewContext { get; set; }

    public override void Process(TagHelperContext context, TagHelperOutput output)
    {
        var idSuffix = Interlocked.Increment(ref _sequence);
        var inputId = $"mfu_input_{idSuffix}";
        var containerId = $"mfu_container_{idSuffix}";

        var fieldName = Destination?.Name ?? "Files";
        var maxSizeDisplay = FormatSize(MaxSizeBytes);

        var supportedList = ParseSupported(SupportedRaw);
        var acceptValue = BuildAcceptAttribute(supportedList);

        output.TagName = "div";
        output.Attributes.SetAttribute("id", containerId);
        output.Attributes.SetAttribute("class", "mfu position-relative");

        var supportedDisplay = supportedList.Any()
            ? string.Join(", ", supportedList.Select(x => x.Display))
            : "Any";

        var encoder = HtmlEncoder.Default;
        var acceptAttributes = acceptValue != null
            ? $"accept=\"{encoder.Encode(acceptValue)}\" extensions=\"{encoder.Encode(string.Join(",", supportedList.Select(x => x.Extension)))}\""
            : "";

        var html = $"""
<div class="mfu-dropzone border border-2 bg-surface-secondary rounded px-4 py-10 text-center user-select-none" style="border-style: dashed !important; cursor: pointer;"
     data-mfu
     data-input-id="{inputId}"
     data-max-size="{MaxSizeBytes}"
     data-required="{(IsRequired ? "true" : "false")}">
    <input type="file" id="{inputId}" name="{encoder.Encode(fieldName)}" multiple class="d-none validate" {acceptAttributes} />
    <p class="mfu-instructions text-sm text-muted mb-0">
        Drag and drop files here,
        <span class="text-primary text-decoration-underline mfu-browse">or click to browse</span>
    </p>
    <p class="mfu-errors text-xs text-danger mt-2 d-none"></p>
</div>
<div class="d-flex justify-content-between text-xs text-muted mt-1">
    <div class="mfu-supported">Supported files: {encoder.Encode(supportedDisplay)}</div>
    <div class="mfu-max">Maximum size: {maxSizeDisplay}</div>
</div>
<ul class="mfu-file-list list-unstyled mt-3 text-xs"></ul>
""";

        output.Content.SetHtmlContent(html);

        var existing = (ExistingFiles ?? [])
            .Select(f => new { guid = f.Guid, fileName = f.FileName })
            .ToList();

        var options = new
        {
            existingFiles = existing,
            required = IsRequired,
            fieldBaseName = "ExistingFiles" // hidden inputs: ExistingFiles[i].Guid
        };

        // The default JavaScriptEncoder escapes <, > and quotes, so file names can't close the script tag
        var optionsJson = JsonSerializer.Serialize(options);

        var script = $"""
<script>
window.MultipleFileUploadInit && window.MultipleFileUploadInit("{containerId}", {optionsJson});
</script>
""";
        CustomScriptsHelper.RegisterCustomScripts(ViewContext, Guid.NewGuid(), script);
    }

    private static string FormatSize(long bytes)
    {
        const long MB = 1024 * 1024;
        const long KB = 1024;
        if (bytes >= MB) return $"{bytes / MB}MB";
        if (bytes >= KB) return $"{bytes / KB}KB";
        return $"{bytes}B";
    }

    private static List<SupportedItem> ParseSupported(string raw)
    {
        var list = new List<SupportedItem>();
        if (string.IsNullOrWhiteSpace(raw)) return list;

        foreach (var part in raw.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var ext = (part.StartsWith('.') ? part : "." + part).ToLowerInvariant();
            if (list.Any(x => x.Extension == ext)) continue;
            list.Add(new SupportedItem { Extension = ext, Display = ext.Trim('.').ToUpperInvariant() });
        }
        return list;
    }

    private static string BuildAcceptAttribute(List<SupportedItem> items)
    {
        if (items.Count == 0) return null;
        var mimeMapping = GlobalConfiguration.Instance.GetMimeMapping();
        var mimeTypes = new List<string>();
        foreach (var item in items)
        {
            var mimeType = mimeMapping.GetMimeType("dummy" + item.Extension);
            if (mimeType.Equals("application/octet-stream", StringComparison.InvariantCultureIgnoreCase))
            {
                mimeTypes.Add(item.Extension);
            }
            else if (!mimeTypes.Contains(mimeType))
            {
                mimeTypes.Add(mimeType);
            }
        }

        return string.Join(",", mimeTypes);
    }

    private class SupportedItem
    {
        public string Extension { get; set; }
        public string Display { get; set; }
    }
}
