using Stripe;
using System;

namespace ChilliCoreTemplate.Models.Stripe;

/// <summary>
/// The facts about a failed Stripe call, carried in ServiceResult.Key as "type|reason|advice|outcome|status".
/// Parts are empty when Stripe didn't send them, and new parts are only ever appended, so older keys still parse.
/// Built by StripeService.HandleStripeException; callers read it with <see cref="Parse"/>, never by splitting.
/// </summary>
public class StripeFailureKey
{
    private const char Separator = '|';

    /// <summary>The Stripe error type, e.g. card_error or invalid_request_error</summary>
    public string Type { get; set; }
    /// <summary>Card errors: the decline code if there is one, otherwise the code. BECS: the failure code.</summary>
    public string Reason { get; set; }
    /// <summary>Stripe's retry advice, e.g. try_again_later, do_not_try_again, confirm_card_data</summary>
    public string AdviceCode { get; set; }
    /// <summary>The failed charge's outcome type, e.g. issuer_declined or blocked (Radar)</summary>
    public string OutcomeType { get; set; }
    /// <summary>The payment intent's status when the call failed, e.g. requires_payment_method</summary>
    public string Status { get; set; }

    /// <summary>
    /// The payment method must not be charged again automatically; the customer has to update it.
    /// </summary>
    public bool DoNotRetry =>
        AdviceCode == "do_not_try_again"        // the bank says so (also covers transaction_not_allowed and do_not_honor when advised)
        || Reason == "expired_card"             // needs new card data from the customer (Stripe's advice is confirm_card_data, or none)
        || Reason == "authentication_required"  // can't pass without the customer present
        || OutcomeType == "blocked"             // Radar block, whatever came before it
        || (Type == "au_becs_debit" && Reason is "no_account" or "account_closed" or "debit_not_authorized") // from FromCharge
        || Type == "mandate";                   // inactive mandate, from FromMandate

    public StripeFailureKeyAdvice Advice()
    {
        if (DoNotRetry) return StripeFailureKeyAdvice.DoNotTryAgain;
        if (Reason == "insufficient_funds") return StripeFailureKeyAdvice.InsufficientFunds;
        return StripeFailureKeyAdvice.TryAgainLater;
    }

    public static StripeFailureKey FromError(StripeError error)
    {
        var charge = error.PaymentIntent.FailedCharge(error.Charge);
        var paymentMethodType = charge?.PaymentMethodDetails?.Type ?? error.PaymentMethod?.Type ?? error.PaymentMethodType;

        return new StripeFailureKey
        {
            Type = error.Type,
            Reason = FailureReason(paymentMethodType, error.Code, error.DeclineCode, error.RawString("failure_code") ?? charge?.FailureCode),
            AdviceCode = error.RawString("advice_code"),
            OutcomeType = charge?.Outcome?.Type,
            Status = error.PaymentIntent?.Status
        };
    }

    /// <summary>A failed charge reported by webhook (e.g. a BECS debit failing days later): its payment method type, failure code and outcome</summary>
    public static StripeFailureKey FromCharge(Charge charge) => new()
    {
        Type = charge.PaymentMethodDetails?.Type,
        Reason = charge.FailureCode,
        OutcomeType = charge.Outcome?.Type
    };

    /// <summary>A BECS mandate that went inactive (closed account, or the authority was cancelled). Stripe gives no reason.</summary>
    public static StripeFailureKey FromMandate(Mandate mandate) => new() { Type = "mandate", Reason = mandate.Status };

    /// <summary>
    /// The code to base decisions on. Cards: the decline code if there is one, otherwise the code. BECS: the failure code,
    /// because its decline code is always generic_decline and its code can be the unhelpful payment_intent_payment_attempt_failed.
    /// </summary>
    private static string FailureReason(string paymentMethodType, string code, string declineCode, string failureCode)
    {
        if (paymentMethodType == StripeConstants.DirectDebit) return failureCode ?? code;
        return declineCode ?? code;
    }

    public static StripeFailureKey Parse(string key)
    {
        if (String.IsNullOrEmpty(key)) return null;

        var parts = key.Split(Separator);
        string Part(int i) => i < parts.Length && parts[i].Length > 0 ? parts[i] : null;

        return new StripeFailureKey { Type = Part(0), Reason = Part(1), AdviceCode = Part(2), OutcomeType = Part(3), Status = Part(4) };
    }

    public override string ToString() => String.Join(Separator, Type, Reason, AdviceCode, OutcomeType, Status);
}

public enum StripeFailureKeyAdvice
{
    InsufficientFunds,
    TryAgainLater,
    DoNotTryAgain
}
