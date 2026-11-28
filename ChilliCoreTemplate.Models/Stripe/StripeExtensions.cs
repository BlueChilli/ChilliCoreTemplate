using ChilliSource.Cloud.Core;
using ChilliSource.Core.Extensions;
using Humanizer;
using Stripe;
using System;
using System.Collections.Generic;

namespace ChilliCoreTemplate.Models.Stripe;

public static class StripeExtensions
{
    public static string AmountFormatted(this Plan p)
    {
        return (p.Amount.GetValueOrDefault(0) / 100.0).ToString("C");
    }

    public static DateTime? NextPaymentDue(this Subscription s)
    {
        return s.Discount?.End ?? s.CurrentPeriodEnd;
    }

    public static bool IsValid(this Subscription s)
    {
        return s.Status == StripeConstants.SubscriptionTrial || s.Status == StripeConstants.SubscriptionActive || s.Status == StripeConstants.SubscriptionOverdue;
    }

    public static bool HasValidCreditCard(this Customer customer)
    {
        if (customer.DefaultSource is Card)
        {
            var card = customer.DefaultSource as Card;
            return (String.IsNullOrEmpty(card.CvcCheck) || ValidCvcCheckStatus.Contains(card.CvcCheck)) && !(card.Deleted ?? false) && new DateTime((int)card.ExpYear, (int)card.ExpMonth, 1).AddMonths(1) > DateTime.UtcNow;
        }
        else if (customer.DefaultSource is Source)
        {
            var card = (customer.DefaultSource as Source)?.Card;
            if (card != null)
            {
                return (String.IsNullOrEmpty(card.CvcCheck) || ValidCvcCheckStatus.Contains(card.CvcCheck)) && new DateTime((int)card.ExpYear, (int)card.ExpMonth, 1).AddMonths(1) > DateTime.UtcNow;
            }
        }
        return false;
    }

    public static bool IsValid(this PaymentMethod method)
    {
        if (method.Card != null) return method.Card.IsValid();
        if (method.AuBecsDebit != null) return true;

        return false;
    }

    public static string Description(this PaymentMethod method)
    {
        if (method.Card != null) return CardDescription(method.Card.Brand, method.Card.Last4, method.Card.ExpMonth, method.Card.ExpYear);
        if (method.AuBecsDebit != null) return BecsDescription(method.AuBecsDebit.BsbNumber, method.AuBecsDebit.Last4);
        return "Unknown";
    }

    public static string Description(this ChargePaymentMethodDetails method)
    {
        if (method.Card != null) return CardDescription(method.Card.Brand, method.Card.Last4, method.Card.ExpMonth, method.Card.ExpYear);
        if (method.AuBecsDebit != null) return BecsDescription(method.AuBecsDebit.BsbNumber, method.AuBecsDebit.Last4);
        return "Unknown";
    }

    private static string CardDescription(string brand, string last4, long expMonth, long expYear) => $"{brand.Humanize()} ending in {last4}, exp. {expMonth}/{expYear}";

    private static string BecsDescription(string bsb, string last4)
    {
        if (!String.IsNullOrWhiteSpace(bsb))
        {
            var digits = bsb.Replace("-", "").Trim();
            if (digits.Length == 6 && long.TryParse(digits, out _))
            {
                bsb = $"{digits[..3]}-{digits[3..]}";
            }
        }
        return $"BSB {bsb}, account ending in {last4}";
    }

    public static bool IsValid(this PaymentMethodCard card)
    {
        var cvcCheck = card.Checks?.CvcCheck;

        return (String.IsNullOrEmpty(cvcCheck) || ValidCvcCheckStatus.Contains(cvcCheck)) && new DateTime((int)card.ExpYear, (int)card.ExpMonth, 1).AddMonths(1) > DateTime.UtcNow;
    }

    private static List<string> ValidCvcCheckStatus = ["unavailable", "unchecked", "pass"];

    public static bool CheckSystemMetadata(this IHasMetadata o, ProjectSettings config)
    {
        if (o.Metadata.TryGetValue(StripeConstants.SYSTEM, out var baseUrl))
        {
            return baseUrl == config.BaseUrl;
        }
        return false;
    }

    /// <summary>The payment method was flagged by StripeService.PaymentMethod_SetDoNotRetry; the customer has to update it</summary>
    public static bool IsDoNotRetry(this PaymentMethod method)
    {
        return method.Metadata != null && method.Metadata.TryGetValue(StripeConstants.DONOTRETRY, out var reason) && !String.IsNullOrEmpty(reason);
    }

    /// <summary>Both payment methods are the same card, or the same bank account (BECS)</summary>
    public static bool FingerprintMatch(this PaymentMethod method, PaymentMethod other)
    {
        if (method.Card != null && other.Card != null)
        {
            return method.Card.Fingerprint == other.Card.Fingerprint;
        }
        if (method.AuBecsDebit != null && other.AuBecsDebit != null)
        {
            return method.AuBecsDebit.Fingerprint == other.AuBecsDebit.Fingerprint;
        }
        return false;
    }

    /// <summary>
    /// The failed charge on a payment intent: its latest charge, when that was expanded (or attached by StripeService after a failure)
    /// and is the one the error names. Null if none was made or it isn't loaded.
    /// </summary>
    public static Charge FailedCharge(this PaymentIntent intent, string chargeId)
    {
        var charge = intent?.LatestCharge;
        if (charge == null) return null;
        return chargeId == null || charge.Id == chargeId ? charge : null;
    }

    /// <summary>A string field Stripe sent that this Stripe.net version doesn't model (e.g. advice_code, failure_code on an error)</summary>
    public static string RawString(this StripeEntity entity, string field)
    {
        return (string)entity?.RawJObject?[field];
    }

    /// <summary>The country's name, or the code Stripe sent if it isn't a known <see cref="Country"/></summary>
    public static string CountryLong(this Address address)
    {
        return Enum.TryParse<Country>(address.Country, out var country) ? country.GetDescription() : address.Country;
    }

    public static string AddressFormatted(this Address address)
    {
        return address.Line1 == null ? $"{address.City} {address.State} {address.PostalCode}, {address.CountryLong()}" : $"{address.Line1}, {address.City} {address.State} {address.PostalCode}, {address.CountryLong()}";
    }

    /// <summary>A failed Stripe call as a ServiceResult: Key is the <see cref="StripeFailureKey"/>, Error is Stripe's message</summary>
    public static ServiceResult<T> CreateServiceResultError<T>(this StripeException stripeException)
    {
        var error = stripeException.StripeError;
        var key = StripeFailureKey.FromError(error).ToString();

        var message = error.PaymentIntent?.Status switch
        {
            "processing" => "A payment is already being processed",
            "succeeded" => "This payment has already succeeded",
            _ => error.Message
        };
        return ServiceResult<T>.AsError(key, message);
    }
}
