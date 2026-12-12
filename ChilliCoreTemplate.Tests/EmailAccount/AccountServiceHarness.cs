using AutoMapper;
using ChilliCoreTemplate.Data;
using ChilliCoreTemplate.Data.EmailAccount;
using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Models.EmailAccount;
using ChilliCoreTemplate.Service;
using ChilliCoreTemplate.Service.EmailAccount;
using ChilliSource.Cloud.Core;
using LazyCache;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Principal;

namespace ChilliCoreTemplate.Tests.EmailAccount;

/// <summary>
/// Builds an AccountService over a fresh SQLite database. Emails are recorded rather than queued, SMS goes to a mocked
/// background queue, and file storage is mocked. Every service the harness creates shares one DataContext, so a test
/// can create users with one service and act as one of them with another.
/// </summary>
public sealed class AccountServiceHarness : IDisposable
{
    public const string Password = "Correct-horse-1";

    /// <summary>
    /// AutoMapper flattens User.FirstNameIndex (and the other *Index members) from the .NET 9+ Enumerable.Index()
    /// extension on FirstName, so maps into User throw. Remove the skips when the maps move to Mapster.
    /// </summary>
    public const string SkipUntilMapster = "Maps into User throw on .NET 10 until they move to Mapster";

    public DataContext Context { get; }
    public ProjectSettings Config { get; }
    public IMapper Mapper { get; }
    public RecordingEmailQueue Email { get; }
    public Mock<IBackgroundTaskQueue> SmsQueue { get; } = new();
    public Mock<IFileStorage> FileStorage { get; } = new();

    private readonly DbContextOptions<DataContext> _options;
    private readonly ServiceProvider _serviceProvider;

    public AccountServiceHarness(Dictionary<string, string> settings = null)
    {
        SqliteDatabaseFixture.ConfigureLinqMappers();

        _options = new SqliteDatabaseFixture().SetupInMemoryDatabase().Options;
        Context = new DataContext(_options);

        var values = new Dictionary<string, string>
        {
            ["ProjectSettings:Base:BaseUrl"] = "https://example.com",
            ["ProjectSettings:Base:PublicUrl"] = "https://example.com",
            ["ProjectSettings:Base:ProjectId"] = "0f1b3c39-6a52-4c0e-9a57-0d5d1a3c8b11",
            ["ProjectSettings:Base:ProjectName"] = "Test",
            ["ProjectSettings:Base:ProjectDisplayName"] = "Test",
            ["ProjectSettings:EmailTemplate:Email"] = "noreply@example.com",
        };
        foreach (var setting in settings ?? []) values[setting.Key] = setting.Value;
        Config = new ProjectSettings(new ConfigurationBuilder().AddInMemoryCollection(values).Build());

        Mapper = new Mapper(new MapperConfiguration(cfg => cfg.AddMaps(typeof(AutoMapperConfiguration).Assembly)));
        Email = new RecordingEmailQueue(Context, Config);

        // CreateNewAccountRoles saves a new company in its own scope.
        var services = new ServiceCollection();
        services.AddScoped(_ => new DataContext(_options));
        _serviceProvider = services.BuildServiceProvider();
    }

    /// <summary>An AccountService acting as <paramref name="user"/> (anonymous when null).</summary>
    public AccountService Service(IPrincipal user = null)
    {
        var session = new UserSessionService(Context, new CachingService(), Config,
            new UserKeyHelper(new EphemeralDataProtectionProvider(), Config), Mapper);
        var sms = new SmsService(user, Context, Config, SmsQueue.Object);

        return new AccountService(user, Context, session, sms, _serviceProvider, FileStorage.Object,
            templateViewRenderer: null, Config, Email, fileStoragePath: null, Mapper);
    }

    /// <summary>The principal a login as this user would produce.</summary>
    public UserDataPrincipal PrincipalFor(User user)
    {
        var loaded = Context.Users.Include(u => u.UserRoles).ThenInclude(r => r.Company).Single(u => u.Id == user.Id);
        return Service().CreatePrincipal(loaded, null);
    }

    public Company AddCompany(string name = "Acme", Company masterCompany = null, bool isDeleted = false)
    {
        var company = Company.CreateNew(name);
        company.MasterCompanyId = masterCompany?.Id;
        company.IsDeleted = isDeleted;
        Context.Companies.Add(company);
        Context.SaveChanges();
        return company;
    }

    /// <summary>Adds an activated user with <see cref="Password"/> and the given role.</summary>
    public User AddUser(string email, Role role = Role.User, Company company = null, UserStatus status = UserStatus.Activated,
        RoleStatus? roleStatus = null, string password = Password)
    {
        var user = new User
        {
            Guid = Guid.NewGuid(),
            Email = email,
            FirstName = "Test",
            LastName = email.Split('@')[0],
            Status = status,
            CreatedDate = DateTime.UtcNow.AddDays(-30),
            UpdatedDate = DateTime.UtcNow.AddDays(-30),
            UserRoles = [new UserRole { Role = role, CompanyId = company?.Id, Status = roleStatus, CreatedAt = DateTime.UtcNow }],
            Tokens = [],
        };
        if (password != null) user.SetPassword(password, Config.ProjectId.Value);
        Context.Users.Add(user);
        Context.SaveChanges();
        return user;
    }

    /// <summary>Reloads a user from the database, bypassing anything the context is tracking.</summary>
    public User Reload(int userId)
    {
        using var context = new DataContext(_options);
        return context.Users
            .Include(u => u.UserRoles)
            .Include(u => u.Tokens)
            .AsNoTracking()
            .SingleOrDefault(u => u.Id == userId);
    }

    public void Dispose()
    {
        _serviceProvider.Dispose();
        Context.Database.GetDbConnection().Dispose();
        Context.Dispose();
    }
}

/// <summary>Records each email instead of queueing it. QueueMail_Distinct still runs its database check first.</summary>
public class RecordingEmailQueue(DataContext context, ProjectSettings config)
    : EmailQueueService(null, context, new Mock<IBackgroundTaskQueue>().Object, config)
{
    public List<QueuedEmail> Sent { get; } = [];

    public override void QueueMail(RazorTemplate template, string email, IEmailTemplateDataModel model,
        IEnumerable<IEmailAttachment> attachments = null, EmailData_Address replyTo = null, EmailData_Address from = null,
        List<EmailData_Address> bcc = null, List<string> cc = null)
        => Sent.Add(new QueuedEmail(template, email, model));

    public bool WasSent(RazorTemplate template, string to) => Sent.Any(x => x.Template == template && x.To == to);
}

public record QueuedEmail(RazorTemplate Template, string To, IEmailTemplateDataModel Model);
