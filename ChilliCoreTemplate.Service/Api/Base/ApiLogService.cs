using ChilliCoreTemplate.Data;
using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Models.Api;
using ChilliSource.Cloud.Core;
using ChilliSource.Cloud.Core.Distributed;
using ChilliSource.Cloud.Core.LinqMapper;
using ChilliSource.Core.Extensions;
using Microsoft.EntityFrameworkCore;
using Newtonsoft.Json;
using RestSharp;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Service.Api
{
    public class ApiLogService : Service<DataContext>
    {
        private readonly ProjectSettings _config;

        public ApiLogService(BackgroundTaskPrincipal user, DataContext context, ProjectSettings config) : base(user, context)
        {
            _config = config;
        }

        public async Task SaveAsync(ApiLogEntry model)
        {
            Context.ApiLogEntries.Add(model);
            await Context.SaveChangesAsync();
        }

        public async Task Clean(ITaskExecutionInfo executionInfo)
        {
            if (executionInfo != null)
            {
                executionInfo.SendAliveSignal();
                if (executionInfo.IsCancellationRequested)
                    return;
            }

            await Context.ApiLogEntries.Where(x => x.RequestTimestamp < DateTime.UtcNow.AddDays(-14)).Take(1000).ExecuteDeleteAsync();
        }

        internal async Task SaveAsync(IRestClient client, RestResponse response)
        {
            if (!_config.ApiSettings.LogApiCalls) return;

            var headersIn = response.Request.Parameters.Where(x => x.Type == ParameterType.HttpHeader).ToDictionary(k => k.Name, k => k.Value.ToString());
            foreach (var header in client.DefaultParameters.Where(x => x.Type == ParameterType.HttpHeader))
            {
                headersIn.Add(header.Name, header.Value.ToString());
            }

            var headersOut = new Dictionary<string, List<string>>();
            if (response.Headers != null)
            {
                var keys = response.Headers.Select(x => x.Name).Distinct().ToList();
                foreach (var key in keys)
                {
                    headersOut[key] = response.Headers.Where(x => x.Name == key).Select(x => x.Value.ToString()).ToList();
                }
            }

            var contentType = response.Request.Parameters.Where(x => x.Name == "Content-Type").Select(x => x.Value.ToString()).FirstOrDefault();
            var body = response.Request.Parameters.Where(x => x.Type == ParameterType.RequestBody).FirstOrDefault();

            var model = new ApiLogEntry
            {
                User = User?.Identity?.Name,
                Machine = Environment.MachineName,
                RequestIpAddress = "127.0.0.1",
                RequestContentType = contentType ?? body?.ContentType?.ToString(),
                RequestContentBody = body?.Value.ToJson(),
                RequestUri = client.BuildUri(response.Request).ToString(),
                RequestMethod = response.Request.Method.ToString(),
                RequestHeaders = JsonConvert.SerializeObject(headersIn, Formatting.None),
                RequestTimestamp = DateTime.UtcNow,
                ResponseContentType = response.ContentType,
                ResponseContentBody = response.Content,
                ResponseStatusCode = (int)response.StatusCode,
                ResponseHeaders = JsonConvert.SerializeObject(headersOut, Formatting.None),
                ResponseSize = response.ContentLength,
                ResponseTimestamp = DateTime.UtcNow
            };
            ApplyTimings(model, response);
            await SaveAsync(model);
        }

        internal async Task SaveSummaryAsync(IRestClient client, RestResponse response)
        {
            if (!_config.ApiSettings.LogApiCalls) return;

            var headersIn = response.Request.Parameters.Where(x => x.Type == ParameterType.HttpHeader).ToDictionary(k => k.Name, k => k.Value.ToString());

            var contentType = response.Request.Parameters.Where(x => x.Name == "Content-Type").Select(x => x.Value.ToString()).FirstOrDefault();
            var body = response.Request.Parameters.Where(x => x.Type == ParameterType.RequestBody).FirstOrDefault();
            if (contentType == null && body != null) contentType = body.ContentType;

            var model = new ApiLogEntry
            {
                User = User?.Identity?.Name,
                Machine = Environment.MachineName,
                RequestIpAddress = "127.0.0.1",
                RequestContentType = contentType,
                RequestUri = client.BuildUri(response.Request).ToString(),
                RequestMethod = response.Request.Method.ToString(),
                RequestTimestamp = DateTime.UtcNow,
                ResponseContentType = response.ContentType,
                ResponseStatusCode = (int)response.StatusCode,
                ResponseSize = response.ContentLength,
                ResponseTimestamp = DateTime.UtcNow
            };
            ApplyTimings(model, response);
            await SaveAsync(model);
        }

        /// <summary>
        /// Uses the real request/response times when the client has a <see cref="TimingInterceptor"/>.
        /// </summary>
        private static void ApplyTimings(ApiLogEntry model, RestResponse response)
        {
            var parameters = response.Request?.Parameters;
            if (parameters.TryGetTimestamp(TimingInterceptor.RequestTimestampKey, out var requestTimestamp))
                model.RequestTimestamp = requestTimestamp;

            if (parameters.TryGetTimestamp(TimingInterceptor.ResponseTimestampKey, out var responseTimestamp))
                model.ResponseTimestamp = responseTimestamp;
        }
    }

}
