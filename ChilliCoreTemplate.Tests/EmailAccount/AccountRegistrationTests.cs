using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Service;
using ChilliCoreTemplate.Models.EmailAccount;
using ChilliCoreTemplate.Service.EmailAccount;
using ChilliSource.Core.Extensions;
using ChilliSource.Cloud.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace ChilliCoreTemplate.Tests.EmailAccount;

public class AccountRegistrationTests : IDisposable
{
    private readonly AccountServiceHarness _h = new();

    public void Dispose() => _h.Dispose();

    private static RegistrationViewModel Registration(string email, Role role = Role.User, string companyName = null) => new()
    {
        Email = email,
        FirstName = "New",
        LastName = "Person",
        Password = AccountServiceHarness.Password,
        Roles = role,
        CompanyName = companyName,
    };

    [Fact(Skip = AccountServiceHarness.SkipUntilMapster)]
    public void Create_NewEmail_RegistersUserWithPasswordAndSendsWelcomeEmail()
    {
        var result = _h.Service().Create(Registration("new@example.com"));

        Assert.True(result.Success, result.Error);
        var user = _h.Reload(result.Result.UserId);
        Assert.Equal(UserStatus.Registered, user.Status);
        Assert.True(user.ConfirmPassword(AccountServiceHarness.Password, _h.Config.ProjectId.Value));
        Assert.Contains(user.Tokens, t => t.Type == UserTokenType.Activate && t.Expiry > DateTime.UtcNow.AddDays(13));
        Assert.Equal(Role.User, Assert.Single(user.UserRoles).Role);
        Assert.True(_h.Email.WasSent(RazorTemplates.WelcomeEmail, "new@example.com"));
    }

    [Fact]
    public void Create_EmailAlreadyRegistered_FailsAndSendsAlreadyRegisteredEmail()
    {
        _h.AddUser("taken@example.com");

        var result = _h.Service().Create(Registration("taken@example.com"));

        Assert.False(result.Success);
        Assert.Equal("Already registered", result.Error);
        Assert.Single(_h.Context.Users);
        Assert.True(_h.Email.WasSent(RazorTemplates.AccountAlreadyRegistered, "taken@example.com"));
        Assert.False(_h.Email.WasSent(RazorTemplates.WelcomeEmail, "taken@example.com"));
    }

    [Fact(Skip = AccountServiceHarness.SkipUntilMapster)]
    public void Create_EmailOfDeletedAccount_ReusesTheAccount()
    {
        var deleted = _h.AddUser("back@example.com", status: UserStatus.Deleted, password: "Old-password-1");

        var result = _h.Service().Create(Registration("back@example.com"));

        Assert.True(result.Success, result.Error);
        Assert.Equal(deleted.Id, result.Result.UserId);
        var user = _h.Reload(deleted.Id);
        Assert.Equal(UserStatus.Registered, user.Status);
        Assert.True(user.ConfirmPassword(AccountServiceHarness.Password, _h.Config.ProjectId.Value));
    }

    [Fact(Skip = AccountServiceHarness.SkipUntilMapster)]
    public void Create_OneTimePasswordConfirmation_SendsCodeInsteadOfWelcomeEmail()
    {
        using var h = new AccountServiceHarness(new Dictionary<string, string>
        {
            ["ProjectSettings:Base:UserConfirmationMethod"] = nameof(UserConfirmationMethod.OneTimePassword)
        });

        var result = h.Service().Create(Registration("otp@example.com"));

        Assert.True(result.Success, result.Error);
        var user = h.Reload(result.Result.UserId);
        Assert.Contains(user.Tokens, t => t.Type == UserTokenType.OneTimePassword);
        Assert.DoesNotContain(user.Tokens, t => t.Type == UserTokenType.Activate);
        Assert.True(h.Email.WasSent(RazorTemplates.OneTimePassword, "otp@example.com"));
        Assert.False(h.Email.WasSent(RazorTemplates.WelcomeEmail, "otp@example.com"));
    }

    [Fact(Skip = AccountServiceHarness.SkipUntilMapster)]
    public void Create_CompanyRoleWithCompanyName_CreatesTheCompany()
    {
        var result = _h.Service().Create(Registration("owner@example.com", Role.CompanyAdmin, companyName: "New Co"));

        Assert.True(result.Success, result.Error);
        var company = Assert.Single(_h.Context.Companies);
        Assert.Equal("New Co", company.Name);
        var role = Assert.Single(_h.Reload(result.Result.UserId).UserRoles);
        Assert.Equal(Role.CompanyAdmin, role.Role);
        Assert.Equal(company.Id, role.CompanyId);
    }

    [Fact(Skip = AccountServiceHarness.SkipUntilMapster)]
    public void Create_CompanyRoleWithoutCompany_Fails()
    {
        var result = _h.Service().Create(Registration("nocompany@example.com", Role.CompanyUser));

        Assert.False(result.Success);
        Assert.Empty(_h.Context.Companies);
        Assert.Null(_h.Reload(1));
    }

    [Fact]
    public void CreateOrGet_ExistingEmail_ReturnsTheExistingUser()
    {
        var existing = _h.AddUser("exists@example.com");

        var result = _h.Service().CreateOrGet(Registration("exists@example.com"));

        Assert.True(result.Success, result.Error);
        Assert.Equal(existing.Id, result.Result.Id);
        Assert.Single(_h.Context.Users);
        Assert.Empty(_h.Email.Sent);
    }

    [Fact]
    public void Activate_ValidToken_ActivatesAndShortensTheToken()
    {
        var user = _h.AddUser("activate@example.com", status: UserStatus.Registered);
        var svc = _h.Service();
        var token = svc.Token_Add(user, UserTokenType.Activate, TimeSpan.FromDays(14));
        _h.Context.SaveChanges();

        var result = svc.Activate(new UserTokenModel { Email = user.Email, Token = token.ToShortGuid().ToString() });

        Assert.True(result.Success, result.Error);
        var reloaded = _h.Reload(user.Id);
        Assert.Equal(UserStatus.Activated, reloaded.Status);
        Assert.NotNull(reloaded.ActivatedDate);
        // Kept alive for two minutes so a double-clicked activation link still works.
        Assert.True(reloaded.Tokens.Single().Expiry <= DateTime.UtcNow.AddMinutes(2));
    }

    [Fact]
    public void Activate_ExpiredToken_Fails()
    {
        var user = _h.AddUser("expired@example.com", status: UserStatus.Registered);
        var svc = _h.Service();
        var token = svc.Token_Add(user, UserTokenType.Activate, TimeSpan.FromDays(14));
        user.Tokens.Single().Expiry = DateTime.UtcNow.AddMinutes(-1);
        _h.Context.SaveChanges();

        var result = svc.Activate(new UserTokenModel { Email = user.Email, Token = token.ToShortGuid().ToString() });

        Assert.False(result.Success);
        Assert.Equal("Token is invalid or has expired", result.Error);
        Assert.Equal(UserStatus.Registered, _h.Reload(user.Id).Status);
    }

    [Fact]
    public void Update_Status_AnonymousToRegistered_SendsWelcomeEmailWithActivationToken()
    {
        var user = _h.AddUser("anon@example.com", status: UserStatus.Anonymous);

        var result = _h.Service().Update_Status(user.Id, UserStatus.Registered);

        Assert.True(result.Success, result.Error);
        var reloaded = _h.Reload(user.Id);
        Assert.Equal(UserStatus.Registered, reloaded.Status);
        Assert.Contains(reloaded.Tokens, t => t.Type == UserTokenType.Activate);
        Assert.True(_h.Email.WasSent(RazorTemplates.WelcomeEmail, "anon@example.com"));
    }
}
