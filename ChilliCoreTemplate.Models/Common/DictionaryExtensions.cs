using System;
using System.Collections.Generic;

namespace ChilliCoreTemplate.Models;

/// <summary>
/// Extension helpers for IReadOnlyDictionary / Dictionary.
/// </summary>
public static class DictionaryExtensions
{
    /// <summary>
    /// Tries to get the value for the first key in <paramref name="keys"/> that exists in <paramref name="dictionary"/>.
    /// Returns true and sets <paramref name="value"/> when a match is found; otherwise returns false and sets <paramref name="value"/> to default.
    /// </summary>
    public static bool TryGetFirstValue<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> dictionary, IEnumerable<TKey> keys, out TValue value)
    {
        if (dictionary == null) throw new ArgumentNullException(nameof(dictionary));
        if (keys == null)
        {
            value = default;
            return false;
        }

        foreach (var key in keys)
        {
            if (key != null && dictionary.TryGetValue(key, out value))
            {
                return true;
            }
        }

        value = default;
        return false;
    }

    /// <summary>
    /// Convenience overload using params for keys.
    /// </summary>
    public static bool TryGetFirstValue<TKey, TValue>(this IReadOnlyDictionary<TKey, TValue> dictionary, out TValue value, params TKey[] keys)
        => TryGetFirstValue(dictionary, (IEnumerable<TKey>)keys, out value);
}
