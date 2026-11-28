using RestSharp;
using RestSharp.Interceptors;
using System;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Service;

public static class RestSharpExtensions
{
    public static bool TryGetValue(this RequestParameters parameters, string key, out string value)
    {
        value = null;
        if (parameters == null) return false;
        var parameter = parameters.FirstOrDefault(x => x.Name != null && x.Name.Equals(key, StringComparison.OrdinalIgnoreCase));
        if (parameter == null) return false;
        value = parameter.Value?.ToString();
        return true;
    }

    /// <summary>
    /// Reads a timestamp stamped by <see cref="TimingInterceptor"/>, as UTC.
    /// </summary>
    public static bool TryGetTimestamp(this RequestParameters parameters, string key, out DateTime value)
    {
        value = default;
        return parameters.TryGetValue(key, out var text)
            && DateTime.TryParse(text, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out value);
    }
}

/// <summary>
/// Stamps the request and response times on the request, so ApiLogService can log the real call timings.
/// Add it to RestClientOptions.Interceptors.
/// </summary>
public class TimingInterceptor : Interceptor
{
    public const string RequestTimestampKey = "x-RequestTimestamp";
    public const string ResponseTimestampKey = "x-ResponseTimestamp";

    public override ValueTask BeforeRequest(RestRequest request, CancellationToken cancellationToken)
    {
        request.AddOrUpdateHeader(RequestTimestampKey, DateTime.UtcNow.ToString("o"));
        return base.BeforeRequest(request, cancellationToken);
    }

    public override ValueTask AfterRequest(RestResponse response, CancellationToken cancellationToken)
    {
        response.Request.AddOrUpdateHeader(ResponseTimestampKey, DateTime.UtcNow.ToString("o"));
        return base.AfterRequest(response, cancellationToken);
    }
}
