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

public class AccountInviteTests : IDisposable
{
    private readonly AccountServiceHarness _h = new();
    private readonly Company _company;
    private readonly AccountService _admin;

    public AccountInviteTests()
    {
        _company = _h.AddCompany("Acme");
        _admin = _h.Service(_h.PrincipalFor(_h.AddUser("admin@example.com", Role.Administrator)));
    }

    public void Dispose() => _h.Dispose();

    private InviteEditModel Invite(string email) => new()
    {
        Email = email,
        FirstName = "Invited",
        LastName = "Person",
        InviteRole = new InviteRoleViewModel { Role = Role.CompanyUser, CompanyId = _company.Id },
    };

    private string InviteToken(int userId) => _h.Reload(userId).Tokens.Single(t => t.Type == UserTokenType.Invite).Token.ToShortGuid().ToString();

    [Fact(Skip = AccountServiceHarness.SkipUntilMapster)]
    public void Invite_NewEmail_CreatesAnInvitedUserAndSendsTheInvite()
    {
        var result = _admin.Invite(Invite("new@example.com"), sendEmail: true);

        Assert.True(result.Success, result.Error);
        var user = _h.Reload(result.Result.Id);
        Assert.Equal(UserStatus.Registered, user.Status);
        Assert.NotNull(user.InvitedDate);
        var role = Assert.Single(user.UserRoles);
        Assert.Equal((Role.CompanyUser, _company.Id, RoleStatus.Invited), (role.Role, role.CompanyId, role.Status));
        Assert.Contains(user.Tokens, t => t.Type == UserTokenType.Invite && t.Expiry > DateTime.UtcNow.AddDays(6));

        var email = Assert.Single(_h.Email.Sent, x => x.Template == RazorTemplates.InviteUser);
        var data = ((RazorTemplateDataModel<InviteEditModel>)email.Model).Data;
        Assert.Equal("new@example.com", email.To);
        Assert.Equal("Acme", data.InviteRole.CompanyName);
        Assert.False(String.IsNullOrEmpty(data.Token));
    }

    [Fact]
    public void Invite_ActivatedUser_FailsWithoutSendingAnInvite()
    {
        _h.AddUser("active@example.com");

        var result = _admin.Invite(Invite("active@example.com"), sendEmail: true);

        Assert.False(result.Success);
        Assert.Equal("Account already exists", result.Error);
        Assert.False(_h.Email.WasSent(RazorTemplates.InviteUser, "active@example.com"));
    }

    [Fact(Skip = AccountServiceHarness.SkipUntilMapster)]
    public void Invite_Confirm_ValidToken_SetsThePasswordAndActivates()
    {
        var invited = _admin.Invite(Invite("new@example.com"), sendEmail: false).Result;

        var result = _h.Service().Invite_Confirm(new ResetPasswordViewModel
        {
            Email = "new@example.com",
            Token = InviteToken(invited.Id),
            NewPassword = AccountServiceHarness.Password
        });

        Assert.True(result.Success, result.Error);
        var user = _h.Reload(invited.Id);
        Assert.Equal(UserStatus.Activated, user.Status);
        Assert.Null(user.UserRoles.Single().Status);
        Assert.True(user.ConfirmPassword(AccountServiceHarness.Password, _h.Config.ProjectId.Value));
    }

    [Fact]
    public void Invite_Confirm_DeletedUser_IsCancelled()
    {
        _h.AddUser("gone@example.com", Role.CompanyUser, _company, UserStatus.Deleted, RoleStatus.Invited);

        var result = _h.Service().Invite_Confirm(new ResetPasswordViewModel { Email = "gone@example.com", Token = Guid.NewGuid().ToShortGuid().ToString(), NewPassword = AccountServiceHarness.Password });

        Assert.False(result.Success);
        Assert.Equal("Your invitation has been cancelled.", result.Error);
    }

    [Fact(Skip = AccountServiceHarness.SkipUntilMapster)]
    public void Invite_Confirm_Validate_ChecksTheAccountAndToken()
    {
        var invited = _admin.Invite(Invite("new@example.com"), sendEmail: false).Result;
        _h.AddUser("active@example.com");
        var svc = _h.Service();

        var valid = svc.Invite_Confirm_Validate(new UserTokenModel { Email = "new@example.com", Token = InviteToken(invited.Id) });
        var wrongToken = svc.Invite_Confirm_Validate(new UserTokenModel { Email = "new@example.com", Token = Guid.NewGuid().ToShortGuid().ToString() });
        var activated = svc.Invite_Confirm_Validate(new UserTokenModel { Email = "active@example.com", Token = Guid.NewGuid().ToShortGuid().ToString() });
        var unknown = svc.Invite_Confirm_Validate(new UserTokenModel { Email = "nobody@example.com", Token = Guid.NewGuid().ToShortGuid().ToString() });

        Assert.True(valid.Success, valid.Error);
        Assert.StartsWith("Your invitation has expired.", wrongToken.Error);
        Assert.Contains("already has a password set", activated.Error);
        Assert.Equal("Invitation not found for nobody@example.com", unknown.Error);
    }

    [Fact(Skip = AccountServiceHarness.SkipUntilMapster)]
    public void GetPendingInvites_ListsOnlyInvitedUsers()
    {
        _admin.Invite(Invite("pending@example.com"), sendEmail: false);
        _h.AddUser("active@example.com", Role.CompanyUser, _company);

        var pending = _admin.GetPendingInvites();

        Assert.Equal("pending@example.com", Assert.Single(pending).Email);
    }
}
