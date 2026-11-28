using ChilliCoreTemplate.Data;
using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Models.Stripe;
using AutoMapper;
using ChilliSource.Cloud.Core;
using Humanizer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;
using Newtonsoft.Json;
using Stripe;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using ChilliCoreTemplate.Data.EmailAccount;
using ChilliCoreTemplate.Models.EmailAccount;
using Microsoft.Extensions.DependencyInjection;

namespace ChilliCoreTemplate.Service.Api;

partial class WebhookService
{
    private static StripeService GetStripeService(IServiceScope scope)
    {
        return scope.ServiceProvider.GetRequiredService<StripeService>();
    }
    private static DataContext GetDataContext(IServiceScope scope)
    {
        return scope.ServiceProvider.GetRequiredService<DataContext>();
    }
    private static EmailAccount.EmailQueueService GetEmailService(IServiceScope scope)
    {
        return scope.ServiceProvider.GetRequiredService<EmailAccount.EmailQueueService>();
    }
    private static ProjectSettings GetProjectSettings(IServiceScope scope)
    {
        return scope.ServiceProvider.GetRequiredService<ProjectSettings>();
    }

    private static bool CheckSystemMetadata(Dictionary<string, string> metadata, ProjectSettings config)
    {
        if (metadata.TryGetValue(StripeService.SYSTEM, out var baseUrl))
        {
            return baseUrl == config.BaseUrl;
        }
        return false;
    }

    private ServiceResult<bool> Stripe_LogFromJson(WebhookInbound log, string json, string signature)
    {
        var model = Stripe.EventUtility.ParseEvent(json);

        var endpointSecret = model.Account == null ? _config.StripeSettings.WebhookSecretRoot : _config.StripeSettings.WebhookSecretConnect;

        try
        {
            if (!String.IsNullOrEmpty(endpointSecret) || !_env.IsDevelopment())
            {
                var tolerance = _env.IsDevelopment() ? long.MaxValue : 300;
                model = EventUtility.ConstructEvent(json, signature, endpointSecret, tolerance, throwOnApiVersionMismatch: false);
            }
        }
        catch (Exception ex)
        {
            log.Error = ex.Message;
            log.Processed = true;
            log.ProcessedOn = DateTime.UtcNow;
            return ServiceResult<bool>.AsError(true, log.Error);
        }

        if (model == null)
        {
            log.Error = "Not able to deserialize json";
            log.Processed = true;
            log.ProcessedOn = DateTime.UtcNow;
            return ServiceResult<bool>.AsError(true, log.Error);
        }
        else
        {
            if (model.Livemode)
            {
                if (!_env.IsProduction()) return ServiceResult<bool>.AsError("Live message sent to test environment");
            }
            else if (_env.IsProduction())
            {
                return ServiceResult<bool>.AsError("Test message sent to live environment");
            }

            log.WebhookId = model.Id;
            log.Subtype = model.Type;
            if (model.Data?.Object != null && model.Data.Object is IHasId id)
            {
                log.SubtypeId = id.Id;
            }
        }
        return ServiceResult<bool>.AsSuccess(true);
    }

    public void Stripe_CreateWebhook(Guid secret)
    {
        if (secret != new Guid("b0cab192-a8d2-4d6c-8cf0-b8607fe35945")) return;

        var baseUrl = _config.BaseUrl;
        var url = (baseUrl.Contains("localhost") ? "https://develop.mysite.com" : baseUrl) + "/api/v1/webhooks/stripe";
        var options = new Stripe.WebhookEndpointCreateOptions
        {
            Url = url,
            ApiVersion = Stripe.StripeConfiguration.ApiVersion,
            EnabledEvents = new List<string>
            {
                "payment_intent.succeeded"
            },
        };
        _stripe.Webhook_Create(options);

        var options2 = new Stripe.WebhookEndpointCreateOptions
        {
            Url = url,
            ApiVersion = Stripe.StripeConfiguration.ApiVersion,
            Connect = true,
            EnabledEvents = new List<string>
            {
                "account.updated"
            },
        };
        _stripe.Webhook_Create(options2);
    }

    private static async Task<ServiceResult> Stripe_ProcessWebhook(WebhookInbound task, IServiceScope scope)
    {
        var stripeEvent = Stripe.EventUtility.ParseEvent(task.Raw);
        var stripeService = GetStripeService(scope);
        var userId = stripeEvent.Account;
        var stripeEventResult = await stripeService.Event_GetAsync(stripeEvent);
        if (!stripeEventResult.Success) return ServiceResult.CopyFrom(stripeEventResult);
        stripeEvent = stripeEventResult.Result;
        stripeEvent.Account = userId;

        ServiceResult result = stripeEvent.Type switch
        {
            EventTypes.ChargeSucceeded => await ProcessChargeSucceeded(stripeEvent, scope),
            EventTypes.ChargeRefunded => await ProcessChargeRefunded(stripeEvent, scope),
            //case Stripe.Events.ChargeDisputeCreated:
            //case Stripe.Events.ChargeDisputeClosed:
            //    result = ProcessChargeDisputed(stripeEvent);
            //    break;
            //case Stripe.Events.PayoutPaid:
            //    result = ProcessPayoutPaid(stripeEvent);
            //    break;
            EventTypes.TransferCreated or EventTypes.TransferUpdated => ProcessTransfer(stripeEvent, scope),
            //case Stripe.Events.TransferFailed:
            //    result = ProcessTransferFailed(stripeEvent);
            //    break;
            EventTypes.InvoiceUpcoming => ProcessInvoiceUpcoming(stripeEvent, scope),
            EventTypes.InvoicePaymentSucceeded => await ProcessInvoicePaid(stripeEvent, scope),
            EventTypes.InvoicePaymentFailed => await ProcessInvoicePaymentFailed(stripeEvent, scope),
            //case Stripe.Events.AccountUpdated:
            //    result = Stripe_ProcessAccountUpdated(stripeEvent);
            //    break;
            //case Stripe.Events.PaymentIntentSucceeded:
            //    result = Stripe_ProcessPaymentIntentSucceeded(stripeEvent);
            //    break;
            EventTypes.CustomerSubscriptionDeleted => ProcessSubscriptionDeleted(stripeEvent, scope),
            EventTypes.MandateUpdated => await ProcessMandateUpdated(stripeEvent, scope),
            //case Stripe.Events.CustomerDeleted:
            //    result = ProcessCustomerDeleted(stripeEvent);
            //    break;
            _ => ServiceResult.AsError($"Stripe event {stripeEvent.Type} not handled"),
        };
        return result;
    }

    private static async Task<ServiceResult> ProcessChargeRefunded(Stripe.Event stripeEvent, IServiceScope scope)
    {
        var context = GetDataContext(scope);

        string jsonData = JsonConvert.SerializeObject(stripeEvent.Data.Object);
        var charge = Stripe.Charge.FromJson(jsonData);


        //var transaction = Context.Transactions
        //    .FirstOrDefault(t => t.Stripe.ChargeId == charge.Id);

        //if (transaction == null)
        //    return ServiceResult.AsError($"No transaction matching charge id {charge.Id} was found");


        //transaction.DateRefunded = DateTime.UtcNow;
        //transaction.IsRefunded = true;
        //transaction.Status = "Refunded";

        await context.SaveChangesAsync();

        return ServiceResult.AsSuccess();

    }

    private ServiceResult ProcessChargeDisputed(Stripe.Event stripeEvent)
    {
        string jsonData = JsonConvert.SerializeObject(stripeEvent.Data.Object);
        var dispute = Stripe.Dispute.FromJson(jsonData);

        //var hash = Transaction.CalculateStripe.ChargeIdHashCode(dispute.ChargeId);
        //var transaction = Context.Transactions
        //    .FirstOrDefault(t => t.Stripe.ChargeIdHash == hash && t.Stripe.ChargeId == dispute.ChargeId);

        //if (transaction != null)
        //{
        //    //warning_needs_response, warning_under_review, warning_closed, , under_review, charge_refunded, won, or lost
        //    switch (dispute.Status)
        //    {
        //        case "needs_response":
        //            transaction.DateUpdated = DateTime.UtcNow;
        //            transaction.Status = Constants.Transaction_InDispute;

        //            break;
        //        case "lost":
        //            transaction.DateUpdated = DateTime.UtcNow;
        //            transaction.Status = Constants.Transaction_DisputeLost;

        //            break;
        //        case "won":
        //            if (transaction.Status == Constants.Transaction_InDispute)
        //            {
        //                transaction.DateUpdated = DateTime.UtcNow;
        //                transaction.Status = ApiServices.GetTransactionStatus(transaction.TransferId.HasValue, transaction.IsRefunded);
        //            }
        //            break;
        //        default:
        //            return ServiceResult.AsError($"Dispute reason: {dispute.Status} not handled");
        //    }

        //    Context.SaveChanges();
        //    return ServiceResult.AsSuccess();
        //}

        return ServiceResult.AsError($"No transaction matching charge id {dispute.Id} was found");
    }

    private static async Task<ServiceResult> ProcessChargeSucceeded(Stripe.Event stripeEvent, IServiceScope scope)
    {
        string jsonData = JsonConvert.SerializeObject(stripeEvent.Data.Object);
        //var model = Mapper<Stripe.Charge>.MapFromJson(jsonData);

        return ServiceResult.AsSuccess();
    }

    private ServiceResult ProcessPayoutPaid(Stripe.Event stripeEvent)
    {
        var payout = stripeEvent.Data.Object as Stripe.Payout;

        var transactionsRequest = _stripe.BalanceTransaction_List(payout.Id, stripeEvent.Account);
        if (!transactionsRequest.Success) return ServiceResult.CopyFrom(transactionsRequest);
        var transactions = transactionsRequest.Result;

        var model = new StripePayoutDetail
        {
            Id = payout.Id,
            UserId = stripeEvent.Account,
            Amount = payout.Amount / 100.0M,
            Currency = payout.Currency,
            PaidOn = payout.ArrivalDate
        };
        foreach(var transaction in transactions.Where(x => x.Type == "payment"))
        {
            var charge = transaction.Source as Charge;
            if (charge != null)
            {
                var transferId = charge.SourceTransferId;
                model.Transfers.Add(transferId);
            }
        }

        //var payoutSaveRequest = _services.Payout_Save(model);
        //if (!payoutSaveRequest.Success) return ServiceResult.CopyFrom(payoutSaveRequest);

        return ServiceResult.AsSuccess();
    }

    private static ServiceResult ProcessTransfer(Stripe.Event stripeEvent, IServiceScope scope)
    {
        string jsonData = JsonConvert.SerializeObject(stripeEvent.Data.Object);
        //var model = Mapper<StripeTransfer>.MapFromJson(jsonData);
        // Add logic as needed, resolving services from scope

        return ServiceResult.AsSuccess();
    }

    private ServiceResult ProcessTransferFailed(Stripe.Event stripeEvent)
    {
        string jsonData = JsonConvert.SerializeObject(stripeEvent.Data.Object);
        //var model = Mapper<StripeTransfer>.MapFromJson(jsonData);

        return ServiceResult.AsSuccess();
    }

    private static ServiceResult ProcessInvoiceUpcoming(Stripe.Event stripeEvent, IServiceScope scope)
    {
        string jsonData = JsonConvert.SerializeObject(stripeEvent.Data.Object);
        // Add logic as needed, resolving services from scope

        return ServiceResult.AsSuccess();
    }

    private static async Task<ServiceResult> ProcessInvoicePaid(Stripe.Event stripeEvent, IServiceScope scope)
    {
        var model = stripeEvent.Data.Object as Invoice;

        if (model.AmountPaid == 0) return ServiceResult.AsSuccess();

        //Company company = Context.Companies.FirstOrDefault(c => c.StripeId == model.CustomerId);
        //if (company == null) return ServiceResult.AsError($"Company not found for {model.CustomerId}: {stripeEvent.Id}");

        //var payment = Context.Payments.FirstOrDefault(x => (x.CompanyId == company.Id) && x.EventId == stripeEvent.Id);
        //if (payment != null) return ServiceResult.AsError($"Process invoice payment - payment already recorded: {stripeEvent.Id}");

        //if (!String.IsNullOrEmpty(model.ChargeId))
        //{
        //    var chargeRequest = _stripe.Charge_Get(model.ChargeId);
        //    if (!chargeRequest.Success) return ServiceResult.CopyFrom(chargeRequest);
        //    model.Charge = chargeRequest.Result;
        //}

        //var line = model.Lines.FirstOrDefault();

        //payment = new Payment
        //{
        //    Amount = model.AmountPaid / 100.0M,
        //    CompanyId = company.Id,
        //    PaidOn = DateTime.UtcNow,
        //    ChargeId = model.ChargeId,
        //    ReceiptUrl = model.Charge?.ReceiptUrl,
        //    EventId = stripeEvent.Id,
        //    Description = line?.Description
        //};

        //Context.Payments.Add(payment);
        //Context.SaveChanges();

        return ServiceResult.AsSuccess();
    }

    private static async Task<ServiceResult> ProcessInvoicePaymentFailed(Stripe.Event stripeEvent, IServiceScope scope)
    {
        var model = stripeEvent.Data.Object as Invoice;
        if (model.AmountDue == 0) return ServiceResult.AsSuccess();

        //Company company = Context.Companies.FirstOrDefault(c => c.StripeId == model.CustomerId);
        //if (company == null) return ServiceResult.AsError($"Company not found for {model.CustomerId}: {stripeEvent.Id}");

        //var admin = _accountService.GetCompanyAdmin(company.Id);
        //var emailModel = _mapper.Map<AccountViewModel>(admin);

        //var bcc = _env.IsProduction() ? new EmailData_Address(_config.AdminEmail) : null;
        //_email.QueueMail(
        //    RazorTemplates.Company_PaymentInvoiceFailed,
        //    admin.Email,
        //    new RazorTemplateDataModel<AccountViewModel> { Data = emailModel },
        //    bcc: new List<EmailData_Address> { bcc }
        //);

        return ServiceResult.AsSuccess();
    }

    private ServiceResult Stripe_ProcessAccountUpdated(Stripe.Event stripeEvent)
    {
        var account = stripeEvent.Data.Object as Stripe.Account;

        //var requirements = account.Requirements;
        //if (requirements != null)
        //{
        //    if (!requirements.EventuallyDue.Any() && !requirements.PendingVerification.Any() && account.PayoutsEnabled)
        //    {
        //        return _companyService.Stripe_Completed(account.Id);
        //    }
        //    else if (!requirements.EventuallyDue.Any())
        //    {
        //        //return _services.ManagedAccount_DetailsProvided(account.Id);
        //    }
        //}

        return ServiceResult.AsSuccess();
    }

    private ServiceResult Stripe_ProcessPaymentIntentSucceeded(Stripe.Event stripeEvent)
    {
        var intent = stripeEvent.Data.Object as Stripe.PaymentIntent;

        if (intent.Metadata.TryGetValue(StripeService.TRANSACTIONID, out var transactionId))
        {
            var guid = new Guid(transactionId);
            //var result = _apiServices.Something_Paid(guid, intent.Charges.First(), intent.CustomerId);
            //return ServiceResult.CopyFrom(result);
        }

        return ServiceResult.AsSuccess();
    }

    private static ServiceResult ProcessSubscriptionDeleted(Stripe.Event stripeEvent, IServiceScope scope)
    {
        var stripeService = GetStripeService(scope);

        var model = stripeEvent.Data.Object as Subscription;

        var customerRequest = stripeService.Customer_Get(model.CustomerId);
        if (!customerRequest.Success) return ServiceResult.CopyFrom(customerRequest);
        var customer = customerRequest.Result;

        if (customer.Subscriptions != null && customer.Subscriptions.Any(x => x.IsValid())) return ServiceResult.AsSuccess();

        //Project code goes here

        return ServiceResult.AsSuccess();
    }

    /// <summary>A BECS mandate went inactive: flag its payment method so it isn't debited again (see StripeService.PaymentMethod_SetDoNotRetry)</summary>
    private static async Task<ServiceResult> ProcessMandateUpdated(Stripe.Event stripeEvent, IServiceScope scope)
    {
        var stripeService = GetStripeService(scope);
        var mandate = stripeEvent.Data.Object as Stripe.Mandate;

        return await stripeService.PaymentMethod_MandateUpdated(mandate);
    }

    private ServiceResult ProcessCustomerDeleted(Stripe.Event stripeEvent)
    {
        var model = stripeEvent.Data.Object as Customer;

        Company company = Context.Companies.FirstOrDefault(c => c.StripeId == model.Id);

        if (company != null)
        {
            company.StripeId = null;
            company.IsDeleted = true;
            var accounts = Context.Users.Where(x => x.UserRoles.Any(r => r.CompanyId == company.Id && r.Role == Role.CompanyAdmin) && x.Status != UserStatus.Deleted).ToList();
            accounts.ForEach(x => x.Status = UserStatus.Deleted);
        }
        else
        {
            var account = Context.Users.FirstOrDefault(a => a.StripeId == model.Id && a.Status != UserStatus.Deleted);
            if (account != null)
            {
                account.Status = UserStatus.Deleted;
                account.StripeId = null;
            }
        }

        Context.SaveChanges();

        return ServiceResult.AsSuccess();
    }

}
