using ChilliCoreTemplate.Data.EmailAccount;
using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Models.EmailAccount;
using ChilliSource.Cloud.Core;
using ChilliSource.Core.Extensions;
using Stripe;
using System;
using System.Net.Http;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Service
{
    public partial class StripeService
    {

        public ServiceResult<Account> Account_Get(string id)
        {
            try
            {
                var service = new AccountService(_client);
                var response = service.Get(id);
                return ServiceResult<Account>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                if (!(ex is StripeException))
                {
                    ex.LogException();
                }
                return ServiceResult<Account>.AsError(ex.Message);
            }
        }

        /// <summary>The platform's own account (GET /v1/account). Stripe.net 40+ dropped AccountService.GetSelf, so this calls the endpoint directly.</summary>
        public virtual async Task<ServiceResult<Account>> Account_GetPlatform()
        {
            try
            {
                var response = await _client.RequestAsync<Account>(HttpMethod.Get, "/v1/account", null, null);
                return ServiceResult<Account>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                if (ex is not StripeException)
                {
                    ex.LogException();
                }
                return ServiceResult<Account>.AsError(ex.Message);
            }
        }

        /// <param name="custom">Project settings for the account, e.g. legal name, tax id, MCC, payout schedule or DebitNegativeBalances</param>
        public ServiceResult<Account> Account_Create(Company company, UserData user, bool isIndividual, Action<AccountCreateOptions> custom = null)
        {
            try
            {
                var service = new AccountService(_client);
                var account = new AccountCreateOptions
                {
                    Type = "express",
                    Country = company.Region,
                    Email = user.Email,
                    Capabilities = new AccountCapabilitiesOptions
                    {
                        CardPayments = new AccountCapabilitiesCardPaymentsOptions { Requested = false }, //TODO
                        Transfers = new AccountCapabilitiesTransfersOptions { Requested = true },
                    },
                    Company = new AccountCompanyOptions
                    {
                        //Name = company.LegalName,
                        //TaxId = company.Abn,
                        Address = new AddressOptions
                        {
                            Line1 = company.Street,
                            City = company.Suburb,
                            PostalCode = company.Postcode,
                            State = company.State,
                            Country = company.Region
                        }
                    },
                    BusinessProfile = new AccountBusinessProfileOptions
                    {
                        Name = company.Name,
                        ProductDescription = "Digital platform reseller - property documentation management", //TODO set as needed
                        //Mcc = "5815",
                        Url = company.Website
                    },
                    BusinessType = isIndividual ? "individual" : "company", //TODO determine if company/individual
                    Settings = new AccountSettingsOptions
                    {
                        Payouts = new AccountSettingsPayoutsOptions
                        {
                            Schedule = new AccountSettingsPayoutsScheduleOptions
                            {
                                DelayDays = AccountSettingsPayoutsScheduleDelayDays.Minimum,
                                Interval = "monthly",
                                MonthlyAnchor = 31
                            }
                        }
                    }
                };
                if (isIndividual)
                {
                    account.Individual = new AccountIndividualOptions
                    {
                        FirstName = user.FirstName,
                        LastName = user.LastName,
                        Email = user.Email
                        //Phone = CommonLibrary.PhoneFormat(user.Phone, user.Address.Region)
                    };
                }
                custom?.Invoke(account);
                var response = service.Create(account);
                return ServiceResult<Account>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                if (ex is StripeException stripeException)
                {
                    return ServiceResult<Account>.AsError($"{ex.Message} for {stripeException.StripeError.Param}");
                }
                ex.LogException();
                return ServiceResult<Account>.AsError(ex.Message);
            }
        }

        public ServiceResult<AccountLink> Account_Link(string id, string refreshUrl, string returnUrl, string type = "account_onboarding")
        {
            try
            {
                var service = new AccountLinkService(_client);
                var response = service.Create(new AccountLinkCreateOptions
                {
                    Account = id,
                    Type = type,
                    RefreshUrl = refreshUrl,
                    ReturnUrl = returnUrl
                });
                return ServiceResult<AccountLink>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                if (!(ex is StripeException))
                {
                    ex.LogException();
                }
                return ServiceResult<AccountLink>.AsError(ex.Message);
            }
        }

        public ServiceResult<LoginLink> Account_Login(string id)
        {
            try
            {
                var service = new AccountLoginLinkService(_client);
                var response = service.Create(id);
                return ServiceResult<LoginLink>.AsSuccess(response);
            }
            catch (Exception ex)
            {
                if (!(ex is StripeException))
                {
                    ex.LogException();
                }
                return ServiceResult<LoginLink>.AsError(ex.Message);
            }
        }

        public ServiceResult Account_Delete(string id)
        {
            try
            {
                var service = new AccountService(_client);
                var response = service.Delete(id);
                return ServiceResult.AsSuccess();
            }
            catch (Exception ex)
            {
                if (!(ex is StripeException))
                {
                    ex.LogException();
                }
                return ServiceResult.AsError(ex.Message);
            }
        }

        public async Task<ServiceResult> Account_DeleteAsync(string id)
        {
            try
            {
                var service = new AccountService(_client);
                await service.DeleteAsync(id);
                return ServiceResult.AsSuccess();
            }
            catch (Exception ex)
            {
                if (ex is not StripeException)
                {
                    ex.LogException();
                }
                return ServiceResult.AsError(ex.Message);
            }
        }
    }
}
