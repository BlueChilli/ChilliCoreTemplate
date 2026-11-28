using ChilliCoreTemplate.Models.Stripe;
using Xunit;

namespace ChilliCoreTemplate.Tests.StripeTests;

/// <summary>Reading and writing the "type|reason|advice|outcome|status" key StripeService puts in ServiceResult.Key</summary>
public class StripeFailureKeyTests
{
    [Fact]
    public void Parse_AllParts()
    {
        var key = StripeFailureKey.Parse("card_error|insufficient_funds|try_again_later|issuer_declined");

        Assert.Equal("card_error", key.Type);
        Assert.Equal("insufficient_funds", key.Reason);
        Assert.Equal("try_again_later", key.AdviceCode);
        Assert.Equal("issuer_declined", key.OutcomeType);
    }

    [Fact]
    public void Parse_EmptyParts_AreNull()
    {
        var key = StripeFailureKey.Parse("card_error|generic_decline||blocked");

        Assert.Equal("generic_decline", key.Reason);
        Assert.Null(key.AdviceCode);
        Assert.Equal("blocked", key.OutcomeType);
    }

    /// <summary>A key from before the compound format, or from a mock, is just the error type</summary>
    [Fact]
    public void Parse_TypeOnly()
    {
        var key = StripeFailureKey.Parse("invalid_request_error");

        Assert.Equal("invalid_request_error", key.Type);
        Assert.Null(key.Reason);
        Assert.Null(key.AdviceCode);
        Assert.Null(key.OutcomeType);
    }

    /// <summary>Parts appended later must not break code that only knows the first four</summary>
    [Fact]
    public void Parse_IgnoresLaterParts()
    {
        var key = StripeFailureKey.Parse("card_error|lost_card|do_not_try_again|issuer_declined|41");

        Assert.Equal("lost_card", key.Reason);
        Assert.Equal("issuer_declined", key.OutcomeType);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    public void Parse_NoKey_IsNull(string value)
    {
        Assert.Null(StripeFailureKey.Parse(value));
    }

    /// <summary>
    /// Which failures mean the payment method must not be charged again automatically. For example following the advice code do_not_try_again
    /// </summary>
    [Theory]
    // 3. the bank says do not try again
    [InlineData("card_error|incorrect_number|do_not_try_again|issuer_declined", true)]
    [InlineData("card_error|lost_card|do_not_try_again|issuer_declined", true)]
    [InlineData("card_error|stolen_card|do_not_try_again|issuer_declined", true)]
    [InlineData("card_error|pickup_card|do_not_try_again|issuer_declined", true)]
    [InlineData("card_error|invalid_account|do_not_try_again|issuer_declined", true)]
    [InlineData("card_error|do_not_honor|do_not_try_again|issuer_declined", true)]
    // 4. expired card, with or without advice
    [InlineData("card_error|expired_card|confirm_card_data|issuer_declined", true)]
    [InlineData("card_error|expired_card||issuer_declined", true)]
    // 5. authentication required can't pass off-session
    [InlineData("card_error|authentication_required|try_again_later|issuer_declined", true)]
    // 6. transaction not allowed follows the advice code, as 3
    [InlineData("card_error|transaction_not_allowed|do_not_try_again|issuer_declined", true)]
    [InlineData("card_error|transaction_not_allowed|try_again_later|issuer_declined", false)]
    // 7. Radar blocked, whatever came before it: same-run retries that caused temporary blocks are stopped by fingerprint
    [InlineData("card_error|generic_decline||blocked", true)]
    // 8. retry on the schedule
    [InlineData("card_error|insufficient_funds|try_again_later|issuer_declined", false)]
    [InlineData("card_error|try_again_later|try_again_later|issuer_declined", false)]
    [InlineData("card_error|do_not_honor|try_again_later|issuer_declined", false)]
    // 9. do_not_honor without advice keeps retrying; if Radar later blocks the card, 7 stops it
    [InlineData("card_error|do_not_honor||issuer_declined", false)]
    // 10. BECS: the failure codes that mean the account can't be debited again (keys from StripeFailureKey.FromCharge
    // in the payment_failed webhook, where BECS failures arrive); every other BECS failure keeps retrying
    [InlineData("au_becs_debit|account_closed||issuer_declined|", true)]
    [InlineData("au_becs_debit|no_account||issuer_declined|", true)]
    [InlineData("au_becs_debit|debit_not_authorized||issuer_declined|", true)]
    [InlineData("au_becs_debit|refer_to_customer||issuer_declined|", false)]
    [InlineData("au_becs_debit|internal||issuer_declined|", false)]
    // 11. BECS mandate inactive (StripeFailureKey.FromMandate)
    [InlineData("mandate|inactive|||", true)]
    // not a decline
    [InlineData("invalid_request_error|resource_missing||", false)]
    public void DoNotRetry_FollowsAgreedDecisions(string key, bool expected)
    {
        Assert.Equal(expected, StripeFailureKey.Parse(key).DoNotRetry);
    }
}
