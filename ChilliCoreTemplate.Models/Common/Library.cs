using ChilliSource.Cloud.Core;
using ChilliSource.Cloud.Core.Phone;
using ChilliSource.Cloud.Web.MVC;
using ChilliSource.Core.Extensions;
using CsvHelper.Configuration;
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
