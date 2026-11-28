using Stripe;
using System.Collections.Generic;

namespace ChilliCoreTemplate.Models.Stripe;

/// <summary>A saved payment method as shown to its owner: description, and whether it must be updated before it can be charged</summary>
public class PaymentMethodModel
{
    public PaymentMethodModel()
    {
    }

    public PaymentMethodModel(PaymentMethod paymentMethod)
    {
        Id = paymentMethod.Id;
        Type = paymentMethod.Type;
        Description = paymentMethod.Description();
        Advice = paymentMethod.IsDoNotRetry() ? StripeFailureKeyAdvice.DoNotTryAgain : null;
    }

    public PaymentMethodModel(ChargePaymentMethodDetails method)
    {
        Type = method.Type;
        Description = method.Description();
    }

    public string Id { get; set; }
    public string Type { get; set; }
    public string Description { get; set; }
    /// <summary>DoNotTryAgain when the payment method is flagged (see StripeExtensions.IsDoNotRetry)</summary>
    public StripeFailureKeyAdvice? Advice { get; set; }
}

public class PaymentMethodListModel
{
    public List<PaymentMethodModel> Methods { get; set; } = [];

    public string SelectedPaymentMethodId { get; set; }
}

/// <summary>For a page that adds a payment method with Stripe Elements and a setup intent</summary>
public class PaymentMethodCreateModel
{
    public string ClientSecret { get; set; }
    public bool CanCancel { get; set; }
}
