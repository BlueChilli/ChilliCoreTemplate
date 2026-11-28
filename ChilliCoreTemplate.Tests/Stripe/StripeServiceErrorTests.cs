using ChilliCoreTemplate.Models.Stripe;
using ChilliCoreTemplate.Service;
using Stripe;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Threading.Tasks;
using Xunit;

namespace ChilliCoreTemplate.Tests.StripeTests;

/// <summary>
/// StripeService returns failed Stripe calls as ServiceResult with Key set to "type|reason|advice|outcome|status"
/// (see StripeFailureKey). The errors are last_payment_error objects from the Mocks/MockData/StripeFailures fixtures,
/// which is the same error object Stripe returns in a declined API response. A declined API response also carries the
/// payment intent; it's attached here, with its failed charge expanded as latest_charge, so the charge outcome (e.g. a
/// Radar block) can be read.
/// </summary>
public class StripeServiceErrorTests
{
    private static StripeError LoadError(string name)
    {
        var intent = PaymentIntent.FromJson(System.IO.File.ReadAllText($"Mocks/MockData/StripeFailures/{name}.json"));
        var error = intent.LastPaymentError;
        error.PaymentIntent = intent;
        return error;
    }

    [Theory]
    [InlineData("pi_card_insufficient_funds", "card_error|insufficient_funds|try_again_later|issuer_declined|requires_payment_method")]
    [InlineData("pi_card_generic_decline_radar_blocked", "card_error|generic_decline||blocked|requires_payment_method")]
    [InlineData("pi_card_expired_card", "card_error|expired_card|confirm_card_data|issuer_declined|requires_payment_method")]
    [InlineData("pi_card_authentication_required", "card_error|authentication_required|try_again_later|issuer_declined|requires_payment_method")]
    [InlineData("pi_card_card_velocity_exceeded", "card_error|card_velocity_exceeded|do_not_try_again|issuer_declined|requires_payment_method")]
    [InlineData("pi_card_lost_card", "card_error|lost_card|do_not_try_again|issuer_declined|requires_payment_method")]
    [InlineData("pi_card_authentication_failure_no_charge", "invalid_request_error|payment_intent_authentication_failure|||requires_payment_method")]
    [InlineData("pi_becs_account_closed", "card_error|account_closed||issuer_declined|requires_payment_method")]
    [InlineData("pi_becs_internal", "card_error|internal||issuer_declined|requires_payment_method")]
    public void HandleStripeException_KeyCarriesFailureFacts(string fixture, string expectedKey)
    {
        var error = LoadError(fixture);
        var exception = new StripeException(HttpStatusCode.PaymentRequired, error, error.Message);

        var result = StripeService.HandleStripeException<PaymentIntent>(exception);

        Assert.False(result.Success);
        Assert.Equal(expectedKey, result.Key);
        Assert.Equal(error.Message, result.Error);
    }

    /// <summary>A Stripe error with only a type and message (e.g. a bad request) still starts with its type</summary>
    [Fact]
    public void HandleStripeException_ErrorWithoutCodes_KeyIsType()
    {
        var error = new StripeError { Type = "invalid_request_error", Message = "No such customer: 'cus_missing'" };
        var exception = new StripeException(HttpStatusCode.BadRequest, error, error.Message);

        var result = StripeService.HandleStripeException<PaymentIntent>(exception);

        Assert.Equal("invalid_request_error||||", result.Key);
    }

    /// <summary>The failed charge is only read when the payment intent's latest charge is expanded and is the charge the error names</summary>
    [Fact]
    public void FailedCharge_NotExpandedOrOtherCharge_IsNull()
    {
        var intent = LoadError("pi_card_generic_decline_radar_blocked").PaymentIntent;

        Assert.Equal("ch_test_radar_blocked", intent.FailedCharge("ch_test_radar_blocked")?.Id);
        Assert.Equal("ch_test_radar_blocked", intent.FailedCharge(null)?.Id);
        Assert.Null(intent.FailedCharge("ch_other"));
        Assert.Null(new PaymentIntent { LatestChargeId = "ch_test_radar_blocked" }.FailedCharge("ch_test_radar_blocked"));
    }

    /// <summary>
    /// A declined API response names the failed charge but doesn't expand it, so StripeService loads the charge to read its outcome:
    /// a Radar block only shows in the charge.
    /// </summary>
    [Fact]
    public async Task PaymentIntent_Confirm_Declined_LoadsFailedChargeForKey()
    {
        var fixture = Newtonsoft.Json.Linq.JObject.Parse(System.IO.File.ReadAllText("Mocks/MockData/StripeFailures/pi_card_generic_decline_radar_blocked.json"));
        var charge = fixture["latest_charge"].DeepClone();
        var intent = (Newtonsoft.Json.Linq.JObject)fixture.DeepClone();
        intent["latest_charge"] = charge["id"];
        intent.Remove("last_payment_error");
        var error = (Newtonsoft.Json.Linq.JObject)fixture["last_payment_error"].DeepClone();
        error["payment_intent"] = intent;

        var handler = new FakeStripeHandler();
        handler.Responses["POST /v1/payment_intents/pi_test_radar_blocked/confirm"] = (HttpStatusCode.PaymentRequired, new Newtonsoft.Json.Linq.JObject { ["error"] = error }.ToString());
        handler.Responses["GET /v1/charges/ch_test_radar_blocked"] = (HttpStatusCode.OK, charge.ToString());
        var stripe = FakeStripeHandler.CreateStripeService(handler);

        var result = await stripe.PaymentIntent_Confirm("pi_test_radar_blocked", "pm_test_radar_blocked");

        Assert.False(result.Success);
        Assert.Equal("card_error|generic_decline||blocked|requires_payment_method", result.Key);
        Assert.Equal(["POST /v1/payment_intents/pi_test_radar_blocked/confirm", "GET /v1/charges/ch_test_radar_blocked"], handler.Requests.Select(x => $"{x.Method} {x.Path}"));
    }

    /// <summary>If the charge can't be loaded the key is still built, without the charge's facts</summary>
    [Fact]
    public async Task PaymentIntent_Confirm_Declined_ChargeNotLoaded_KeyWithoutOutcome()
    {
        var error = new Newtonsoft.Json.Linq.JObject
        {
            ["type"] = "card_error",
            ["code"] = "card_declined",
            ["decline_code"] = "generic_decline",
            ["charge"] = "ch_missing",
            ["message"] = "Your card was declined.",
            ["payment_intent"] = new Newtonsoft.Json.Linq.JObject { ["id"] = "pi_1", ["object"] = "payment_intent", ["status"] = "requires_payment_method", ["latest_charge"] = "ch_missing" }
        };
        var handler = new FakeStripeHandler();
        handler.Responses["POST /v1/payment_intents/pi_1/confirm"] = (HttpStatusCode.PaymentRequired, new Newtonsoft.Json.Linq.JObject { ["error"] = error }.ToString());
        var stripe = FakeStripeHandler.CreateStripeService(handler);

        var result = await stripe.PaymentIntent_Confirm("pi_1", "pm_1");

        Assert.Equal("card_error|generic_decline|||requires_payment_method", result.Key);
        Assert.Equal("Your card was declined.", result.Error);
    }

    [Fact]
    public async Task Account_GetPlatform_GetsOwnAccount()
    {
        var handler = new FakeStripeHandler();
        handler.Responses["GET /v1/account"] = (HttpStatusCode.OK, """{"id":"acct_platform","object":"account"}""");
        var stripe = FakeStripeHandler.CreateStripeService(handler);

        var result = await stripe.Account_GetPlatform();

        Assert.True(result.Success, result.Error);
        Assert.Equal("acct_platform", result.Result.Id);
    }
}
