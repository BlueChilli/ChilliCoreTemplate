using ChilliCoreTemplate.Data.EmailAccount;
using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Service;
using ChilliCoreTemplate.Models.EmailAccount;
using ChilliCoreTemplate.Service.EmailAccount;
using ChilliSource.Core.Extensions;
using ChilliSource.Cloud.Core;
using System;
using System.Linq;
using Xunit;

namespace ChilliCoreTemplate.Tests.EmailAccount;

public class AccountPasswordTests : IDisposable
{
    private const string NewPassword = "Battery-staple-2";

    private readonly AccountServiceHarness _h = new();

    public void Dispose() => _h.Dispose();

    private bool HasPassword(int userId, string password) => _h.Reload(userId).ConfirmPassword(password, _h.Config.ProjectId.Value);

    private string AddPasswordToken(User user, TimeSpan? expiry = null)
    {
        var token = _h.Service().Token_Add(user, UserTokenType.Password, expiry ?? TimeSpan.FromHours(1));
        _h.Context.SaveChanges();
        return token.ToShortGuid().ToString();
    }

    [Fact]
    public void Password_ResetRequest_UserWithNoCompany_SendsResetEmail()
    {
        var user = _h.AddUser("user@example.com");

        var result = _h.Service().Password_ResetRequest("user@example.com");

        Assert.True(result.Success, result.Error);
        Assert.Contains(_h.Reload(user.Id).Tokens, t => t.Type == UserTokenType.Password);
        Assert.True(_h.Email.WasSent(RazorTemplates.ResetPassword, "user@example.com"));
    }

    [Fact]
    public void Password_ResetRequest_UserInALiveCompany_SendsResetEmail()
    {
        var company = _h.AddCompany();
        _h.AddUser("staff@example.com", Role.CompanyUser, company);

        var result = _h.Service().Password_ResetRequest("staff@example.com");

        Assert.True(result.Success, result.Error);
        Assert.True(_h.Email.WasSent(RazorTemplates.ResetPassword, "staff@example.com"));
    }

    [Fact]
    public void Password_ResetRequest_UserInAnArchivedCompany_IsRefused()
    {
        var company = _h.AddCompany(isDeleted: true);
        _h.AddUser("archived@example.com", Role.CompanyUser, company);

        var result = _h.Service().Password_ResetRequest("archived@example.com");

        Assert.False(result.Success);
        Assert.False(_h.Email.WasSent(RazorTemplates.ResetPassword, "archived@example.com"));
    }

    [Fact]
    public void Password_ResetRequest_UnknownEmail_Fails()
    {
        var result = _h.Service().Password_ResetRequest("nobody@example.com");

        Assert.False(result.Success);
        Assert.Equal("Email address not registered.", result.Error);
        Assert.Empty(_h.Email.Sent);
    }

    [Fact]
    public void Password_Reset_ValidToken_SetsThePasswordAndSendsPasswordChangedEmail()
    {
        var user = _h.AddUser("user@example.com");
        var token = AddPasswordToken(user);

        var result = _h.Service().Password_Reset(new ResetPasswordViewModel { Email = user.Email, Token = token, NewPassword = NewPassword });

        Assert.True(result.Success, result.Error);
        Assert.Equal(user.Id, result.Result);
        Assert.True(HasPassword(user.Id, NewPassword));
        Assert.True(_h.Email.WasSent(RazorTemplates.PasswordChanged, "user@example.com"));
    }

    [Fact]
    public void Password_Reset_DeletedAccount_ReactivatesIt()
    {
        var user = _h.AddUser("gone@example.com", status: UserStatus.Deleted);
        var token = AddPasswordToken(user);

        var result = _h.Service().Password_Reset(new ResetPasswordViewModel { Email = user.Email, Token = token, NewPassword = NewPassword });

        Assert.True(result.Success, result.Error);
        Assert.Equal(UserStatus.Activated, _h.Reload(user.Id).Status);
    }

    [Fact]
    public void Password_Reset_SamePassword_Fails()
    {
        var user = _h.AddUser("user@example.com");
        var token = AddPasswordToken(user);

        var result = _h.Service().Password_Reset(new ResetPasswordViewModel { Email = user.Email, Token = token, NewPassword = AccountServiceHarness.Password });

        Assert.False(result.Success);
        Assert.Equal("New password cannot be same as current password", result.Error);
    }

    [Fact]
    public void Password_Reset_ExpiredToken_Fails()
    {
        var user = _h.AddUser("user@example.com");
        var token = AddPasswordToken(user);
        user.Tokens.Single().Expiry = DateTime.UtcNow.AddMinutes(-1);
        _h.Context.SaveChanges();

        var result = _h.Service().Password_Reset(new ResetPasswordViewModel { Email = user.Email, Token = token, NewPassword = NewPassword });

        Assert.False(result.Success);
        Assert.True(HasPassword(user.Id, AccountServiceHarness.Password));
    }

    [Fact]
    public void Password_Change_WrongCurrentPassword_Fails()
    {
        var user = _h.AddUser("user@example.com");

        var result = _h.Service().Password_Change(new ChangePasswordViewModel { UserId = user.Id, CurrentPassword = "Wrong-password-1", NewPassword = NewPassword });

        Assert.False(result.Success);
        Assert.Equal("Current password is not correct", result.Error);
        Assert.True(HasPassword(user.Id, AccountServiceHarness.Password));
    }

    [Fact]
    public void Password_Change_CorrectCurrentPassword_SetsTheNewPassword()
    {
        var user = _h.AddUser("user@example.com");

        var result = _h.Service().Password_Change(new ChangePasswordViewModel { UserId = user.Id, CurrentPassword = AccountServiceHarness.Password, NewPassword = NewPassword });

        Assert.True(result.Success, result.Error);
        Assert.True(HasPassword(user.Id, NewPassword));
    }

    [Fact]
    public void Token_Add_UnexpiredToken_IsReusedAndExtended()
    {
        var user = _h.AddUser("user@example.com");
        var svc = _h.Service();

        var first = svc.Token_Add(user, UserTokenType.Password, TimeSpan.FromMinutes(10), null, out var firstWasExpired);
        _h.Context.SaveChanges(); // callers always save after Token_Add
        var second = svc.Token_Add(user, UserTokenType.Password, TimeSpan.FromHours(1), null, out var secondWasExpired);

        Assert.True(firstWasExpired);
        Assert.False(secondWasExpired);
        Assert.Equal(first, second);
        Assert.True(user.Tokens.Single().Expiry > DateTime.UtcNow.AddMinutes(50));
    }

    [Fact]
    public void Token_Add_TokenAboutToExpire_IsReplaced()
    {
        var user = _h.AddUser("user@example.com");
        var svc = _h.Service();
        var first = svc.Token_Add(user, UserTokenType.Password, TimeSpan.FromHours(1));
        _h.Context.SaveChanges();
        user.Tokens.Single().Expiry = DateTime.UtcNow.AddMinutes(1);

        var second = svc.Token_Add(user, UserTokenType.Password, TimeSpan.FromHours(1), null, out var wasExpired);

        Assert.True(wasExpired);
        Assert.NotEqual(first, second);
        Assert.Single(user.Tokens);
    }
}
