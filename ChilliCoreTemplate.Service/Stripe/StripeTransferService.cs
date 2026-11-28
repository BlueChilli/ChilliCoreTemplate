using ChilliSource.Cloud.Core;
using Stripe;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Service
{
    public partial class StripeService
    {
        /// <param name="accountId">Transfer from this connected account (e.g. to the platform) instead of from the platform</param>
        public virtual ServiceResult<Transfer> Transfer_Create(TransferCreateOptions options, string accountId = null)
        {
            try
            {
                var service = new TransferService(_client);
                var response = service.Create(options, CreateRequestOptions(accountId));
                return ServiceResult<Transfer>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                if (!(ex is StripeException))
                {
                    ex.LogException();
                }
                return ServiceResult<Transfer>.AsError(ex.Message);
            }
        }

        public ServiceResult<Transfer> Transfer_Get(string transferId)
        {
            try
            {
                var service = new TransferService(_client);
                var response = service.Get(transferId);
                return ServiceResult<Transfer>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                if (!(ex is StripeException))
                {
                    ex.LogException();
                }
                return ServiceResult<Transfer>.AsError(ex.Message);
            }
        }

        public virtual ServiceResult<TransferReversal> Transfer_Reverse(string transferId, TransferReversalCreateOptions options)
        {
            try
            {
                var service = new TransferReversalService(_client);
                var response = service.Create(transferId, options);
                return ServiceResult<TransferReversal>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                if (!(ex is StripeException))
                {
                    ex.LogException();
                }
                return ServiceResult<TransferReversal>.AsError(ex.Message);
            }
        }

        /// <summary>
        /// Moves a connected account's whole available balance to another connected account. Stripe has no direct transfer between
        /// connected accounts, so each currency goes from the source to the platform, then from the platform to the destination.
        /// Nothing to move is a success.
        /// </summary>
        public async Task<ServiceResult> Transfer_BalanceBetweenConnectedAccountsAsync(string transferFrom, string transferTo)
        {
            var balanceRequest = await Balance_GetAsync(transferFrom);
            if (!balanceRequest.Success) return ServiceResult.CopyFrom(balanceRequest);

            var availableFunds = balanceRequest.Result.Available?.Where(b => b.Amount > 0).ToList();
            if (availableFunds == null || availableFunds.Count == 0) return ServiceResult.AsSuccess();

            var platformAccountRequest = await Account_GetPlatform();
            if (!platformAccountRequest.Success) return ServiceResult.CopyFrom(platformAccountRequest);
            var platformAccountId = platformAccountRequest.Result.Id;

            foreach (var fund in availableFunds)
            {
                var toPlatformRequest = Transfer_Create(new TransferCreateOptions
                {
                    Amount = fund.Amount,
                    Currency = fund.Currency,
                    Destination = platformAccountId
                }, transferFrom);
                if (!toPlatformRequest.Success) return ServiceResult.CopyFrom(toPlatformRequest);

                var toTargetRequest = Transfer_Create(new TransferCreateOptions
                {
                    Amount = fund.Amount,
                    Currency = fund.Currency,
                    Destination = transferTo
                });
                if (!toTargetRequest.Success) return ServiceResult.CopyFrom(toTargetRequest);
            }

            return ServiceResult.AsSuccess();
        }
    }
}
