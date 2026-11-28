using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;

namespace ChilliCoreTemplate.Service.EmailAccount;

/// <summary>
/// Groups ErrorLogs rows that are the same underlying fault, so triage can track one issue per fault.
/// <para>
/// With an exception the key is the exception type plus the stack signature: the throw-site frame and the first
/// three application frames, without file paths or line numbers so a deploy that shifts lines keeps the fingerprint.
/// The call chain is what tells NullReferenceExceptions apart, as their message never varies. Two null dereferences
/// in the same method on the same call path do share a fingerprint - the full stack on the row still has the line.
/// </para>
/// <para>
/// Without an exception the key is the normalised message template; with one that was never thrown (so has no
/// stack) it is the type plus the normalised exception message. Normalising replaces ids, guids, emails and quoted
/// values with placeholders.
/// </para>
/// </summary>
public static class ErrorFingerprint
{
    private const int AppFrameCount = 3;
    private const string AppNamespace = "ChilliCoreTemplate.";

    private static readonly Regex FrameLine = new Regex(@"^\s*at\s+(?<frame>.+?)(\s+in\s+.+?:line\s+\d+)?\s*$", RegexOptions.Compiled);
    private static readonly Regex GuidValue = new Regex(@"\b[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}\b", RegexOptions.Compiled);
    private static readonly Regex Email = new Regex(@"[^\s@'""]+@[^\s@'""]+\.[^\s@'""]+", RegexOptions.Compiled);
    private static readonly Regex Quoted = new Regex(@"'[^']*'|""[^""]*""", RegexOptions.Compiled);
    private static readonly Regex Number = new Regex(@"\d+", RegexOptions.Compiled);
    private static readonly Regex Whitespace = new Regex(@"\s+", RegexOptions.Compiled);

    /// <param name="messageTemplate">The Serilog template, which is steadier than the rendered message. ChilliSource's
    /// LogMessage passes rendered text as the template, hence it is normalised too.</param>
    public static string Compute(string exceptionMessage, string messageTemplate, string exception)
    {
        var type = ExceptionType(exceptionMessage);
        var signature = StackSignature(exception);

        var key = type != null && signature.Count > 0
            ? String.Join("|", new[] { type }.Concat(signature))
            : String.Join("|", type, Normalise(MessageText(exceptionMessage) ?? messageTemplate));

        var hash = SHA256.HashData(Encoding.UTF8.GetBytes(key));
        return Convert.ToHexString(hash, 0, 6).ToLowerInvariant();
    }

    /// <summary>ExceptioMessageEnricher writes the column as "{Type.Name}: {Message}".</summary>
    public static string ExceptionType(string exceptionMessage)
    {
        if (String.IsNullOrEmpty(exceptionMessage)) return null;

        var index = exceptionMessage.IndexOf(": ", StringComparison.Ordinal);
        return index > 0 ? exceptionMessage.Substring(0, index) : null;
    }

    private static string MessageText(string exceptionMessage)
    {
        var type = ExceptionType(exceptionMessage);
        return type == null ? exceptionMessage : exceptionMessage.Substring(type.Length + 2);
    }

    /// <summary>The throw-site frame followed by the first application frames, file paths and line numbers removed.</summary>
    public static List<string> StackSignature(string exception)
    {
        var frames = Frames(exception).ToList();
        if (frames.Count == 0) return frames;

        var appFrames = frames.Skip(1).Where(f => f.StartsWith(AppNamespace, StringComparison.Ordinal)).Take(AppFrameCount);
        return new[] { frames[0] }.Concat(appFrames).ToList();
    }

    /// <summary>The first application frame, or the throw site when the stack never reaches application code.</summary>
    public static string TopFrame(string exception)
    {
        var frames = Frames(exception).ToList();
        return frames.FirstOrDefault(f => f.StartsWith(AppNamespace, StringComparison.Ordinal)) ?? frames.FirstOrDefault();
    }

    private static IEnumerable<string> Frames(string exception)
    {
        if (String.IsNullOrEmpty(exception)) yield break;

        foreach (var line in exception.Split('\n'))
        {
            var match = FrameLine.Match(line);
            //compiler-generated names (<Method>d__12, <>c__DisplayClass4_0, b__3) renumber between builds
            if (match.Success) yield return Number.Replace(match.Groups["frame"].Value, "#");
        }
    }

    public static string Normalise(string text)
    {
        if (String.IsNullOrEmpty(text)) return text;

        text = GuidValue.Replace(text, "{guid}");
        text = Email.Replace(text, "{email}");
        text = Quoted.Replace(text, "'{value}'");
        text = Number.Replace(text, "{n}");
        return Whitespace.Replace(text, " ").Trim();
    }
}
