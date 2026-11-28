using ChilliSource.Cloud.Core;
using Stripe;
using System;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Service;

public partial class StripeService
{
    /// <summary>The platform's balance, or a connected account's when accountId is supplied</summary>
    public virtual async Task<ServiceResult<Balance>> Balance_GetAsync(string accountId = null)
    {
        try
        {
            var service = new BalanceService(_client);
            var result = await service.GetAsync(CreateRequestOptions(accountId));
            return ServiceResult<Balance>.AsSuccess(result);
        }
        catch (Exception ex)
        {
            if (ex is not StripeException)
            {
                ex.LogException();
            }
            return ServiceResult<Balance>.AsError(ex.Message);
        }
    }
}
