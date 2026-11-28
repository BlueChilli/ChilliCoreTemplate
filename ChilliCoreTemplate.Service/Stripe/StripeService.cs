using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Models.Stripe;
using ChilliSource.Cloud.Core;
using Microsoft.Extensions.Caching.Memory;
using Stripe;
using System;
using System.Collections.Generic;
using System.Text;

namespace ChilliCoreTemplate.Service;

public partial class StripeService : IService
{

    private readonly ProjectSettings _config;
    private readonly StripeClient _client;
    private readonly IMemoryCache _cache;

    internal const string TRANSACTIONID = "TransactionId";
    internal const string SYSTEM = "System";

    public StripeService(ProjectSettings config, IMemoryCache memoryCache)
    {
        _config = config;
        if (!String.IsNullOrEmpty(config.StripeSettings.SecretApiKey)) _client = new StripeClient(config.StripeSettings.SecretApiKey);
        _cache = memoryCache;
    }

    /// <summary>Tests: a client whose HTTP calls are faked</summary>
    protected internal StripeService(ProjectSettings config, IMemoryCache memoryCache, StripeClient client) : this(config, memoryCache)
    {
        _client = client;
    }

    private RequestOptions CreateRequestOptions(string accountId)
    {
        return accountId == null ? null : new RequestOptions { StripeAccount = accountId };
    }

    /// <summary>A failed call as a ServiceResult. For Stripe errors, Key is a <see cref="StripeFailureKey"/> (read it with StripeFailureKey.Parse).</summary>
    internal static ServiceResult<T> HandleStripeException<T>(Exception ex)
    {
        if (ex is StripeException stripeException)
        {
            return stripeException.CreateServiceResultError<T>();
        }
        ex.LogException();
        return ServiceResult<T>.AsError(ex.Message);
    }

    /// <summary>
    /// As <see cref="HandleStripeException{T}"/>, for payment intent calls. A declined payment intent names its failed charge without expanding
    /// it (Stripe.net 40+ has no PaymentIntent.Charges), so the charge is loaded into PaymentIntent.LatestCharge first, to read its outcome
    /// (e.g. a Radar block) and payment method details. Best effort: if it can't be loaded, the key just has fewer parts.
    /// </summary>
    private ServiceResult<T> HandlePaymentIntentException<T>(Exception ex)
    {
        if (ex is StripeException { StripeError: { Charge: not null, PaymentIntent: { LatestCharge: null } } error })
        {
            try
            {
                error.PaymentIntent.LatestCharge = new ChargeService(_client).Get(error.Charge);
            }
            catch (Exception loadEx)
            {
                if (loadEx is not StripeException) loadEx.LogException();
            }
        }
        return HandleStripeException<T>(ex);
    }

}
