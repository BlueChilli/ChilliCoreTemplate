using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Models.Stripe;
using ChilliCoreTemplate.Service;
using ChilliSource.Cloud.Core;
using Microsoft.Extensions.Caching.Memory;
using Moq;
using Stripe;
using System.Collections.Generic;

namespace ChilliCoreTemplate.Tests.Mocks;

/// <summary>
/// A StripeService for tests of code that calls Stripe: payment methods come from Mocks/MockData (paymentmethod_{id}.json,
/// customer_paymentmethods_{customerId}.json), payments fail, flags and transfer reversals succeed. Override any setup in the test.
/// </summary>
public static class MockStripeService
{
    public static List<TransferReversal> TransferReverseResults { get; } = [];
    public static void ClearTransferReverseResults() => TransferReverseResults.Clear();

    public static Mock<StripeService> Create(ProjectSettings config, IMemoryCache memoryCache)
    {
        var mockStripeService = new Mock<StripeService>(config, memoryCache);

        mockStripeService.Setup(service => service.PaymentMethod_Get(It.IsAny<string>()))
            .Returns((string id) =>
            {
                var data = TestHelper.LoadJsonData<PaymentMethod>($"Mocks/MockData/paymentmethod_{id}.json");
                return ServiceResult<PaymentMethod>.AsSuccess(data);
            });

        mockStripeService
            .Setup(s => s.PaymentIntent_Create(It.IsAny<PaymentIntentCreateOptions>()))
            .Returns(new ServiceResult<PaymentIntent>
            {
                Success = false,
                Error = "Simulated payment failure"
            });

        mockStripeService
            .Setup(s => s.PaymentIntent_Confirm(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync(new ServiceResult<PaymentIntent>
            {
                Success = false,
                Error = "Simulated payment failure"
            });

        mockStripeService
            .Setup(s => s.PaymentMethod_SetDoNotRetry(It.IsAny<string>(), It.IsAny<string>()))
            .ReturnsAsync((string id, string reason) => ServiceResult<PaymentMethod>.AsSuccess(
                new PaymentMethod { Id = id, Metadata = new() { { StripeConstants.DONOTRETRY, reason } } }));

        mockStripeService.Setup(service => service.Customer_PaymentMethods(It.IsAny<string>()))
            .Returns((string stripeId) => CustomerPaymentMethods(stripeId));

        mockStripeService.Setup(service => service.PaymentMethod_List(It.IsAny<string>()))
            .Returns((string stripeId) => CustomerPaymentMethods(stripeId));

        mockStripeService.Setup(service => service.Transfer_Reverse(It.IsAny<string>(), It.IsAny<TransferReversalCreateOptions>()))
            .Returns((string transferId, TransferReversalCreateOptions opts) =>
            {
                var result = ServiceResult<TransferReversal>.AsSuccess(new TransferReversal { Id = "trr_" + transferId, Amount = opts.Amount.Value });
                TransferReverseResults.Add(result.Result);
                return result;
            });

        return mockStripeService;
    }

    private static ServiceResult<List<PaymentMethod>> CustomerPaymentMethods(string stripeId)
    {
        var data = TestHelper.LoadJsonData<List<PaymentMethod>>($"Mocks/MockData/customer_paymentmethods_{stripeId}.json");
        return ServiceResult<List<PaymentMethod>>.AsSuccess(data);
    }
}
