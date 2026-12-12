using ChilliCoreTemplate.Data.EmailAccount;
using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Service;
using ChilliCoreTemplate.Models.Admin;
using ChilliCoreTemplate.Models.EmailAccount;
using ChilliCoreTemplate.Tests.Mocks;
using ChilliSource.Cloud.Core;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Xunit;

namespace ChilliCoreTemplate.Tests.EmailAccount;

public class AccountAdministrationTests : IDisposable
{
    private readonly AccountServiceHarness _h = new();

    public void Dispose() => _h.Dispose();

    [Fact]
    public void VisibleUsers_DependsOnTheCallersRole()
    {
        var group = _h.AddCompany("Group");
        var practice = _h.AddCompany("Practice", masterCompany: group);
        var other = _h.AddCompany("Other");
        var admin = _h.AddUser("admin@example.com", Role.Administrator);
        var groupAdmin = _h.AddUser("groupadmin@example.com", Role.CompanyAdmin, group);
        var practiceUser = _h.AddUser("practice@example.com", Role.CompanyUser, practice);
        var otherUser = _h.AddUser("other@example.com", Role.CompanyUser, other);
        var plain = _h.AddUser("plain@example.com");

        int[] Visible(User caller) => _h.Service(_h.PrincipalFor(caller)).VisibleUsers().Select(u => u.Id).OrderBy(x => x).ToArray();

        Assert.Empty(_h.Service().VisibleUsers());
        Assert.Equal(5, Visible(admin).Length);
        Assert.Equal(new[] { groupAdmin.Id, practiceUser.Id }, Visible(groupAdmin));
        Assert.Equal(new[] { plain.Id }, Visible(plain));
        Assert.DoesNotContain(otherUser.Id, Visible(groupAdmin));
    }

    [Fact]
    public void AccountRoles_Add_ChecksAdminCompanyAndDuplicates()
    {
        var company = _h.AddCompany();
        var target = _h.AddUser("target@example.com");
        var admin = _h.Service(_h.PrincipalFor(_h.AddUser("admin@example.com", Role.Administrator)));

        var notAdmin = _h.Service(_h.PrincipalFor(target)).AccountRoles_Add(new UserAddRoleModel { Id = target.Id, Role = Role.Administrator });
        var duplicate = admin.AccountRoles_Add(new UserAddRoleModel { Id = target.Id, Role = Role.User });
        var added = admin.AccountRoles_Add(new UserAddRoleModel { Id = target.Id, Role = Role.CompanyAdmin, CompanyId = company.Id });

        Assert.Equal("Not found or access denied.", notAdmin.Error);
        Assert.False(duplicate.Success);
        Assert.True(added.Success, added.Error);
        Assert.Contains(_h.Reload(target.Id).UserRoles, r => r.Role == Role.CompanyAdmin && r.CompanyId == company.Id);
    }

    [Fact]
    public void AccountRoles_Add_CompanyRoleWithoutCompany_Fails()
    {
        var target = _h.AddUser("target@example.com");
        var admin = _h.Service(_h.PrincipalFor(_h.AddUser("admin@example.com", Role.Administrator)));

        var result = admin.AccountRoles_Add(new UserAddRoleModel { Id = target.Id, Role = Role.CompanyUser });

        Assert.Equal("Company must be selected for a company role", result.Error);
        Assert.Single(_h.Reload(target.Id).UserRoles);
    }

    [Fact]
    public void AccountRoles_Remove_RemovesTheRole()
    {
        var target = _h.AddUser("target@example.com");
        var admin = _h.Service(_h.PrincipalFor(_h.AddUser("admin@example.com", Role.Administrator)));
        admin.AccountRoles_Add(new UserAddRoleModel { Id = target.Id, Role = Role.Administrator });

        var result = admin.AccountRoles_Remove(new UserRemoveRoleModel { Id = target.Id, Role = Role.Administrator });

        Assert.True(result.Success, result.Error);
        Assert.Equal(Role.User, Assert.Single(_h.Reload(target.Id).UserRoles).Role);
    }

    [Fact]
    public void ImpersonateAccount_AdminImpersonatesAUserAndCanStop()
    {
        var admin = _h.AddUser("admin@example.com", Role.Administrator);
        var target = _h.AddUser("target@example.com");
        var adminService = _h.Service(_h.PrincipalFor(admin));
        UserDataPrincipal impersonating = null, restored = null;

        var self = adminService.ImpersonateAccount(admin.Id, p => { });
        var result = adminService.ImpersonateAccount(target.Id, p => impersonating = p);
        var stop = _h.Service(impersonating).RemoveImpersonation(p => restored = p);

        Assert.Equal("You cannot impersonate yourself.", self.Error);
        Assert.True(result.Success, result.Error);
        Assert.Equal(target.Id, impersonating.UserData.UserId);
        Assert.True(impersonating.UserData.IsImpersonated());
        Assert.True(stop.Success, stop.Error);
        Assert.Equal(admin.Id, restored.UserData.UserId);
        Assert.False(restored.UserData.IsImpersonated());
    }

    [Fact]
    public void ImpersonateAccount_UserCannotImpersonateAnAdmin()
    {
        var admin = _h.AddUser("admin@example.com", Role.Administrator);
        var plain = _h.AddUser("plain@example.com");

        var result = _h.Service(_h.PrincipalFor(plain)).ImpersonateAccount(admin.Id, p => { });

        Assert.Equal("Not found or access denied.", result.Error);
    }

    [Fact]
    public async Task SoftDeleteAsync_RemovesPersonalDetailsAndRoles()
    {
        var company = _h.AddCompany();
        var user = _h.AddUser("leaving@example.com", Role.CompanyUser, company);
        user.Phone = "0400 000 000";
        user.ProfilePhotoPath = "Profile/photo.jpg";
        _h.Context.SaveChanges();

        await _h.Service().SoftDeleteAsync(user.Id);

        var reloaded = _h.Reload(user.Id);
        Assert.Equal(UserStatus.Deleted, reloaded.Status);
        Assert.NotNull(reloaded.ClosedDate);
        Assert.Null(reloaded.FirstName);
        Assert.Null(reloaded.LastName);
        Assert.Null(reloaded.Phone);
        Assert.Null(reloaded.ProfilePhotoPath);
        Assert.NotEqual("leaving@example.com", reloaded.Email);
        Assert.EndsWith("@example.com", reloaded.Email);
        Assert.Empty(reloaded.UserRoles);
    }

    [Fact]
    public void Purge_DeletesTheUserAndTheirRecords()
    {
        var user = _h.AddUser("purge@example.com");
        var keep = _h.AddUser("keep@example.com");
        var svc = _h.Service();
        svc.Token_Add(user, UserTokenType.Password);
        svc.CreateUserDevice(user, "device-1");
        svc.Session_Create(user, null, TimeSpan.FromDays(1), p => { });
        _h.Context.SaveChanges();

        var result = svc.Purge(user.Id);

        Assert.True(result.Success, result.Error);
        Assert.Null(_h.Reload(user.Id));
        Assert.NotNull(_h.Reload(keep.Id));
        Assert.DoesNotContain(_h.Context.UserTokens, t => t.UserId == user.Id);
        Assert.DoesNotContain(_h.Context.UserDevices, d => d.UserId == user.Id);
        Assert.DoesNotContain(_h.Context.UserSessions, s => s.UserId == user.Id);
        Assert.DoesNotContain(_h.Context.UserRoles, r => r.UserId == user.Id);
    }

    [Fact]
    public void Exists_IgnoresDeletedUsersAndTheUserBeingEdited()
    {
        var user = _h.AddUser("user@example.com");
        _h.AddUser("gone@example.com", status: UserStatus.Deleted);
        var svc = _h.Service();

        Assert.True(svc.Exists("user@example.com"));
        Assert.False(svc.Exists("user@example.com", user.Id));
        Assert.False(svc.Exists("gone@example.com"));
        Assert.False(svc.Exists("nobody@example.com"));
    }

    [Fact]
    public void Update_EmailOfAnotherUser_Fails()
    {
        var user = _h.AddUser("user@example.com");
        _h.AddUser("taken@example.com");
        var admin = _h.Service(_h.PrincipalFor(_h.AddUser("admin@example.com", Role.Administrator)));

        var result = admin.Update(new AccountDetailsEditModel { Email = "taken@example.com", FirstName = "New", LastName = "Name" }, user.Id);

        Assert.Equal("The email address chosen is already registered", result.Error);
        Assert.Equal("user@example.com", _h.Reload(user.Id).Email);
    }

    [Fact]
    public async Task Anonymous_CleanAsync_PurgesOnlyOldAnonymousAccounts()
    {
        using var h = new AccountServiceHarness(new Dictionary<string, string> { ["ProjectSettings:Base:PurgeOldAnonymousAccounts"] = "true" });
        var old = h.AddUser("old@example.com", status: UserStatus.Anonymous);
        old.CreatedDate = DateTime.UtcNow.AddMonths(-2);
        var recent = h.AddUser("recent@example.com", status: UserStatus.Anonymous);
        recent.CreatedDate = DateTime.UtcNow.AddDays(-1);
        var oldActive = h.AddUser("active@example.com");
        oldActive.CreatedDate = DateTime.UtcNow.AddMonths(-2);
        h.Context.SaveChanges();

        await h.Service().Anonymous_CleanAsync(new MockTaskExecutionInfo());

        Assert.Null(h.Reload(old.Id));
        Assert.NotNull(h.Reload(recent.Id));
        Assert.NotNull(h.Reload(oldActive.Id));
    }
}
