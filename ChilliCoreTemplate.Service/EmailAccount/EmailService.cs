using AutoMapper;
using ChilliCoreTemplate.Data;
using ChilliCoreTemplate.Data.EmailAccount;
using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Models.Aws;
using ChilliCoreTemplate.Models.EmailAccount;
using ChilliSource.Cloud.Core;
using ChilliSource.Cloud.Core.LinqMapper;
using ChilliSource.Cloud.Web.MVC;
using ChilliSource.Core.Extensions;
using DataTables.AspNet.Core;
using LazyCache;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.DependencyInjection;
using Polly;
using Polly.Retry;
using RestSharp;
using Serilog;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Principal;
using System.Threading;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Service.EmailAccount;

public static  class EmailServiceHelpers
{
    public static void LinqMapperConfigure()
    {
        LinqMapper.CreateMap<Email, EmailSummaryModel>();
    }

    public static void SetConfigProperties(IEmailTemplateDataModel model, ProjectSettings config, string userEmail)
    {
        model.UserEmail = userEmail;

        if (String.IsNullOrEmpty(model.Site)) model.Site = config.ProjectDisplayName;
        if (String.IsNullOrEmpty(model.Email)) model.Email = config.EmailTemplate.Email;
        if (String.IsNullOrEmpty(model.CompanyName)) model.CompanyName = config.ProjectDisplayName;
        if (String.IsNullOrEmpty(model.PublicUrl)) model.PublicUrl = config.PublicUrl;
    }
}

public class EmailService(IPrincipal user, DataContext context, ProjectSettings config, IFileStorage fileStorage, IWebHostEnvironment environment, IMapper mapper, ITemplateViewRenderer templateViewRenderer, FileStoragePath fileStoragePath, IAppCache cache)
    : BaseService(user, context, config, fileStorage, environment, mapper)
{
    private readonly ITemplateViewRenderer _templateViewRenderer = templateViewRenderer;
    private readonly FileStoragePath _fileStoragePath = fileStoragePath;
    private readonly IAppCache _cache = cache;

    internal static Guid FakeTrackingId => new("D547C67A-EB4D-4EA9-AF51-077E1389FECB");

    // Template ids only change when code is deployed, which clears the in-memory cache. The expiry
    // picks up a new template whose first email is sent after the list was cached.
    private static readonly MemoryCacheEntryOptions TemplateIdsCachePolicy = new() { AbsoluteExpirationRelativeToNow = TimeSpan.FromDays(1) };

    private List<string> TemplateIds() => _cache.GetOrAdd("EmailService.TemplateIds",
        () => Context.Emails.Select(x => x.TemplateId).Distinct().ToList().OrderBy(x => x).ToList(),
        TemplateIdsCachePolicy);

    public ServiceResult<EmailListModel> List(int? userId)
    {
        var model = new EmailListModel
        {
            UserId = userId,
            TemplateList = TemplateIds().ToSelectList()
        };
        return ServiceResult<EmailListModel>.AsSuccess(model);
    }

    public ServiceResult<EmailViewModel> Email_Get(int id)
    {
        var email = Context.Emails.FirstOrDefault(e => e.Id == id);
        var model = _mapper.Map<EmailViewModel>(email);
        model.Data = EmailDataStorage.Read(this._fileStorage.GetContent(email.Model));
        model.Data.Attachments.ForEach(x => model.Attachments.Add(x.FileName, _fileStoragePath.GetPreSignedUrl(x.Path)));

        return ServiceResult<EmailViewModel>.AsSuccess(model);
    }

    public PagedList<EmailSummaryModel> Search(IDataTablesRequest model, DateTime dateFrom, DateTime dateTo, int? userId)
    {
        dateFrom = dateFrom.FromUserTimezone();
        dateTo = dateTo.FromUserTimezone().Add(new TimeSpan(23, 59, 59));
        var templateQuery = model.Columns.First(c => c.Field == "templateId").Search.Value;
        var templateQueryHash = String.IsNullOrEmpty(templateQuery) ? 0 : templateQuery.GetIndependentHashCode();
        var isOpenedValue = model.Columns.First(c => c.Field == "isOpened").Search.Value;
        bool? isOpened = String.IsNullOrEmpty(isOpenedValue) ? null : bool.Parse(isOpenedValue).ToNullable<bool>();
        var isClickedValue = model.Columns.First(c => c.Field == "isClicked").Search.Value;
        bool? isClicked = String.IsNullOrEmpty(isClickedValue) ? null : bool.Parse(isClickedValue).ToNullable<bool>();

        var query = Context.Emails
                .Where(e => e.DateQueued > dateFrom && e.DateQueued < dateTo);

        if (userId.HasValue) query = query.Where(e => e.UserId == userId.Value);
        if (!String.IsNullOrEmpty(model.Search.Value)) query = query.Where(e => e.Recipient.Contains(model.Search.Value));
        if (templateQueryHash != 0) query = query.Where(e => e.TemplateIdHash == templateQueryHash);
        if (isOpened != null) query = query.Where(e => e.IsOpened == isOpened);
        if (isClicked != null) query = query.Where(e => e.IsClicked == isClicked);

        IOrderedQueryable<Email> queryOrdered = null;
        var sortColumn = model.Columns.FirstOrDefault(c => c.Sort != null);
        if (sortColumn == null || sortColumn.Field == "dateQueuedDisplay")
        {
            queryOrdered = sortColumn?.Sort?.Direction == SortDirection.Ascending
                ? query.OrderBy(e => e.DateQueued)
                : query.OrderByDescending(e => e.DateQueued);
        }
        else
        {
            if (sortColumn.Field == "recipient")
            {
                queryOrdered = sortColumn.Sort.Direction == SortDirection.Ascending
                    ? query.OrderBy(e => e.Recipient)
                    : query.OrderByDescending(e => e.Recipient);
            }
            else if (sortColumn.Field == "isSent")
            {
                queryOrdered = sortColumn.Sort.Direction == SortDirection.Ascending
                    ? query.OrderBy(e => e.IsSent)
                    : query.OrderByDescending(e => e.IsSent);
            }
        }

        return queryOrdered
            .Materialize<Email, EmailSummaryModel>()
            .ToPagedList(model.Start / model.Length + 1, model.Length);
    }

    public int Count()
    {
        return Context.Emails.Count();
    }

    public ServiceResult<EmailViewModel> Email_Resend(int id)
    {
        var email = Context.Emails.FirstOrDefault(e => e.Id == id);
        email.IsSent = false;
        email.IsOpened = false;
        email.IsClicked = false;
        Context.SaveChanges();

        return ServiceResult<EmailViewModel>.AsSuccess(_mapper.Map<EmailViewModel>(email));
    }

    internal ServiceResult<EmailViewModel> Email_Preview<T>(EmailPreviewItemModel email) where T : class
    {
        var templateModel = new RazorTemplateDataModel<T>(email.Data as T);
        templateModel.TemplateId = email.Template.Id();
        templateModel.TrackingId = FakeTrackingId.ToShortGuid();
        templateModel.CompanyId = email.CompanyId;
        templateModel.CompanyName = email.CompanyName;
        templateModel.Logo = email.CompanyLogo;
        EmailServiceHelpers.SetConfigProperties(templateModel, _config, _config.AdminEmail);

        return Email_Preview_Render(email.Template, templateModel, email.From, email.ReplyTo);
    }

    private ServiceResult<EmailViewModel> Email_Preview_Render(RazorTemplate template, IEmailTemplateDataModel templateModel, EmailData_Address from, EmailData_Address replyTo)
    {
        var html = TaskHelper.GetResultSafeSync(() => _templateViewRenderer.RenderAsync(template.TemplateName, templateModel));

        html = TaskHelper.GetResultSafeSync(() => MjmlToHtmlHelper.RenderAsync(html));

        var data = new EmailData.Builder()
                    .To("fake@example.com")
                    .From(from ?? _config.MailSettings.From)
                    .ReplyTo(replyTo ?? _config.MailSettings.From)
                    .Subject(templateModel.Subject)
                    .Html(html)
                    .Build();

        return ServiceResult<EmailViewModel>.AsSuccess(new EmailViewModel
        {
            TemplateName = template.Id(),
            Data = data
        });
    }


    public ServiceResult<EmailPreviewModel> Email_Preview()
    {
        var model = new EmailPreviewModel
        {
            Emails = new List<EmailPreviewItemModel>
            {
                new EmailPreviewItemModel
                {
                    Template = RazorTemplates.AccountAlreadyRegistered,
                    Data = _config.AdminEmail
                },
                new EmailPreviewItemModel
                {
                    Template = RazorTemplates.AccountNotRegistered,
                    Data = _config.AdminEmail
                },
                new EmailPreviewItemModel
                {
                    Template = RazorTemplates.InviteUser,
                    Data = new InviteEditModel
                    {
                        Email = _config.AdminEmail,
                        FirstName = "Jim",
                        LastName = "Smith",
                        InviteRole = new InviteRoleViewModel { Role = Role.CompanyAdmin },
                        Token = "ABC123",
                        Inviter = "Lisa Dodgy"
                    }
                },
                new EmailPreviewItemModel
                {
                    Template = RazorTemplates.PasswordChanged,
                    Data = new AccountViewModel { FirstName = "Jim" }
                },
                new EmailPreviewItemModel
                {
                    Template = RazorTemplates.VerificationReminder,
                    Data = new RegistrationCompleteViewModel { Email = _config.AdminEmail, FirstName = "Jim", Token = "ABC123" }
                },
                new EmailPreviewItemModel
                {
                    Template = RazorTemplates.ResetPassword,
                    Data = new ResetPasswordRequestModel { Email = _config.AdminEmail, Token = Guid.NewGuid().ToShortGuid().ToString() }
                },
                new EmailPreviewItemModel
                {
                    Template = RazorTemplates.WelcomeEmail,
                    Data =  new RegistrationCompleteViewModel
                    {
                        FirstName = "Developer",
                        Email = _config.AdminEmail,
                        Token = "ABC123"
                    }
                },
                new EmailPreviewItemModel
                {
                    Template = RazorTemplates.MasterCompany_NewRegistration,
                    EmailName = "Master company - new company created",
                    Data = new AccountViewModel
                    {
                        FirstName = "Fred",
                        LastName = "Feline",
                        Email = "fred@example.com",
                        UserRoles = new List<UserRoleModel>
                        {
                            new() { CompanyName = "Fred Company" }
                        }
                    }
                },
            }
        };
        model.EmailList = model.Emails.ToSelectList(v => (int?)model.Emails.IndexOf(v), t => String.IsNullOrEmpty(t.EmailName) ? t.Template.Id().SplitByUppercase() : t.EmailName);

        return ServiceResult<EmailPreviewModel>.AsSuccess(model);
    }

    public ServiceResult<EmailViewModel> Email_Preview(EmailPreviewModel model)
    {
        var email = Email_Preview().Result.Emails[model.Id.Value];

        if (email.Template == RazorTemplates.AccountAlreadyRegistered || email.Template == RazorTemplates.AccountNotRegistered)
        {
            email.Data = model.Data.FromJson<string>();
            return Email_Preview<string>(email);
        }
        else if (email.Template == RazorTemplates.InviteUser)
        {
            email.Data = model.Data.FromJson<InviteEditModel>();
            return Email_Preview<InviteEditModel>(email);
        }
        else if (email.Template == RazorTemplates.PasswordChanged || email.Template == RazorTemplates.MasterCompany_NewRegistration)
        {
            email.Data = model.Data.FromJson<AccountViewModel>();
            return Email_Preview<AccountViewModel>(email);
        }
        else if (email.Template == RazorTemplates.ResetPassword)
        {
            email.Data = model.Data.FromJson<ResetPasswordRequestModel>();
            return Email_Preview<ResetPasswordRequestModel>(email);
        }
        else if (email.Template == RazorTemplates.VerificationReminder || email.Template == RazorTemplates.WelcomeEmail)
        {
            email.Data = model.Data.FromJson<RegistrationCompleteViewModel>();
            return Email_Preview<RegistrationCompleteViewModel>(email);
        }

        return ServiceResult<EmailViewModel>.AsError("Template not found");
    }

}

public class EmailQueueService(IPrincipal user, DataContext context, IBackgroundTaskQueue backgroundTaskQueue, ProjectSettings config) : Service<DataContext>(user, context)
{
    private readonly IBackgroundTaskQueue _backgroundTaskQueue = backgroundTaskQueue;
    private readonly ProjectSettings _config = config;

    public bool IsApi { get; set; }

    public void QueueUserMail(RazorTemplate template, string email, IEmailTemplateDataModel model, IEnumerable<IEmailAttachment> attachments = null, EmailData_Address replyTo = null, EmailData_Address from = null, List<EmailData_Address> bcc = null)
    {
        if (from == null) from = new EmailData_Address(_config.EmailTemplate.Email, $"{User.UserData().Name} via {_config.ProjectDisplayName}");
        if (replyTo == null) replyTo = new EmailData_Address(User.UserData().Email);

        QueueMail(template, email, model, attachments, replyTo, from, bcc);
    }

    public void QueueUserMail(RazorTemplate template, string userName, string userEmail, string email, IEmailTemplateDataModel model, IEnumerable<IEmailAttachment> attachments = null, List<EmailData_Address> bcc = null)
    {
        var from = new EmailData_Address(_config.EmailTemplate.Email, $"{userName} via {_config.ProjectDisplayName}");
        var replyTo = new EmailData_Address(userEmail);

        QueueMail(template, email, model, attachments, replyTo, from, bcc);
    }

    public void QueueMail(RazorTemplate template, string email, IEmailTemplateDataModel model, IEnumerable<IEmailAttachment> attachments = null, EmailData_Address replyTo = null, EmailData_Address from = null, List<EmailData_Address> bcc = null, List<string> cc = null)
    {
        EmailServiceHelpers.SetConfigProperties(model, _config, email);
        model.IsApi = this.IsApi;

        List<IEmailAttachment> memoryAttachments = new List<IEmailAttachment>();

        if (attachments != null)
        {
            foreach (var a in attachments)
            {
                memoryAttachments.Add(a.CopyStreamToMemory());
            }
        }

        var item = new EmailQueueItem<IEmailTemplateDataModel>.Builder()
                .To(email)
                .Subject(model.Subject)
                .UseData(model)
                .UseTemplate(template)
                .ForUser(model.UserId)
                .ReplyTo(replyTo)
                .From(from)
                .Cc(cc)
                .Bcc(bcc)
                .Attachments(memoryAttachments)
                .Build();

        //Email generation and persistence happens in the background, so we can return to the caller immediately
        _backgroundTaskQueue.QueueBackgroundWorkItem(async (ct) => await QueueMail(item));
    }

    private static async Task QueueMail(EmailQueueItem<IEmailTemplateDataModel> item)
    {
        using (var scope = ScopeContextFactory.Instance.CreateScope())
        {
            var emailQueue = scope.ServiceProvider.GetRequiredService<IEmailQueue>();
            await emailQueue.Enqueue(item);
        }
    }

    /// <summary>
    /// Donn't send email if it has already been set recently (defaults to 1 week)
    /// </summary>
    public void QueueMail_Distinct(RazorTemplate template, string email, IEmailTemplateDataModel model, TimeSpan? span = null)
    {
        if (span == null) span = new TimeSpan(7, 0, 0, 0);

        var oneWeekAgo = DateTime.UtcNow.AddTicks(span.Value.Ticks * -1);
        var emailId = new Email(template);
        if (!Context.Emails.Any(e => e.Recipient == email && e.DateQueued > oneWeekAgo && e.TemplateIdHash == emailId.TemplateIdHash && e.TemplateId == emailId.TemplateId))
        {
            QueueMail(template, email, model);
        };
    }
}

public partial class AccountService
{
    public void Email_Open(ShortGuid id)
    {
        var email = Context.Emails.FirstOrDefault(e => e.TrackingId == id.Guid);

        if (email != null)
        {
            email.OpenCount++;
            if (!email.IsOpened)
            {
                email.IsDelivered = true;
                email.IsOpened = true;
                email.Error = null;
                email.OpenDate = DateTime.UtcNow;
            }
            Context.SaveChanges();
        }
    }

    public ServiceResult Email_Clicked(ShortGuid id)
    {
        if (id.Guid == EmailService.FakeTrackingId) return ServiceResult.AsSuccess();

        var email = Context.Emails.FirstOrDefault(e => e.TrackingId == id.Guid);

        if (email != null)
        {
            email.ClickCount++;
            if (!email.IsClicked)
            {
                email.IsDelivered = true;
                email.IsOpened = true;
                email.IsClicked = true;
                email.Error = null;
                email.ClickDate = DateTime.UtcNow;
            }
            Context.SaveChanges();
            return ServiceResult.AsSuccess();
        }
        return ServiceResult.AsError();
    }

    public ServiceResult<EmailUnsubscribeModel> Email_GetForUnsubscribe(Guid trackingId)
    {
        var record = Context.Emails
            .Where(e => e.TrackingId == trackingId)
            .Materialize<Email, EmailUnsubscribeModel>()
            .FirstOrDefault();

        if (record == null) return ServiceResult<EmailUnsubscribeModel>.AsError("Email not found");

        return ServiceResult<EmailUnsubscribeModel>.AsSuccess(record);
    }

    public ServiceResult<EmailUnsubscribeModel> Email_Unsubscribe(EmailUnsubscribeModel model)
    {
        var record = Context.Emails
            .FirstOrDefault(e => e.TrackingId == model.Id.Guid);

        if (record != null && !record.IsUnsubscribed)
        {
            record.IsUnsubscribed = true;
            record.UnsubscribeDate = DateTime.UtcNow;
            Context.SaveChanges();

            if (record.UserId.HasValue)
            {
                if (!Context.EmailUsers.Any(x => x.UserId == record.UserId && x.TemplateIdHash == record.TemplateIdHash && x.TemplateId == record.TemplateId && x.IsUnsubscribed))
                {
                    Context.EmailUsers.Add(new EmailUser
                    {
                        UserId = record.UserId.Value,
                        TemplateId = record.TemplateId,
                        TemplateIdHash = record.TemplateIdHash,
                        IsUnsubscribed = true,
                        UnsubscribeDate = DateTime.UtcNow,
                        Reason = model.Reason,
                        ReasonOther = model.ReasonOther
                    });
                    Context.SaveChanges();
                }
            }
        }
        return ServiceResult<EmailUnsubscribeModel>.AsSuccess(model);
    }

    public async Task Email_Notification(SnsMessage model)
    {
        switch (model.Type)
        {
            case "Notification":
                try
                {
                    var notification = model.Message.FromJson<SnsNotification>();

                    //Ignore events for mail sent by another identity (eg another app sharing the SES account or SNS topic)
                    if (notification.Mail != null && !notification.Mail.ConfirmCallerIdentity(_config.AwsSes?.IAM))
                        break;

                    switch (notification.GetNotificationType())
                    {
                        case "Bounce":
                            await Email_ProcessBounceNotification(notification);
                            break;
                        case "Delivery":
                            await Email_ProcessDeliveryNotification(notification);
                            break;
                        case "Complaint":
                            await Email_ProcessComplaintNotification(notification);
                            break;
                        default:
                            Log.Error("Unknown SNS notification type: {Type}", notification.GetNotificationType());
                            break;
                    }
                }
                catch (Exception ex)
                {
                    ex.LogException();
                    Log.Error("Error processing SNS notification: {Message}", model.ToJson());
                }
                break;
            case "SubscriptionConfirmation":
                var client = new RestClient();
                var request = new RestRequest(model.SubscribeURL);
                var result = await client.ExecuteGetAsync(request);
                break;
            default:
                Log.Error("Unknown SNS message type: {Type}", model.Type);
                break;
        }
    }

    private async Task Email_ProcessBounceNotification(SnsNotification notification)
    {
        var types = new List<BounceType> { BounceType.Permanent, BounceType.Transient };
        var messageId = notification.Mail.MessageId;
        if (!String.IsNullOrEmpty(messageId) && types.Contains(notification.Bounce.BounceType) && notification.Bounce.BouncedRecipients != null)
        {
            foreach (var recipient in notification.Bounce.BouncedRecipients)
            {
                var hash = CommonLibrary.CalculateHash(messageId);
                var email = await Context.Emails.Where(x => x.MessageIdHash == hash && x.MessageId == messageId && x.IsSent && !x.IsDelivered && !x.IsOpened && x.Error == null).FirstOrDefaultAsync();
                if (email != null)
                {
                    email.Error = recipient.DiagnosticCode;
                    if (notification.Bounce.BounceType == BounceType.Permanent)
                    {
                        Email_Unsubscribe(new EmailUnsubscribeModel
                        {
                            Id = email.TrackingId,
                            Reason = EmailUnsubscribeReason.Bounce,
                            ReasonOther = $"AWS SES - Not deliverable - {notification.Bounce.BounceSubType.GetDescription()}"
                        });
                    }
                }
                break;
            }
            await Context.SaveChangesAsync();
        }
    }

    private async Task Email_ProcessDeliveryNotification(SnsNotification notification)
    {
        var messageId = notification.Mail?.MessageId;
        if (String.IsNullOrEmpty(messageId))
        {
            throw new Exception("SNS Delivery notification received with missing MessageId");
        }
        var email = await FindEmailByMessageIdAsync(messageId);
        if (email == null)
        {
            throw new Exception($"SNS Delivery: email record not found for MessageId {messageId}");
        }
        email.IsDelivered = true;
        await Context.SaveChangesAsync();
    }

    private async Task Email_ProcessComplaintNotification(SnsNotification notification)
    {
        var messageId = notification.Mail?.MessageId;
        if (String.IsNullOrEmpty(messageId))
        {
            throw new Exception("SNS Complaint notification received with missing MessageId");
        }
        var email = await FindEmailByMessageIdAsync(messageId, q => q.Include(x => x.User));
        if (email == null)
        {
            throw new Exception($"SNS Complaint: email record not found for MessageId {messageId}");
        }

        var model = new ComplaintEmailModel
        {
            User = email.User == null ? null : new UserBasicModel { Id = email.UserId.Value, Email = email.User.Email, Name = email.User.FullName },
            Email = notification.Complaint?.ComplainedRecipients?.FirstOrDefault()?.EmailAddress ?? email.Recipient,
            Reason = notification.Complaint?.ComplaintSubType ?? notification.Complaint?.ComplaintFeedbackType
        };
        _email.QueueMail(RazorTemplates.EmailComplaint, _config.AdminEmail, new RazorTemplateDataModel<ComplaintEmailModel>(model));

        if (email.User != null)
        {
            Email_Unsubscribe(new EmailUnsubscribeModel
            {
                Id = email.TrackingId,
                Reason = EmailUnsubscribeReason.Other,
                ReasonOther = $"AWS SES - {model.Reason}"
            });

            await Activity_AddAsync(Context, new UserActivity { UserId = email.UserId.Value, ActivityType = ActivityType.Delete, EntityId = email.UserId.Value, EntityType = EntityType.Email, JsonData = notification.ToJson() });
        }
        await Context.SaveChangesAsync();
    }

    // A delivery or complaint SNS notification can arrive before the send's MessageId is saved. Retry the lookup a few times so a late-committing record is still matched.
    private static readonly ResiliencePipeline<Email> _findEmailRetryPipeline = new ResiliencePipelineBuilder<Email>()
        .AddRetry(new RetryStrategyOptions<Email>
        {
            ShouldHandle = new PredicateBuilder<Email>().HandleResult(e => e == null),
            MaxRetryAttempts = 3,
            Delay = TimeSpan.FromMilliseconds(1000),
            BackoffType = DelayBackoffType.Linear
        })
        .Build();

    private async Task<Email> FindEmailByMessageIdAsync(string messageId, Func<IQueryable<Email>, IQueryable<Email>> configure = null)
    {
        var hash = CommonLibrary.CalculateHash(messageId);
        IQueryable<Email> query = Context.Emails.Where(x => x.MessageIdHash == hash && x.MessageId == messageId);
        if (configure != null) query = configure(query);
        return await _findEmailRetryPipeline.ExecuteAsync(async ct => await query.FirstOrDefaultAsync(ct), CancellationToken.None);
    }

}
