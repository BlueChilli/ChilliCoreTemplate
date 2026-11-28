using ChilliSource.Cloud.Core;
using Stripe;
using Stripe.Reporting;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Service;

/// <summary>Stripe Reporting: report types, report runs and their result files (e.g. the itemised balance or fees reports)</summary>
public partial class StripeService
{
    public virtual async Task<ServiceResult<ReportType>> ReportType_GetAsync(string reportTypeId)
    {
        try
        {
            var service = new ReportTypeService(_client);
            var result = await service.GetAsync(reportTypeId);
            return ServiceResult<ReportType>.AsSuccess(result);
        }
        catch (Exception ex)
        {
            return HandleStripeException<ReportType>(ex);
        }
    }

    /// <summary>The report runs created since <paramref name="createdSince"/>, newest first (up to 100).</summary>
    public virtual async Task<ServiceResult<List<ReportRun>>> ReportRun_ListAsync(DateTime createdSince)
    {
        try
        {
            var service = new ReportRunService(_client);
            var result = await service.ListAsync(new ReportRunListOptions
            {
                Created = new DateRangeOptions { GreaterThanOrEqual = createdSince },
                Limit = 100
            });
            return ServiceResult<List<ReportRun>>.AsSuccess(result.Data.ToList());
        }
        catch (Exception ex)
        {
            return HandleStripeException<List<ReportRun>>(ex);
        }
    }

    public virtual async Task<ServiceResult<ReportRun>> ReportRun_CreateAsync(ReportRunCreateOptions options)
    {
        try
        {
            var service = new ReportRunService(_client);
            var result = await service.CreateAsync(options);
            return ServiceResult<ReportRun>.AsSuccess(result);
        }
        catch (Exception ex)
        {
            return HandleStripeException<ReportRun>(ex);
        }
    }

    private static readonly HttpClient _fileHttpClient = new();

    /// <summary>
    /// Downloads a report run's result file (its <c>url</c> on files.stripe.com), which needs the secret key.
    /// Stripe.net has no call for a file's contents. Only Stripe's files host is accepted, so the key can't be sent elsewhere.
    /// </summary>
    public virtual async Task<ServiceResult<string>> ReportFile_DownloadAsync(string url)
    {
        try
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps || !String.Equals(uri.Host, new Uri(StripeClient.DefaultFilesBase).Host, StringComparison.OrdinalIgnoreCase))
            {
                return ServiceResult<string>.AsError(error: $"Not a Stripe file url: {url}");
            }

            using var request = new HttpRequestMessage(HttpMethod.Get, url);
            request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _config.StripeSettings.SecretApiKey);
            using var response = await _fileHttpClient.SendAsync(request);
            if (!response.IsSuccessStatusCode)
            {
                return ServiceResult<string>.AsError(error: $"Stripe file download failed: {(int)response.StatusCode} {response.ReasonPhrase}");
            }
            return ServiceResult<string>.AsSuccess(await response.Content.ReadAsStringAsync());
        }
        catch (Exception ex)
        {
            return HandleStripeException<string>(ex);
        }
    }
}
