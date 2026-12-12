using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Service;
using ChilliCoreTemplate.Models.EmailAccount;
using ChilliCoreTemplate.Service.EmailAccount;
using ChilliSource.Cloud.Core;
using ChilliSource.Core.Extensions;
using System;
using System.Linq;
using Xunit;

namespace ChilliCoreTemplate.Tests.EmailAccount;

public class AccountLoginTests : IDisposable
{
    private const string LoginError = "You entered an incorrect email or password";

    private readonly AccountServiceHarness _h = new();
    private UserDataPrincipal _loggedIn;

    public void Dispose() => _h.Dispose();

    private ServiceResult<UserDataPrincipal> Login(string email, string password = AccountServiceHarness.Password)
        => _h.Service().Login(new SessionEditModel { Email = email, Password = password }, p => _loggedIn = p);

    [Fact]
    public void Login_CorrectPassword_SignsInAndRecordsTheLogin()
    {
        var user = _h.AddUser("user@example.com");
        user.NumOfRetries = 2;
        _h.Context.SaveChanges();

        var result = Login("user@example.com");

        Assert.True(result.Success, result.Error);
        Assert.Equal(user.Id, _loggedIn.UserData.UserId);
        var reloaded = _h.Reload(user.Id);
        Assert.Equal(0, reloaded.NumOfRetries);
        Assert.Equal(1, reloaded.LoginCount);
        Assert.NotNull(reloaded.LastLoginDate);
    }

    [Fact]
    public void Login_WrongPassword_FailsAndCountsTheRetry()
    {
        var user = _h.AddUser("user@example.com");

        var result = Login("user@example.com", "Wrong-password-1");

        Assert.False(result.Success);
        Assert.Equal(LoginError, result.Error);
        Assert.Null(_loggedIn);
        Assert.Equal(1, _h.Reload(user.Id).NumOfRetries);
    }

    [Fact]
    public void Login_AfterThreeRecentFailures_IsRefusedEvenWithTheRightPassword()
    {
        var user = _h.AddUser("user@example.com");
        user.NumOfRetries = 3;
        user.LastRetryDate = DateTime.UtcNow.AddMinutes(-1);
        _h.Context.SaveChanges();

        var result = Login("user@example.com");

        Assert.False(result.Success);
        Assert.Equal(LoginError, result.Error);
        Assert.Null(_loggedIn);
    }

    [Fact]
    public void Login_UnknownEmail_FailsWithTheSameErrorAndSendsNotRegisteredEmail()
    {
        var result = Login("nobody@example.com");

        Assert.False(result.Success);
        Assert.Equal(LoginError, result.Error);
        Assert.True(_h.Email.WasSent(RazorTemplates.AccountNotRegistered, "nobody@example.com"));
    }

    [Fact]
    public void Login_DeletedAccount_SendsAPasswordResetToReactivate()
    {
        _h.AddUser("gone@example.com", status: UserStatus.Deleted);

        var result = Login("gone@example.com");

        Assert.False(result.Success);
        Assert.Equal("We have sent you a forgot password email so you can reactivate your account.", result.Error);
        Assert.True(_h.Email.WasSent(RazorTemplates.ResetPassword, "gone@example.com"));
    }

    [Fact]
    public void Login_NoPasswordSet_SendsAPasswordReset()
    {
        _h.AddUser("nopassword@example.com", password: null);

        var result = Login("nopassword@example.com");

        Assert.False(result.Success);
        Assert.StartsWith("A password has not been set for this account.", result.Error);
        Assert.True(_h.Email.WasSent(RazorTemplates.ResetPassword, "nopassword@example.com"));
    }

    [Fact]
    public void Login_OnlyAnInvitation_ResendsTheInvite()
    {
        var company = _h.AddCompany();
        var user = _h.AddUser("invited@example.com", Role.CompanyUser, company, UserStatus.Registered, RoleStatus.Invited);

        var result = Login("invited@example.com");

        Assert.False(result.Success);
        Assert.StartsWith("We have resent your invitation email.", result.Error);
        Assert.True(_h.Email.WasSent(RazorTemplates.InviteUser, "invited@example.com"));
        Assert.Contains(_h.Reload(user.Id).Tokens, t => t.Type == UserTokenType.Invite);
    }

    [Fact]
    public void Login_AllCompaniesArchived_IsSuspended()
    {
        var company = _h.AddCompany(isDeleted: true);
        _h.AddUser("archived@example.com", Role.CompanyUser, company);

        var result = Login("archived@example.com");

        Assert.False(result.Success);
        Assert.Contains("temporarily suspended", result.Error);
        Assert.Null(_loggedIn);
    }

    [Fact]
    public void LoginWithToken_ValidToken_ActivatesAndCreatesASession()
    {
        var user = _h.AddUser("magic@example.com", status: UserStatus.Registered);
        var svc = _h.Service();
        var token = svc.Token_Add(user, UserTokenType.Login, TimeSpan.FromMinutes(15));
        _h.Context.SaveChanges();

        var result = svc.LoginWithToken(new UserTokenModel { Email = user.Email, Token = token.ToShortGuid().ToString() }, p => _loggedIn = p);

        Assert.True(result.Success, result.Error);
        Assert.Equal(user.Id, _loggedIn.UserData.UserId);
        Assert.Equal(UserStatus.Activated, _h.Reload(user.Id).Status);
        Assert.Single(_h.Context.UserSessions, s => s.UserId == user.Id);
    }

    [Fact]
    public void LoginWithCode_CodeWorksOnlyOnce()
    {
        var user = _h.AddUser("code@example.com");
        var svc = _h.Service();
        svc.Password_OneTime(user);
        var code = new OneTimePasswordModel(user.Tokens.Single(t => t.Type == UserTokenType.OneTimePassword).Token).Code;
        var model = new UserTokenModel { Email = user.Email, Token = code };

        var first = svc.LoginWithCode(model, p => _loggedIn = p);
        var second = _h.Service().LoginWithCode(model, p => { });

        Assert.True(first.Success, first.Error);
        Assert.Equal(user.Id, _loggedIn.UserData.UserId);
        Assert.False(second.Success);
        Assert.Equal("Code is invalid or has expired", second.Error);
    }
}
