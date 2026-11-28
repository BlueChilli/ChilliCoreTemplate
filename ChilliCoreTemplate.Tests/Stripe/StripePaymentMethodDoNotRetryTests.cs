using ChilliCoreTemplate.Models.Stripe;
using ChilliCoreTemplate.Service;
using ChilliSource.Cloud.Core;
using Microsoft.Extensions.Caching.Memory;
using Moq;
using Stripe;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace ChilliCoreTemplate.Tests.StripeTests;

/// <summary>
/// A payment method that must not be charged again automatically is flagged in its Stripe metadata,
/// so every system reading it (renewals, customer pages, emails) sees the same flag.
/// </summary>
public class StripePaymentMethodDoNotRetryTests
{
    [Fact]
    public async Task PaymentMethod_SetDoNotRetry_WritesReasonAndDateToMetadata()
    {
        var handler = new FakeStripeHandler();
        var stripe = FakeStripeHandler.CreateStripeService(handler);

        var result = await stripe.PaymentMethod_SetDoNotRetry("pm_card1", "card_error|expired_card|confirm_card_data|issuer_declined");

        Assert.True(result.Success, result.Error);
        var (path, form) = Assert.Single(handler.Updates);
        Assert.Equal("/v1/payment_methods/pm_card1", path);
        Assert.Equal("card_error|expired_card|confirm_card_data|issuer_declined", form["metadata[DoNotRetry]"]);
        Assert.True(DateTime.TryParse(form["metadata[DoNotRetryOn]"], out var flaggedOn), form["metadata[DoNotRetryOn]"]);
        Assert.InRange(flaggedOn.ToUniversalTime(), DateTime.UtcNow.AddMinutes(-1), DateTime.UtcNow.AddMinutes(1));
        Assert.True(result.Result.IsDoNotRetry());
    }

    /// <summary>A payment method that is already flagged keeps its original reason and date</summary>
    [Fact]
    public async Task PaymentMethod_SetDoNotRetry_AlreadyFlagged_NotUpdated()
    {
        var handler = new FakeStripeHandler();
        handler.PaymentMethods["pm_card1"] = new PaymentMethod { Id = "pm_card1", Type = "card", Metadata = new() { { StripeConstants.DONOTRETRY, "card_error|lost_card|do_not_try_again|issuer_declined" } } };
        var stripe = FakeStripeHandler.CreateStripeService(handler);

        var result = await stripe.PaymentMethod_SetDoNotRetry("pm_card1", "card_error|expired_card|confirm_card_data|issuer_declined");

        Assert.True(result.Success, result.Error);
        Assert.Empty(handler.Updates);
        Assert.Equal("card_error|lost_card|do_not_try_again|issuer_declined", result.Result.Metadata[StripeConstants.DONOTRETRY]);
    }

    /// <summary>
    /// Every copy of the card (same fingerprint, on the payment method's customer) is flagged at the same time, so an older copy
    /// can't be shown as usable or charged again once the flagged copy is deleted. Copies added later are not checked: a card the
    /// customer adds after the flag is treated as their update.
    /// </summary>
    [Theory]
    [InlineData("pm_card1B", "pm_card1,pm_card1B")] // newest copy charged: the older copy is flagged too, not card2
    [InlineData("pm_card1", "pm_card1,pm_card1B")] // older copy charged: the newer copy is flagged too
    [InlineData("pm_card2", "pm_card2")] // no other copies
    [InlineData("pm_becs1", "pm_becs1,pm_becs1B")] // BECS: matched by the account's fingerprint, not becs2
    public async Task PaymentMethod_SetDoNotRetry_FlagsEveryCopyOfTheSameCard(string id, string expectedFlagged)
    {
        // Arrange - cus_5's payment methods and fingerprints: card1 and card1B are the same card, becs1 and becs1B the same account
        var methods = TestHelper.LoadJsonData<List<PaymentMethod>>("Mocks/MockData/customer_paymentmethods_cus_5.json");
        var handler = new FakeStripeHandler();
        foreach (var method in methods) handler.PaymentMethods[method.Id] = method;
        var stripe = new Mock<StripeService>(FakeStripeHandler.CreateConfig(), new MemoryCache(new MemoryCacheOptions()), FakeStripeHandler.CreateClient(handler)) { CallBase = true };
        stripe.Setup(s => s.PaymentMethod_List("cus_5")).Returns(ServiceResult<List<PaymentMethod>>.AsSuccess(methods));

        // Act
        var result = await stripe.Object.PaymentMethod_SetDoNotRetry(id, "card_error|lost_card|do_not_try_again|issuer_declined");

        Assert.True(result.Success, result.Error);
        Assert.Equal(expectedFlagged.Split(',').Order(), handler.Updates.Select(x => x.Path.Split('/').Last()).Order());
        Assert.All(handler.Updates, x => Assert.Equal("card_error|lost_card|do_not_try_again|issuer_declined", x.Form["metadata[DoNotRetry]"]));
    }

    /// <summary>Only our own key matters: other metadata on the payment method leaves it chargeable</summary>
    [Theory]
    [InlineData(null, false)]
    [InlineData("", false)]
    [InlineData("card_error|lost_card|do_not_try_again|issuer_declined", true)]
    public void IsDoNotRetry_ReadsMetadata(string doNotRetry, bool expected)
    {
        var metadata = new Dictionary<string, string> { { "Source", "PayPage" } };
        if (doNotRetry != null) metadata[StripeConstants.DONOTRETRY] = doNotRetry;

        Assert.Equal(expected, new PaymentMethod { Id = "pm_card1", Metadata = metadata }.IsDoNotRetry());
    }

    [Fact]
    public void IsDoNotRetry_NoMetadata_IsChargeable()
    {
        Assert.False(new PaymentMethod { Id = "pm_card1" }.IsDoNotRetry());
    }

    /// <summary>An inactive BECS mandate flags its payment method with the mandate key; other mandate updates change nothing</summary>
    [Theory]
    [InlineData("inactive", "mandate|inactive|||")]
    [InlineData("active", null)]
    [InlineData("pending", null)]
    public async Task PaymentMethod_MandateUpdated_InactiveFlagsPaymentMethod(string status, string expectedKey)
    {
        var handler = new FakeStripeHandler();
        handler.PaymentMethods["pm_becs1"] = new PaymentMethod { Id = "pm_becs1", Type = "au_becs_debit", CustomerId = "cus_5", Metadata = [] };
        var stripe = new Mock<StripeService>(FakeStripeHandler.CreateConfig(), new MemoryCache(new MemoryCacheOptions()), FakeStripeHandler.CreateClient(handler)) { CallBase = true };
        stripe.Setup(s => s.PaymentMethod_List("cus_5")).Returns(ServiceResult<List<PaymentMethod>>.AsSuccess([]));

        var result = await stripe.Object.PaymentMethod_MandateUpdated(new Mandate { Id = "mandate_1", Status = status, PaymentMethodId = "pm_becs1" });

        Assert.True(result.Success, result.Error);
        if (expectedKey == null)
        {
            Assert.Empty(handler.Updates);
        }
        else
        {
            var (path, form) = Assert.Single(handler.Updates);
            Assert.Equal("/v1/payment_methods/pm_becs1", path);
            Assert.Equal(expectedKey, form["metadata[DoNotRetry]"]);
        }
    }

    [Fact]
    public void PaymentMethodModel_FlaggedMethod_AdvisesDoNotTryAgain()
    {
        var flagged = new PaymentMethod { Id = "pm_becs1", Type = "au_becs_debit", AuBecsDebit = new PaymentMethodAuBecsDebit { BsbNumber = "000000", Last4 = "3456" }, Metadata = new() { { StripeConstants.DONOTRETRY, "mandate|inactive|||" } } };

        var model = new PaymentMethodModel(flagged);

        Assert.Equal(StripeFailureKeyAdvice.DoNotTryAgain, model.Advice);
        Assert.Equal("BSB 000-000, account ending in 3456", model.Description);
        Assert.Null(new PaymentMethodModel(new PaymentMethod { Id = "pm_becs2", Type = "au_becs_debit", Metadata = [] }).Advice);
    }
}
