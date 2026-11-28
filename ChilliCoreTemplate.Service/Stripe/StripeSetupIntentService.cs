using ChilliSource.Cloud.Core;
using Stripe;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Service
{
    public partial class StripeService
    {
        public ServiceResult<SetupIntent> SetupIntent_GetOrCreate(string customerId)
        {
            try
            {
                var service = new SetupIntentService(_client);

                var intents = service.List(new SetupIntentListOptions { Customer = customerId, Created = new DateRangeOptions { GreaterThan = DateTime.UtcNow.AddMinutes(-60) } });
                var intent = intents.Where(x => x.Status == "requires_payment_method").FirstOrDefault();

                if (intent != null) return ServiceResult<SetupIntent>.AsSuccess(intent);

                return SetupIntent_Create(new SetupIntentCreateOptions { Customer = customerId });
            }
            catch (Exception ex)
            {
                if (!(ex is StripeException))
                {
                    ex.LogException();
                }
                return ServiceResult<SetupIntent>.AsError(ex.Message);
            }
        }

        /// <summary>
        /// The customer's open setup intent (awaiting a payment method) for the given payment method types, e.g. [StripeConstants.DirectDebit],
        /// or a new one with those types and metadata. With no types, any open intent is reused and Stripe chooses the types.
        /// </summary>
        public async Task<ServiceResult<SetupIntent>> SetupIntent_GetOrCreateAsync(string customerId, List<string> paymentMethodTypes = null, Dictionary<string, string> metadata = null)
        {
            var existingIntentsRequest = await SetupIntent_ListAsync(new SetupIntentListOptions { Customer = customerId, Limit = 5 });
            if (!existingIntentsRequest.Success) return ServiceResult<SetupIntent>.CopyFrom(existingIntentsRequest);

            var openIntent = existingIntentsRequest.Result.FirstOrDefault(intent =>
                intent.Status == "requires_payment_method" &&
                (paymentMethodTypes == null || paymentMethodTypes.All(type => intent.PaymentMethodTypes.Contains(type))));
            if (openIntent != null) return ServiceResult<SetupIntent>.AsSuccess(openIntent);

            return await SetupIntent_CreateAsync(new SetupIntentCreateOptions
            {
                Customer = customerId,
                PaymentMethodTypes = paymentMethodTypes,
                Metadata = metadata
            });
        }

        public async Task<ServiceResult<List<SetupIntent>>> SetupIntent_ListAsync(SetupIntentListOptions options)
        {
            try
            {
                var service = new SetupIntentService(_client);
                var response = await service.ListAsync(options);
                return ServiceResult<List<SetupIntent>>.AsSuccess(response.Data);
            }
            catch (Exception ex)
            {
                if (ex is not StripeException)
                {
                    ex.LogException();
                }
                return ServiceResult<List<SetupIntent>>.AsError(ex.Message);
            }
        }

        public ServiceResult<SetupIntent> SetupIntent_Create(SetupIntentCreateOptions options)
        {
            try
            {
                var service = new SetupIntentService(_client);
                var response = service.Create(options);
                return ServiceResult<SetupIntent>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                if (!(ex is StripeException))
                {
                    ex.LogException();
                }
                return ServiceResult<SetupIntent>.AsError(ex.Message);
            }
        }

        public async Task<ServiceResult<SetupIntent>> SetupIntent_CreateAsync(SetupIntentCreateOptions options)
        {
            try
            {
                var service = new SetupIntentService(_client);
                var response = await service.CreateAsync(options);
                return ServiceResult<SetupIntent>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                if (ex is not StripeException)
                {
                    ex.LogException();
                }
                return ServiceResult<SetupIntent>.AsError(ex.Message);
            }
        }

        public ServiceResult<SetupIntent> SetupIntent_Get(string id)
        {
            try
            {
                var service = new SetupIntentService(_client);
                var response = service.Get(id, new SetupIntentGetOptions { Expand = new List<string> { "payment_method" } });
                return ServiceResult<SetupIntent>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                if (!(ex is StripeException))
                {
                    ex.LogException();
                }
                return ServiceResult<SetupIntent>.AsError(ex.Message);
            }
        }

        public async Task<ServiceResult<SetupIntent>> SetupIntent_GetAsync(string id)
        {
            try
            {
                var service = new SetupIntentService(_client);
                var response = await service.GetAsync(id, new SetupIntentGetOptions { Expand = ["payment_method"] });
                return ServiceResult<SetupIntent>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                if (ex is not StripeException)
                {
                    ex.LogException();
                }
                return ServiceResult<SetupIntent>.AsError(ex.Message);
            }
        }

        public ServiceResult<SetupIntent> SetupIntent_Update(string id, SetupIntentUpdateOptions options)
        {
            try
            {
                var service = new SetupIntentService(_client);
                var response = service.Update(id, options);
                return ServiceResult<SetupIntent>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                if (!(ex is StripeException))
                {
                    ex.LogException();
                }
                return ServiceResult<SetupIntent>.AsError(ex.Message);
            }
        }
    }
}
