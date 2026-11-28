using System;

namespace ChilliCoreTemplate.Models;

/// <summary>
/// A file already uploaded, listed by &lt;multiple-file-upload existing-files="..."&gt; so it can be kept or removed.
/// </summary>
public interface IExistingFile
{
    public Guid Guid { get; set; }

    public string FileName { get; set; }
}
