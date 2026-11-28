using System;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace ChilliCoreTemplate.Tests;

/// <summary>
/// Runs every test as if the machine were in UTC, as production is. Anything that falls back on the machine's
/// timezone - an unspecified DateTime converted to a DateTimeOffset, ToLocalTime() - then behaves here as it does
/// on the server, rather than passing only on a dev machine in a particular timezone. .NET on Windows ignores TZ,
/// so this replaces the cached TimeZoneInfo.Local through reflection.
/// </summary>
internal static class UtcTimeZone
{
    [ModuleInitializer]
    internal static void Initialize()
    {
        var cache = typeof(TimeZoneInfo).GetField("s_cachedData", BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
        var localTimeZone = cache?.GetType().GetField("_localTimeZone", BindingFlags.NonPublic | BindingFlags.Instance);
        if (localTimeZone == null) throw new InvalidOperationException("TimeZoneInfo internals have changed, so the tests cannot be forced to UTC. Update UtcTimeZone.");

        localTimeZone.SetValue(cache, TimeZoneInfo.Utc);
    }
}
