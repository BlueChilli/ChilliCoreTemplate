using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Service;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Configuration;
using Newtonsoft.Json.Linq;
using Stripe;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Tests.StripeTests;

/// <summary>
/// Stands in for the Stripe API under a real StripeClient (see the StripeService test constructor). Records every request and answers:
/// a canned response from <see cref="Responses"/> ("METHOD /v1/path"); otherwise a payment method get or update as Stripe does
/// (the whole payment method from <see cref="PaymentMethods"/>, or a bare one, carrying any metadata sent); otherwise a 404.
/// </summary>
public class FakeStripeHandler : HttpMessageHandler
{
    public Dictionary<string, (HttpStatusCode Status, string Json)> Responses { get; } = [];
    public Dictionary<string, PaymentMethod> PaymentMethods { get; } = [];
    public List<(HttpMethod Method, string Path, Dictionary<string, string> Form)> Requests { get; } = [];

    public List<(string Path, Dictionary<string, string> Form)> Updates => Requests.Where(x => x.Method == HttpMethod.Post).Select(x => (x.Path, x.Form)).ToList();

    public static StripeService CreateStripeService(FakeStripeHandler handler)
    {
        return new StripeService(CreateConfig(), new MemoryCache(new MemoryCacheOptions()), CreateClient(handler));
    }

    public static ProjectSettings CreateConfig() => new(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>()).Build());

    public static StripeClient CreateClient(FakeStripeHandler handler) => new("sk_test_fake", httpClient: new SystemNetHttpClient(new HttpClient(handler), maxNetworkRetries: 0));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        var path = request.RequestUri.AbsolutePath;
        var body = request.Content == null ? "" : await request.Content.ReadAsStringAsync(cancellationToken);
        var form = body.Split('&', StringSplitOptions.RemoveEmptyEntries)
            .Select(x => x.Split('=', 2))
            .ToDictionary(x => Uri.UnescapeDataString(x[0]), x => Uri.UnescapeDataString(x.Length > 1 ? x[1].Replace('+', ' ') : ""));
        Requests.Add((request.Method, path, form));

        if (Responses.TryGetValue($"{request.Method} {path}", out var response))
        {
            return Json(response.Status, response.Json);
        }

        if (path.StartsWith("/v1/payment_methods/"))
        {
            var id = path.Split('/').Last();
            var paymentMethod = JObject.Parse(PaymentMethods.TryGetValue(id, out var known) ? known.ToJson() : $$$"""{"id":"{{{id}}}","object":"payment_method","type":"card"}""");
            var metadata = form.Where(x => x.Key.StartsWith("metadata[")).ToDictionary(x => x.Key[9..^1], x => x.Value);
            if (request.Method == HttpMethod.Post) paymentMethod["metadata"] = JObject.FromObject(metadata);
            return Json(HttpStatusCode.OK, paymentMethod.ToString());
        }

        return Json(HttpStatusCode.NotFound, """{"error":{"type":"invalid_request_error","code":"resource_missing","message":"No such resource"}}""");
    }

    private static HttpResponseMessage Json(HttpStatusCode status, string json) => new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };
}
