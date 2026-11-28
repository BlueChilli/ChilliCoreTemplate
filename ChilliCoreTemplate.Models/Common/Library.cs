using ChilliSource.Cloud.Core;
using ChilliSource.Cloud.Core.Email;
using ChilliSource.Cloud.Core.Phone;
using ChilliSource.Cloud.Web;
using ChilliSource.Cloud.Web.MVC;
using ChilliSource.Core.Extensions;
using CsvHelper.Configuration;
using Humanizer;
using LazyCache;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Caching.Memory;
using NodaTime;
using NodaTime.TimeZones;
using PhoneNumbers;
using SixLabors.Fonts;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net.Http;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Web;

namespace ChilliCoreTemplate.Models
{
    public static class CommonLibrary
    {
        public static int? CalculateHash(string source) { return source == null ? null : source.ToLowerInvariant().GetIndependentHashCode(); }


        public const string DefaultTimezone = "Australia/Sydney";

        public static DateTimeZone DefaultDateTimezone => DateTimeZoneProviders.Tzdb[DefaultTimezone];


        //TODO use if possible current user timezone
        public static DateTime ToTimezone(this DateTime dt)
        {
            return dt.ToTimezone(DefaultTimezone);
        }

        public static DateTime? ToTimezone(this DateTime? dt)
        {
            return dt.HasValue ? (DateTime?)dt.Value.ToTimezone(DefaultTimezone) : null;
        }

        public static DateTime ToUtcTimezone(this DateTime dt)
        {
            return dt.ToUtcTimezone(DefaultTimezone);
        }

        public static DateTime? ToUtcTimezone(this DateTime? dt)
        {
            return dt.HasValue ? (DateTime?)dt.Value.ToUtcTimezone(DefaultTimezone) : null;
        }

        /// <summary>
        /// True when a user-entered calendar date is after today's date in the given timezone.
        /// Dates from the date picker carry no time or timezone, so they must be compared as dates in the relevant timezone rather than against UTC.
        /// </summary>
        /// <param name="date">The date to check.</param>
        /// <param name="timezone">Falls back to the default timezone when null.</param>
        public static bool IsFutureDate(DateTime date, string timezone)
        {
            var today = DateTime.UtcNow.ToTimezone(timezone ?? DefaultTimezone).Date;
            return date.Date > today;
        }

        public static string ToFormattedDate(this DateTime dt)
        {
            return dt.ToString("dd MMMM yyyy");
        }

        public static string ToFormattedDateTime(this DateTime dt)
        {
            return dt.ToString("dd MMM yyyy HH:mm");
        }

        public static string ToFormattedTime(this DateTime dt)
        {
            return dt.ToString("hh:mm tt");
        }

        public static string ToDefault(this DateTime dt)
        {
            return dt.ToString(Constants.DefaultDateFormat);
        }

        public static DateTimeOffset SetTime(this DateTimeOffset dt, int hour)
        {
            return new DateTimeOffset(new DateTime(dt.Year, dt.Month, dt.Day, hour, 0, 0), dt.Offset);
        }

        public static List<TzdbZoneLocation> TimeZones()
        {
            return TzdbDateTimeZoneSource.Default
                .ZoneLocations
                .OrderBy(x => x.CountryName)
                .ToList();
        }

        public static string PhoneFormat(string phone, string region)
        {
            if (String.IsNullOrEmpty(phone)) return phone;
            if (region.Length > 2)
            {
                region = new RegionInfo(region).TwoLetterISORegionName;
            }

            var util = PhoneNumberUtil.GetInstance();
            try
            {
                var phoneNumber = util.Parse(phone, region);
                return $"+{phoneNumber.FormatPhoneNumber(PhoneNumberFormat.INTERNATIONAL)}";
            }
            catch
            {
                return phone;
            }
        }

        public static IReadOnlyDictionary<string, object> AddRouteValues(this IReadOnlyDictionary<string, object> route, IDictionary<string, string> routeValues)
        {
            if (routeValues == null || routeValues.Count == 0) return route;

            var result = new RouteValueDictionary(route);
            foreach (var set in routeValues) result[set.Key] = set.Value;

            return result;
        }

        public static SelectList ToSelectList(this List<DataLinkModel> list)
        {
            return list.ToSelectList(v => v.Id, t => t.Name);
        }

        /// <summary>
        /// Returns the plural form of a word if count is not 1.
        /// </summary>
        /// <param name="s">Word to pluralise.</param>
        /// <param name="count">Number of items that represent word.</param>
        /// <param name="outputCount">Optionally return word prefixed with count</param>
        /// <returns>A string value in plural format.</returns>
        public static string ToPlural(this string s, int count = 0, bool outputCount = true)
        {
            if (count != 1)
                s = s.Pluralize();
            return (outputCount) ? String.Format("{0} {1}", count, s) : s;
        }

        public static DateTimeOffset DateTimeOffsetUtcNow(string timezone, bool includeTimeComponent = true)
        {
            if (includeTimeComponent) return DateTimeOffset(DateTime.UtcNow, timezone);

            var time = DateTime.UtcNow.ToTimezone(timezone);
            return DateTimeOffset(time.Date, timezone, alreadyInTimeZone: true);
        }

        public static DateTimeOffset DateTimeOffsetUtcNow(TimeSpan offset, bool includeTimeComponent = true)
        {
            var now = SystemClock.Instance.GetCurrentInstant();
            var timezone = DateTimeZoneProviders.Tzdb.Ids.Where(x => DateTimeZoneProviders.Tzdb[x].GetUtcOffset(now).ToTimeSpan() == offset).FirstOrDefault();

            return DateTimeOffsetUtcNow(timezone, includeTimeComponent);
        }

        public static DateTimeOffset DateTimeOffset(DateTime dt, string timezone, bool alreadyInTimeZone = false)
        {
            var zoned = alreadyInTimeZone
                ? LocalDateTime.FromDateTime(dt).InZoneLeniently(DateTimeZoneProviders.Tzdb[timezone])
                : Instant.FromDateTimeUtc(dt).InZone(DateTimeZoneProviders.Tzdb[timezone]);
            return zoned.ToDateTimeOffset();
        }

        public static string BuildUrl(string url, object parameters)
        {
            if (parameters == null) return url;

            return new Uri(url).AddQuery(parameters).ToString();
        }

        public static string GetFirstName(string fullName, bool dropMiddleNames = false)
        {
            if (String.IsNullOrEmpty(fullName)) return null;
            string result;
            if (fullName.Contains(',')) result = fullName.Split(',')[1];
            else result = fullName.Split(' ').SkipLast(1).ToDelimitedString(" ");
            result = String.IsNullOrWhiteSpace(result) ? null : result.Trim();
            return dropMiddleNames && result != null ? result.Split(' ')[0] : result;
        }

        public static string GetLastName(string fullName)
        {
            if (String.IsNullOrEmpty(fullName)) return null;
            string result;
            if (fullName.Contains(',')) result = fullName.Split(',')[0];
            else result = fullName.Split(' ').Last();
            return String.IsNullOrWhiteSpace(result) ? null : result.Trim();
        }

        public static string AsYesOrNo(this bool x) => x ? "Yes" : "No";

        public static string AsJS(this bool x) => x ? "true" : "false";

        public static string AsTrueFalse(this bool? x) => x == null ? null : x.Value ? "TRUE" : "FALSE";

        public static string GetStringField(this CsvHelper.IReaderRow row, string name)
        {
            var value = row.GetField(name);
            return String.IsNullOrEmpty(value) ? null : value;
        }

        /// <summary>
        /// CSV reader defaults: header row, trimmed fields, case-insensitive header matching.
        /// </summary>
        public static CsvConfiguration CsvConfiguration => new(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = true,
            TrimOptions = TrimOptions.Trim,
            PrepareHeaderForMatch = args => args.Header.ToLower()
        };

        /// <summary>
        /// <see cref="CsvConfiguration"/> that also tolerates missing columns and skips blank rows, for importing user-supplied files.
        /// </summary>
        public static CsvConfiguration CsvConfiguration_Ingest => new(CultureInfo.InvariantCulture)
        {
            HasHeaderRecord = true,
            TrimOptions = TrimOptions.Trim,
            PrepareHeaderForMatch = args => args.Header.ToLower(),
            MissingFieldFound = null,
            IgnoreBlankLines = true,
            ShouldSkipRecord = args => args.Row.Parser.Record.All(f => String.IsNullOrWhiteSpace(f))
        };

        public static void ForEach<T>(this IEnumerable<T> source, Action<T> action)
        {
            if (source == null) throw new ArgumentNullException("source");
            if (action == null) throw new ArgumentNullException("action");
            foreach (T element in source)
            {
                action(element);
            }
        }

        /// <summary>
        /// True when <paramref name="s"/> contains any of <paramref name="words"/> as a whole word (case insensitive). Words are matched literally.
        /// </summary>
        public static bool ContainsWords(this string s, params string[] words)
        {
            var pattern = WordsPattern(words);
            if (String.IsNullOrEmpty(s) || pattern == null) return false;
            return Regex.IsMatch(s, $@"(?<!\w)({pattern})(?!\w)", RegexOptions.IgnoreCase);
        }

        /// <summary>
        /// True when <paramref name="s"/> ends with any of <paramref name="words"/> as a whole word (case insensitive). Words are matched literally.
        /// </summary>
        public static bool EndsWithWords(this string s, params string[] words)
        {
            var pattern = WordsPattern(words);
            if (String.IsNullOrEmpty(s) || pattern == null) return false;
            return Regex.IsMatch(s, $@"(?<!\w)({pattern})$", RegexOptions.IgnoreCase);
        }

        /// <summary>
        /// Escaped alternation of the words. Matched with (?&lt;!\w) and (?!\w) rather than \b, so a word that starts
        /// or ends with punctuation (e.g. "Ltd." or "C++") still matches.
        /// </summary>
        private static string WordsPattern(string[] words)
        {
            var escaped = words?.Where(w => !String.IsNullOrEmpty(w)).Select(Regex.Escape).ToList();
            return escaped == null || escaped.Count == 0 ? null : String.Join("|", escaped);
        }

        public static bool Between(this double d, double min, double max)
        {
            return d > min && d < max;
        }

        /// <summary>
        /// Returns the first valid email address among <paramref name="emails"/>. When a value is not a valid address on its own,
        /// its first part before ; , + or ( is tried. Null and empty values are skipped.
        /// </summary>
        public static string ValidEmail(params string[] emails)
        {
            if (emails == null) return null;

            var separators = new[] { ';', ',', '+', '(' };
            foreach (var email in emails)
            {
                if (String.IsNullOrWhiteSpace(email)) continue;
                if (email.IsValidEmailAddress()) return email;

                foreach (var separator in separators)
                {
                    var firstSplit = email.Split(separator)[0].Trim();
                    if (firstSplit.IsValidEmailAddress()) return firstSplit;
                }
            }

            return null;
        }

        public static string EmailDomain(string email) => String.IsNullOrEmpty(email) ? null : email.Substring(email.IndexOf('@') + 1).ToLowerInvariant();

        /// <summary>
        /// Appends <paramref name="additionalEmails"/> to <paramref name="email"/> as a ; separated recipient list, skipping empty values.
        /// </summary>
        public static string AdditionalRecipient(string email, params string[] additionalEmails)
        {
            foreach (var additionalEmail in additionalEmails)
            {
                if (String.IsNullOrEmpty(additionalEmail)) continue;
                if (email == null) email = additionalEmail;
                else email = String.Join(';', email, additionalEmail);
            }
            return email;
        }

        private static readonly HttpClient _downloadClient = new HttpClient();

        /// <summary>
        /// Downloads <paramref name="url"/>. Returns null when the request fails.
        /// </summary>
        public static async Task<Stream> DownloadFile(string url)
        {
            try
            {
                var response = await _downloadClient.GetAsync(url);
                response.EnsureSuccessStatusCode();
                return await response.Content.ReadAsStreamAsync();
            }
            catch
            {
                return null;
            }
        }

        /// <summary>
        /// <see cref="DownloadFile"/> with the result cached by url for <paramref name="duration"/> (absolute, not sliding) - defaults to 2 hours.
        /// Returns a fresh stream. Failed downloads are not cached.
        /// </summary>
        public static async Task<Stream> DownloadFileCached(IAppCache cache, string url, TimeSpan duration = default)
        {
            if (duration == default) duration = TimeSpan.FromHours(2);
            var key = $"{nameof(DownloadFile)}_{url}";
            var bytes = await cache.GetOrAddAsync(key, async () =>
            {
                using var stream = await DownloadFile(url);
                if (stream == null) return null;

                using var memoryStream = new MemoryStream();
                await stream.CopyToAsync(memoryStream);
                return memoryStream.ToArray();
            }, new MemoryCacheEntryOptions { AbsoluteExpirationRelativeToNow = duration });

            if (bytes == null)
            {
                cache.Remove(key);
                return null;
            }

            return new MemoryStream(bytes);
        }

        /// <summary>
        /// Tries to parse a currency-formatted string (e.g. "$ 89.17").
        /// Behaves like decimal.TryParse by returning a boolean indicating success.
        /// </summary>
        /// <param name="text">Input text to parse.</param>
        /// <param name="value">Parsed decimal value if successful; otherwise 0.</param>
        /// <param name="culture">Culture information to use for parsing. Defaults to <see cref="Constants.DefaultCulture"/>.</param>
        /// <returns>True if parsing succeeds; otherwise false.</returns>
        public static bool TryParseCurrency(string text, out decimal value, CultureInfo culture = null)
        {
            value = 0m;
            if (string.IsNullOrWhiteSpace(text)) return false;

            // Normalize whitespace
            text = text.Trim();

            culture ??= Constants.DefaultCulture;

            // Common number styles to accept currency symbols, group separators, decimal separators, parentheses for negatives, etc.
            var styles = NumberStyles.AllowLeadingWhite
                        | NumberStyles.AllowTrailingWhite
                        | NumberStyles.AllowLeadingSign
                        | NumberStyles.AllowTrailingSign
                        | NumberStyles.AllowParentheses
                        | NumberStyles.AllowDecimalPoint
                        | NumberStyles.AllowThousands
                        | NumberStyles.AllowCurrencySymbol;

            var cleaned = new string(text.Where(c => char.IsDigit(c) || c is ',' or '.' or '-' or '(' or ')').ToArray());

            return decimal.TryParse(cleaned, styles, culture, out value);
        }

        /// <summary>
        /// Returns the first (lower case) GUID found in <paramref name="text"/>, or null.
        /// </summary>
        public static Guid? ExtractGuid(string text)
        {
            if (String.IsNullOrEmpty(text)) return null;
            var regex = new Regex("[0-9a-f]{8}-[0-9a-f]{4}-[1-5][0-9a-f]{3}-[89ab][0-9a-f]{3}-[0-9a-f]{12}");
            var guidString = regex.Match(text).Value;
            return String.IsNullOrEmpty(guidString) ? null : Guid.Parse(guidString);
        }

        public static byte[] LoadEmbeddedResource(Type assemblyType, string resourceName)
        {
            var assembly = assemblyType.Assembly;

            using var resourceStream = assembly.GetManifestResourceStream(resourceName);
            if (resourceStream == null) throw new FileNotFoundException($"Resource '{resourceName}' not found in assembly '{assembly.FullName}'.");

            return resourceStream.ReadToByteArray();
        }

        /// <summary>
        /// Truncates a string to fit within the specified pixel width using the given font.
        /// </summary>
        public static string TruncateToPixelWidth(this string text, float maxWidth, Font font, string ellipsis = "...")
        {
            if (string.IsNullOrEmpty(text)) return text;
            if (maxWidth <= 0) return string.Empty;
            if (font == null) throw new ArgumentNullException(nameof(font));

            var options = new TextOptions(font);

            float Measure(string value) => TextMeasurer.MeasureSize(value, options).Width;

            var ellipsisWidth = Measure(ellipsis);
            if (ellipsisWidth > maxWidth) return string.Empty;

            if (Measure(text) <= maxWidth) return text;

            var low = 0;
            var high = text.Length;

            while (low < high)
            {
                var mid = (low + high + 1) / 2;
                var candidateWidth = Measure(text[..mid]) + ellipsisWidth;

                if (candidateWidth <= maxWidth)
                {
                    low = mid;
                }
                else
                {
                    high = mid - 1;
                }
            }

            return low == 0 ? ellipsis : $"{text[..low]}{ellipsis}";
        }

        public static string GetHttpHeaderValue(HttpRequest request, string headerName)
        {
            var value = request.Headers[headerName].FirstOrDefault();
            value ??= request.Headers[headerName.ToLower()].FirstOrDefault();
            return value;
        }
    }
}
