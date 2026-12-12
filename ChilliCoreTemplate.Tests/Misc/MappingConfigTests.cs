using ChilliCoreTemplate.Data;
using ChilliCoreTemplate.Data.EmailAccount;
using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Models.Api.OAuth;
using ChilliCoreTemplate.Models.EmailAccount;
using Mapster;
using Microsoft.AspNetCore.Http;
using Moq;
using System;
using System.Collections.Generic;
using Xunit;

namespace ChilliCoreTemplate.Tests;

/// <summary>
/// Pins the Mapster maps whose rules aren't plain by-name copies, with the config loaded as the app loads it.
/// </summary>
public class MappingConfigTests
{
    public MappingConfigTests() => SqliteDatabaseFixture.ConfigureMapster();

    [Fact]
    public void EveryMapCompiles()
    {
        TypeAdapterConfig.GlobalSettings.Compile();
    }

    [Fact]
    public void MapsIntoUserLeaveTheComputedMembersToTheirSetters()
    {
        var user = new AccountViewModel { FirstName = "Mary", LastName = "Smith", FullName = "Someone Else", Email = "mary@example.com" }.Adapt<User>();

        Assert.Equal("Mary Smith", user.FullName);
        Assert.Equal(IndexHelper.IndexForAlphaNumericSorting("Mary"), user.FirstNameIndex);
        Assert.Equal(IndexHelper.IndexForAlphaNumericSorting("Smith"), user.LastNameIndex);
        Assert.Equal(IndexHelper.IndexForAlphaNumericSorting("Mary Smith"), user.FullNameIndex);
        Assert.Equal(CommonLibrary.CalculateHash("mary@example.com"), user.EmailHash);
    }

    [Fact]
    public void UserCreateModelMapsIntoAnExistingUserWithoutItsRoles()
    {
        var roles = new List<UserRole> { new() { Role = Role.Administrator } };
        var user = new User { UserRoles = roles };

        new UserCreateModel { FirstName = "Mary", LastName = "Smith", Email = "mary@example.com", Status = UserStatus.Registered, UserRoles = [new RoleSelectionViewModel { Role = Role.User }] }.Adapt(user);

        Assert.Same(roles, user.UserRoles);
        Assert.Equal("Mary Smith", user.FullName);
        Assert.Equal(UserStatus.Registered, user.Status);
    }

    [Fact]
    public void UserWithoutRolesLoadedMapsToUserDataAsAUser()
    {
        var userData = new User { Id = 5, FirstName = "Mary" }.Adapt<UserData>();

        Assert.Equal(5, userData.UserId);
        Assert.Equal([Role.User], userData.Roles);
        Assert.Null(userData.CompanyId);
    }

    [Fact]
    public void UserDataTakesItsCompanyFromTheFirstLiveCompanyAndSkipsRolesAtADeletedOne()
    {
        var deleted = new Company { Id = 1, Name = "Old", IsDeleted = true };
        var live = new Company { Id = 2, Name = "Acme", Timezone = "Australia/Sydney", IsMasterCompany = true };
        var user = new User
        {
            UserRoles =
            [
                new() { Role = Role.CompanyUser, CompanyId = 1, Company = deleted },
                new() { Role = Role.CompanyAdmin, CompanyId = 2, Company = live },
            ]
        };

        var userData = user.Adapt<UserData>();

        var role = Assert.Single(userData.CurrentRoles);
        Assert.Equal(Role.CompanyAdmin, role.Role);
        Assert.Equal("Acme", role.CompanyName);
        Assert.Equal(2, userData.CompanyId);
        Assert.Equal("Acme", userData.CompanyName);
        Assert.Equal("Australia/Sydney", userData.Timezone);
        Assert.True(userData.IsMasterCompany);
    }

    [Fact]
    public void UserWithoutNavigationsLoadedMapsToTheViewModels()
    {
        var user = new User { FirstName = "Mary", LastName = "Smith" };

        var account = user.Adapt<AccountViewModel>();
        var invite = user.Adapt<InviteEditModel>();

        Assert.Empty(account.UserRoles);
        Assert.Equal("Mary Smith", account.FullName);
        Assert.Null(invite.InviteRole);
        Assert.Null(invite.Token);
    }

    [Fact]
    public void RoleWithoutCompanyLoadedMapsWithNoCompanyDetails()
    {
        var role = new UserRole { Role = Role.CompanyUser, CompanyId = 3 };

        var model = role.Adapt<UserRoleModel>();
        var selection = role.Adapt<RoleSelectionViewModel>();

        Assert.Equal(3, model.CompanyId);
        Assert.Null(model.CompanyName);
        Assert.Null(model.MasterCompanyId);
        Assert.Null(model.CompanyIsDeleted);
        Assert.Null(selection.CompanyGuid);
    }

    [Fact]
    public void EditingACompanyKeepsItsCreatedDateGuidLogoAndNotes()
    {
        var createdAt = new DateTime(2020, 1, 1, 0, 0, 0, DateTimeKind.Utc);
        var guid = Guid.NewGuid();
        var company = new Company { Id = 7, CreatedAt = createdAt, Guid = guid, LogoPath = "Company/logo.png", Notes = "Admin only", ExternalId = "ext" };

        new CompanyEditModel { Id = 7, Name = "Acme", Notes = "Changed", LogoPath = "other.png", Country = Country.AU, Street = "1 George St", Suburb = "Sydney", State = "NSW", Postcode = "2000", IsManualAddress = true }.Adapt(company);

        Assert.Equal("Acme", company.Name);
        Assert.Equal(createdAt, company.CreatedAt);
        Assert.Equal(guid, company.Guid);
        Assert.Equal("Company/logo.png", company.LogoPath);
        Assert.Equal("Admin only", company.Notes);
        Assert.Equal("Australia", company.Country);
        Assert.Equal("AU", company.Region);
        Assert.Equal("1 George St, Sydney NSW 2000, Australia", company.Address);
        Assert.Equal(CommonLibrary.CalculateHash("ext"), company.ExternalIdHash);
    }

    [Fact]
    public void ANewCompanyGetsACreatedDateAndGuid()
    {
        var company = new Company();

        new CompanyEditModel { Id = 0, Name = "Acme" }.Adapt(company);

        Assert.NotEqual(Guid.Empty, company.Guid);
        Assert.True(company.CreatedAt > DateTime.UtcNow.AddMinutes(-1));
    }

    [Fact]
    public void CompanyWithoutMasterCompanyLoadedMapsToTheViewModel()
    {
        Assert.Null(new Company { Name = "Acme", MasterCompanyId = 1 }.Adapt<CompanyViewModel>().MasterCompany);
        Assert.Equal("Group", new Company { Name = "Acme", MasterCompany = new Company { Name = "Group" } }.Adapt<CompanyViewModel>().MasterCompany);
    }

    [Fact]
    public void ProfilePhotoPathOnlyChangesWhenAFileIsUploaded()
    {
        var user = new User { ProfilePhotoPath = "Profile/old.jpg" };

        new AccountDetailsEditModel { FirstName = "Mary", ProfilePhotoPath = null }.Adapt(user);
        Assert.Equal("Profile/old.jpg", user.ProfilePhotoPath);

        new AccountDetailsEditModel { FirstName = "Mary", ProfilePhotoPath = "Profile/new.jpg", ProfilePhotoFile = new Mock<IFormFile>().Object }.Adapt(user);
        Assert.Equal("Profile/new.jpg", user.ProfilePhotoPath);
    }

    [Fact]
    public void RegistrationKeepsTheUploadedFileAndAddsTheChosenRole()
    {
        var file = new Mock<IFormFile>().Object;

        var model = new RegistrationViewModel { Email = "mary@example.com", Roles = Role.CompanyAdmin, CompanyName = "Acme", IsAnonymous = true, ProfilePhotoFile = file }.Adapt<UserCreateModel>();

        Assert.Same(file, model.ProfilePhotoFile);
        Assert.Equal(UserStatus.Anonymous, model.Status);
        var role = Assert.Single(model.UserRoles);
        Assert.Equal(Role.CompanyAdmin, role.Role);
        Assert.Equal("Acme", role.CompanyName);
    }

    [Fact]
    public void RemovingImpersonationRestoresACopyOfTheImpersonator()
    {
        var admin = new UserData([new UserRoleModel { Role = Role.Administrator }]) { UserId = 1, FirstName = "Admin" };
        var user = new UserData([new UserRoleModel { Role = Role.User }]) { UserId = 2, FirstName = "Mary" };
        user.ImpersonatedBy(admin);

        var restored = user.RemoveImpersonation();

        Assert.NotSame(user.Impersonator, restored);
        Assert.Equal(1, restored.UserId);
        Assert.Equal("Admin", restored.FirstName);
        Assert.Equal([Role.Administrator], restored.Roles);
        Assert.Equal(2, user.UserId);
    }

    [Fact]
    public void AppleNameMapsIntoTheOAuthUserWithoutClearingWhatAppleLeftOut()
    {
        var user = new OAuthUserModel { Id = "apple-id", Token = "refresh", Email = "mary@example.com" };

        new OAuthAppleUserModel { Name = new OAuthAppleNameModel { FirstName = "Mary", LastName = "Smith" }, Email = "mary@example.com" }.Adapt(user);

        Assert.Equal("Mary", user.FirstName);
        Assert.Equal("Smith", user.LastName);
        Assert.Equal("apple-id", user.Id);
        Assert.Equal("refresh", user.Token);
    }

    [Fact]
    public void AppleUserInfoWithoutANameMapsWithNoName()
    {
        Assert.Null(new OAuthAppleUserModel { Email = "mary@example.com" }.Adapt<OAuthUserModel>().FirstName);
    }

    [Fact]
    public void FacebookUserWithoutAPictureMapsWithNoPhoto()
    {
        Assert.Null(new OAuthFacebookUserModel { Id = "1", Picture = new OAuthFacebookDataModel<OAuthFacebookPictureModel>() }.Adapt<OAuthUserModel>().ProfilePhotoUrl);
        Assert.Equal("https://example.com/p.jpg", new OAuthFacebookUserModel { Picture = new() { Data = new() { Url = "https://example.com/p.jpg" } } }.Adapt<OAuthUserModel>().ProfilePhotoUrl);
    }

    [Fact]
    public void BulkImportWithoutCompanyLoadedMapsWithNoCompany()
    {
        var model = new BulkImport { Id = 1, CompanyId = 3, Records = 10 }.Adapt<BulkImportViewModel>();

        Assert.Equal(10, model.Records);
        Assert.Null(model.CompanyName);
        Assert.Null(model.CompanyTimezone);
    }
}
