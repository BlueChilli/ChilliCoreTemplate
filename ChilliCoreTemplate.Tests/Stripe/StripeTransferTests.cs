using ChilliCoreTemplate.Service;
using ChilliCoreTemplate.Tests.Mocks;
using ChilliSource.Cloud.Core;
using Microsoft.Extensions.Caching.Memory;
using Moq;
using Stripe;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace ChilliCoreTemplate.Tests.StripeTests;

public class StripeTransferTests
{
    /// <summary>Each available currency goes from the source to the platform, then the same amount from the platform to the destination</summary>
    [Fact]
    public async Task Transfer_BalanceBetweenConnectedAccounts_MovesEachCurrencyViaPlatform()
    {
        var stripe = MockStripeService.Create(FakeStripeHandler.CreateConfig(), new MemoryCache(new MemoryCacheOptions()));
        stripe.CallBase = true;
        stripe.Setup(s => s.Balance_GetAsync("acct_from")).ReturnsAsync(ServiceResult<Balance>.AsSuccess(new Balance
        {
            Available = [new BalanceAmount { Amount = 1500, Currency = "aud" }, new BalanceAmount { Amount = 0, Currency = "usd" }, new BalanceAmount { Amount = 200, Currency = "nzd" }]
        }));
        stripe.Setup(s => s.Account_GetPlatform()).ReturnsAsync(ServiceResult<Account>.AsSuccess(new Account { Id = "acct_platform" }));
        var transfers = new List<(long? Amount, string Currency, string Destination, string From)>();
        stripe.Setup(s => s.Transfer_Create(It.IsAny<TransferCreateOptions>(), It.IsAny<string>()))
            .Returns((TransferCreateOptions options, string accountId) =>
            {
                transfers.Add((options.Amount, options.Currency, options.Destination, accountId));
                return ServiceResult<Transfer>.AsSuccess(new Transfer());
            });

        var result = await stripe.Object.Transfer_BalanceBetweenConnectedAccountsAsync("acct_from", "acct_to");

        Assert.True(result.Success, result.Error);
        Assert.Equal(
            [(1500L, "aud", "acct_platform", "acct_from"), (1500L, "aud", "acct_to", null), (200L, "nzd", "acct_platform", "acct_from"), (200L, "nzd", "acct_to", null)],
            transfers.Select(x => (x.Amount.Value, x.Currency, x.Destination, x.From)));
    }

    [Fact]
    public async Task Transfer_BalanceBetweenConnectedAccounts_NothingAvailable_NoTransfers()
    {
        var stripe = MockStripeService.Create(FakeStripeHandler.CreateConfig(), new MemoryCache(new MemoryCacheOptions()));
        stripe.CallBase = true;
        stripe.Setup(s => s.Balance_GetAsync("acct_from")).ReturnsAsync(ServiceResult<Balance>.AsSuccess(new Balance { Available = [new BalanceAmount { Amount = 0, Currency = "aud" }] }));

        var result = await stripe.Object.Transfer_BalanceBetweenConnectedAccountsAsync("acct_from", "acct_to");

        Assert.True(result.Success, result.Error);
        stripe.Verify(s => s.Transfer_Create(It.IsAny<TransferCreateOptions>(), It.IsAny<string>()), Times.Never);
    }

    /// <summary>The mock's payment methods come from the MockData fixtures</summary>
    [Fact]
    public void MockStripeService_LoadsPaymentMethodFixtures()
    {
        var stripe = MockStripeService.Create(FakeStripeHandler.CreateConfig(), new MemoryCache(new MemoryCacheOptions())).Object;

        Assert.Equal(6, stripe.PaymentMethod_List("cus_5").Result.Count);
        Assert.Equal("au_becs_debit", stripe.PaymentMethod_Get("pm_becs1").Result.Type);
    }
}
