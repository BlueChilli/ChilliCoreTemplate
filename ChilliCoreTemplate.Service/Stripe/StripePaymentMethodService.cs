using ChilliCoreTemplate.Models.Stripe;
using ChilliSource.Cloud.Core;
using Stripe;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.CompilerServices;
using System.Text;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Service;

public partial class StripeService
{
    /// <summary>All the customer's payment methods, of every type (up to 100)</summary>
    public virtual ServiceResult<List<PaymentMethod>> PaymentMethod_List(string customerId)
    {
        try
        {
            var service = new Stripe.PaymentMethodService(_client);
            var response = service.List(new PaymentMethodListOptions { Customer = customerId, Limit = 100 });
            return ServiceResult<List<PaymentMethod>>.AsSuccess(response.ToList());
        }
        catch (Exception ex)
        {
            if (!(ex is StripeException))
            {
                ex.LogException();
            }
            return ServiceResult<List<PaymentMethod>>.AsError(ex.Message);
        }
    }

    public virtual ServiceResult<PaymentMethod> PaymentMethod_Get(string id)
    {
        try
        {
            var service = new Stripe.PaymentMethodService(_client);
            var response = service.Get(id);
            return ServiceResult<PaymentMethod>.AsSuccess(response);
        }
        catch (Exception ex)
        {
            if (!(ex is StripeException))
            {
                ex.LogException();
            }
            return ServiceResult<PaymentMethod>.AsError(ex.Message);
        }
    }

    public ServiceResult<PaymentMethod>PaymentMethod_Delete(string id)
    {
        try
        {
            var service = new Stripe.PaymentMethodService(_client);
            var response = service.Detach(id);
            return ServiceResult<PaymentMethod>.AsSuccess(response);
        }
        catch (Exception ex)
        {
            if (!(ex is StripeException))
            {
                ex.LogException();
            }
            return ServiceResult<PaymentMethod>.AsError(ex.Message);
        }
    }

    public async Task<ServiceResult<PaymentMethod>> PaymentMethod_DeleteAsync(string id)
    {
        try
        {
            var service = new Stripe.PaymentMethodService(_client);
            var response = await service.DetachAsync(id);
            return ServiceResult<PaymentMethod>.AsSuccess(response);
        }
        catch (Exception ex)
        {
            if (ex is not StripeException)
            {
                ex.LogException();
            }
            return ServiceResult<PaymentMethod>.AsError(ex.Message);
        }
    }

    /// <summary>
    /// Flag the payment method so it isn't charged again automatically: metadata DoNotRetry = the reason (usually a
    /// <see cref="StripeFailureKey"/>), DoNotRetryOn = when. Every other copy of the same card or bank account (same fingerprint)
    /// on the customer is flagged too. Read it back with <see cref="StripeExtensions.IsDoNotRetry"/>. Already flagged: left as is.
    /// </summary>
    public virtual async Task<ServiceResult<PaymentMethod>> PaymentMethod_SetDoNotRetry(string id, string reason)
    {
        try
        {
            var service = new Stripe.PaymentMethodService(_client);
            var now = DateTime.UtcNow;

            var existing = await service.GetAsync(id);
            if (existing.IsDoNotRetry())
            {
                return ServiceResult<PaymentMethod>.AsSuccess(existing);
            }

            var response = await PaymentMethod_SetDoNotRetry(service, id, reason, now);

            if (response.CustomerId != null)
            {
                var allPaymentMethodRequest = PaymentMethod_List(response.CustomerId);
                if (allPaymentMethodRequest.Success)
                {
                    var otherPaymentMethods = allPaymentMethodRequest.Result.Where(x => x.Id != response.Id && x.FingerprintMatch(response));
                    foreach (var other in otherPaymentMethods)
                    {
                        await PaymentMethod_SetDoNotRetry(service, other.Id, reason, now);
                    }
                }
            }

            return ServiceResult<PaymentMethod>.AsSuccess(response);
        }
        catch (Exception ex)
        {
            return HandleStripeException<PaymentMethod>(ex);
        }
    }

    private static async Task<PaymentMethod> PaymentMethod_SetDoNotRetry(Stripe.PaymentMethodService service, string id, string reason, DateTime asOf)
    {
        return await service.UpdateAsync(id, new PaymentMethodUpdateOptions
        {
            Metadata = new Dictionary<string, string>
            {
                { StripeConstants.DONOTRETRY, reason },
                { StripeConstants.DONOTRETRYON, asOf.ToString("o") }
            }
        });
    }

    /// <summary>
    /// For the mandate.updated webhook: when a BECS mandate goes inactive (account closed, authority cancelled), its payment method
    /// can't be debited again, so it is flagged with <see cref="PaymentMethod_SetDoNotRetry"/>.
    /// </summary>
    public async Task<ServiceResult> PaymentMethod_MandateUpdated(Mandate mandate)
    {
        if (mandate.Status != "inactive" || mandate.PaymentMethodId == null) return ServiceResult.AsSuccess();

        var paymentMethodRequest = PaymentMethod_Get(mandate.PaymentMethodId);
        if (!paymentMethodRequest.Success) return ServiceResult.CopyFrom(paymentMethodRequest);

        var paymentMethod = paymentMethodRequest.Result;
        if (paymentMethod == null || paymentMethod.CustomerId == null || paymentMethod.IsDoNotRetry()) return ServiceResult.AsSuccess();

        var flagRequest = await PaymentMethod_SetDoNotRetry(paymentMethod.Id, StripeFailureKey.FromMandate(mandate).ToString());
        return ServiceResult.CopyFrom(flagRequest);
    }

}
