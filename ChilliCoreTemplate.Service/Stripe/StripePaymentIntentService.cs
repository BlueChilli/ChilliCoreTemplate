using ChilliSource.Cloud.Core;
using Stripe;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Service
{
    public partial class StripeService
    {

        public virtual ServiceResult<PaymentIntent> PaymentIntent_Create(PaymentIntentCreateOptions options)
        {
            try
            {
                var service = new PaymentIntentService(_client);
                var response = service.Create(options);
                return ServiceResult<PaymentIntent>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                return HandlePaymentIntentException<PaymentIntent>(ex);
            }
        }

        public virtual ServiceResult<PaymentIntent> PaymentIntent_Update(string id, PaymentIntentUpdateOptions options)
        {
            try
            {
                var service = new PaymentIntentService(_client);
                var response = service.Update(id, options);
                return ServiceResult<PaymentIntent>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                return HandlePaymentIntentException<PaymentIntent>(ex);
            }
        }

        public virtual ServiceResult<PaymentIntent> PaymentIntent_Get(string id)
        {
            try
            {
                var service = new PaymentIntentService(_client);
                var response = service.Get(id, new PaymentIntentGetOptions { Expand = new List<string> { "payment_method" } });
                return ServiceResult<PaymentIntent>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                return HandleStripeException<PaymentIntent>(ex);
            }
        }

        /// <summary>A customer's payment intents (newest first, up to 100), optionally only those with the given status (e.g. succeeded)</summary>
        public ServiceResult<StripeSearchResult<PaymentIntent>> PaymentIntent_Search(string customerId, string status = null)
        {
            try
            {
                var query = $"customer:\"{customerId}\"";
                if (!String.IsNullOrEmpty(status)) query += $" AND status:\"{status}\"";

                var service = new PaymentIntentService(_client);
                var response = service.Search(new PaymentIntentSearchOptions { Query = query, Limit = 100, Expand = new List<string> { "data.payment_method" } });
                return ServiceResult<StripeSearchResult<PaymentIntent>>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                return HandleStripeException<StripeSearchResult<PaymentIntent>>(ex);
            }
        }

        /// <summary>Confirms the payment intent off-session (customer not present) with the given saved payment method</summary>
        public virtual async Task<ServiceResult<PaymentIntent>> PaymentIntent_Confirm(string id, string paymentMethodId)
        {
            try
            {
                var service = new PaymentIntentService(_client);
                var response = await service.ConfirmAsync(id, new() { PaymentMethod = paymentMethodId, OffSession = true, SetupFutureUsage = "" }); //SetupFutureUsage must be cleared to work with off-session confirm, otherwise Stripe refuses it with a 400 error
                return ServiceResult<PaymentIntent>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                return HandlePaymentIntentException<PaymentIntent>(ex);
            }
        }
    }
}
