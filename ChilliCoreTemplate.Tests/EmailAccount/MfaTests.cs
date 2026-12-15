using ChilliCoreTemplate.Data;
using ChilliCoreTemplate.Data.EmailAccount;
using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Models.EmailAccount;
using ChilliCoreTemplate.Service.EmailAccount;
using ChilliCoreTemplate.Web;
using ChilliSource.Core.Extensions;
using Google.Authenticator;
using LazyCache;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Time.Testing;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.Mvc.Controllers;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Xunit;
using RootControllers = ChilliCoreTemplate.Web.Controllers;

namespace ChilliCoreTemplate.Tests.EmailAccount;

/// <summary>
/// Every staff page asks a user who hasn't entered the MFA code for it. Each action is run through the
/// filters it gets in the app (its own attributes, its controller's, and those the app's controller conventions
/// add), as a user who must use MFA and hasn't entered the code, and must be sent to the code prompt.
/// </summary>
public class MfaPageCheckTests
{
    private const int CompanyId = 1;

    private static readonly Assembly Web = typeof(MfaCheckConvention).Assembly;

    /// <summary>
    /// Pages outside the areas that only staff use. Mfa/Remove resets another user's MFA.
    /// </summary>
    public static TheoryData<Type, string> RootStaffActions => new()
    {
        { typeof(RootControllers.EmailAccountController), nameof(RootControllers.EmailAccountController.ChangeDetails) },
        { typeof(RootControllers.EmailAccountController), nameof(RootControllers.EmailAccountController.ChangeDetailsPosted) },
        { typeof(RootControllers.EmailAccountController), nameof(RootControllers.EmailAccountController.ChangePassword) },
        { typeof(RootControllers.EmailAccountController), nameof(RootControllers.EmailAccountController.Cancel) },
        { typeof(RootControllers.MfaController), nameof(RootControllers.MfaController.Remove) },
        { typeof(RootControllers.MfaController), nameof(RootControllers.MfaController.RemovePost) },
    };

    /// <summary>
    /// Every non-public area action sends a user without the code to the prompt, and lets a user with it through.
    /// </summary>
    [Theory]
    [InlineData("Admin", false)]
    [InlineData("Company", false)]
        [InlineData("Admin", true)]
    [InlineData("Company", true)]
        public async Task AreaAction_AsksOnlyUserWithoutCode(string area, bool isMfaVerified)
    {
        var user = StaffUserFor(area, isMfaVerified);

        var wrong = new List<string>();
        var total = 0;
        foreach (var controller in ControllersIn(area))
        {
            foreach (var action in ActionsOf(controller).Where(a => !IsAnonymous(controller, a)))
            {
                total++;
                if (await IsSentToCodePrompt(controller, action, area, user) == isMfaVerified) wrong.Add($"{controller.Name}.{action.Name}");
            }
        }

        Assert.True(wrong.Count == 0, $"{wrong.Count} of {total} {area} actions " +
            (isMfaVerified ? "send a user with the code back to the prompt" : "load without the MFA code") +
            $", for example: {string.Join(", ", wrong.Distinct().Take(15))}");
    }

    [Theory]
    [MemberData(nameof(RootStaffActions))]
    public async Task RootStaffAction_SendsUserWithoutCodeToCodePrompt(Type controller, string actionName)
    {
        var user = StaffUserFor(controller == typeof(RootControllers.MfaController) ? "Admin" : "Company", isMfaVerified: false);
        var actions = ActionsOf(controller).Where(a => a.Name == actionName).ToList();

        Assert.NotEmpty(actions);
        foreach (var action in actions)
        {
            Assert.True(await IsSentToCodePrompt(controller, action, area: null, user), $"{controller.Name}.{action.Name} loads without the MFA code");
        }
    }

    /// <summary>
    /// Guards the fix: an [AllowAnonymous] action in an area is public, so the MFA check has nothing to protect and must leave it alone.
    /// </summary>
    [Theory]
    [InlineData("Admin")]
    [InlineData("Company")]
    public async Task AnonymousAreaAction_IsNotChecked(string area)
    {
        var user = StaffUserFor(area, isMfaVerified: false);

        var anonymous = ControllersIn(area)
            .SelectMany(c => ActionsOf(c).Where(a => IsAnonymous(c, a)).Select(a => (Controller: c, Action: a)))
            .ToList();

        Assert.NotEmpty(anonymous);
        foreach (var (controller, action) in anonymous)
        {
            Assert.False(await IsSentToCodePrompt(controller, action, area, user), $"{controller.Name}.{action.Name} is public but asks for the MFA code");
        }
    }

    // ---------------------------------------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------------------------------------

    /// <summary>
    /// A user of the area who must use MFA: not whitelisted, and with a company that has finished setup (a company
    /// still setting up is let through on purpose).
    /// </summary>
    private static UserDataPrincipal StaffUserFor(string area, bool isMfaVerified)
    {
        var userData = area switch
        {
            "Admin" => new UserData([new UserRoleModel { Role = Role.Administrator }]),
            _ => new UserData([new UserRoleModel { Role = Role.CompanyAdmin, CompanyId = CompanyId }])
            {
                CompanyId = CompanyId,
                CompanyIsSetup = true,
            },
        };
        userData.UserId = 10;
        userData.Email = "staff@example.com";
        userData.IsMfaVerified = isMfaVerified;
        return new UserDataPrincipal(userData);
    }

    private static IEnumerable<Type> ControllersIn(string area) => Web.GetTypes()
        .Where(t => typeof(Controller).IsAssignableFrom(t) && !t.IsAbstract)
        .Where(t => t.GetCustomAttribute<AreaAttribute>()?.RouteValue == area)
        .OrderBy(t => t.Name);

    private static IEnumerable<MethodInfo> ActionsOf(Type controller) => controller
        .GetMethods(BindingFlags.Public | BindingFlags.Instance)
        .Where(m => m.DeclaringType != typeof(Controller) && m.DeclaringType != typeof(ControllerBase) && m.DeclaringType != typeof(object))
        .Where(m => !m.IsSpecialName && !m.IsDefined(typeof(NonActionAttribute)) && m.Name != nameof(IDisposable.Dispose));

    private static bool IsAnonymous(Type controller, MethodInfo action) =>
        action.IsDefined(typeof(AllowAnonymousAttribute), inherit: true) || controller.IsDefined(typeof(AllowAnonymousAttribute), inherit: true);

    /// <summary>
    /// Runs each action filter the action gets in the app on its own, and reports whether any of them sends the
    /// user to the MFA pages. Filters that need services this test doesn't provide are skipped: none of them is the
    /// MFA check, which needs only <see cref="ProjectSettings"/>.
    /// </summary>
    private static async Task<bool> IsSentToCodePrompt(Type controller, MethodInfo action, string area, UserDataPrincipal user)
    {
        var filters = FiltersOf(controller, action, area);

        foreach (var filter in filters.OfType<IFilterMetadata>().Where(f => f is IActionFilter or IAsyncActionFilter))
        {
            var context = ExecutingContext(controller, action, area, user, filters);
            try
            {
                if (filter is IAsyncActionFilter asyncFilter)
                {
                    await asyncFilter.OnActionExecutionAsync(context, () =>
                        Task.FromResult(new ActionExecutedContext(context, context.Filters, context.Controller)));
                }
                else
                {
                    ((IActionFilter)filter).OnActionExecuting(context);
                }
            }
            catch (Exception)
            {
                continue;
            }

            if (IsCodePrompt(context.Result)) return true;
        }

        return false;
    }

    /// <summary>
    /// The controller's and the action's attributes, what the app's controller conventions add, and the
    /// AllowAnonymousFilter MVC adds for [AllowAnonymous].
    /// </summary>
    private static List<IFilterMetadata> FiltersOf(Type controller, MethodInfo action, string area)
    {
        var model = new ControllerModel(controller.GetTypeInfo(), controller.GetCustomAttributes(inherit: true));
        if (area != null) model.RouteValues["area"] = area;

        foreach (var convention in Web.GetTypes()
            .Where(t => typeof(IControllerModelConvention).IsAssignableFrom(t) && !t.IsAbstract && t.GetConstructor(Type.EmptyTypes) != null))
        {
            ((IControllerModelConvention)Activator.CreateInstance(convention)).Apply(model);
        }

        var filters = controller.GetCustomAttributes(inherit: true).OfType<IFilterMetadata>().ToList();
        filters.AddRange(model.Filters);
        filters.AddRange(action.GetCustomAttributes(inherit: true).OfType<IFilterMetadata>());
        if (IsAnonymous(controller, action)) filters.Add(new AllowAnonymousFilter());
        return filters;
    }

    private static ActionExecutingContext ExecutingContext(Type controller, MethodInfo action, string area, UserDataPrincipal user, List<IFilterMetadata> filters)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>
        {
            ["ProjectSettings:Mfa:Enabled"] = "true",
            ["ProjectSettings:Mfa:Secret"] = "test-secret",
        }).Build();

        var services = new ServiceCollection().AddSingleton(new ProjectSettings(configuration)).BuildServiceProvider();
        var httpContext = new DefaultHttpContext { User = user, RequestServices = services };

        var routeData = new RouteData();
        if (area != null) routeData.Values["area"] = area;
        routeData.Values["controller"] = controller.Name.Replace("Controller", "");
        routeData.Values["action"] = action.Name;

        var descriptor = new ControllerActionDescriptor
        {
            ControllerTypeInfo = controller.GetTypeInfo(),
            MethodInfo = action,
            ControllerName = controller.Name.Replace("Controller", ""),
            ActionName = action.Name,
            RouteValues = routeData.Values.ToDictionary(v => v.Key, v => v.Value?.ToString()),
            EndpointMetadata = controller.GetCustomAttributes(inherit: true).Concat(action.GetCustomAttributes(inherit: true)).ToList(),
        };

        return new ActionExecutingContext(new ActionContext(httpContext, routeData, descriptor), filters, new Dictionary<string, object>(), controller: null);
    }

    private static bool IsCodePrompt(IActionResult result) => result switch
    {
        RedirectToActionResult r => "Mfa".Same(r.ControllerName),
        RedirectToRouteResult r => "Mfa".Same(r.RouteValues?["controller"]?.ToString()),
        RedirectResult r => r.Url?.Contains("/Mfa", StringComparison.OrdinalIgnoreCase) == true,
        _ => false,
    };
}

/// <summary>
/// Wrong MFA codes are limited. After 5 wrong codes in a row, code entry is locked for 15 minutes, and
/// codes are accepted only in the standard window (the current code and one either side). A trusted device skips the
/// code only until it expires or the password or MFA is reset.
/// </summary>
public class MfaCodeTests : IClassFixture<SqliteDatabaseFixture>
{
    private const int UserId = 10;
    private const int AdminId = 20;
    private const string Secret = "test-secret";
    private const int TrustDeviceInDays = 30;
    private static readonly Guid Salt = Guid.NewGuid();

    private readonly SqliteDatabaseFixture _fixture;
    private readonly ProjectSettings _config;
    private readonly FakeTimeProvider _clock = new(DateTimeOffset.UtcNow);
    private readonly IDataProtectionProvider _protection = new EphemeralDataProtectionProvider();

    public MfaCodeTests(SqliteDatabaseFixture fixture)
    {
        _fixture = fixture;
        _config = new ProjectSettings(new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string>
        {
            ["ProjectSettings:Mfa:Enabled"] = "true",
            ["ProjectSettings:Mfa:Secret"] = Secret,
            ["ProjectSettings:Mfa:TrustDeviceInDays"] = TrustDeviceInDays.ToString(),
        }).Build());
    }

    /// <summary>
    /// After 5 wrong codes, even the correct code is refused until 15 minutes have passed.
    /// </summary>
    [Theory]
    [InlineData(0, false)]
    [InlineData(15 * 60 - 1, false)]
    [InlineData(15 * 60 + 1, true)]
    public async Task CorrectCodeAfterFiveWrong_IsAcceptedOnlyOnceLockoutEnds(int secondsLater, bool accepted)
    {
        using var context = Seed();
        var service = Service(context, UserId);
        for (var i = 0; i < 5; i++) Assert.False((await service.Confirm(Code(WrongCode()))).Success);

        _clock.Advance(TimeSpan.FromSeconds(secondsLater));
        var result = await service.Confirm(Code(CurrentCode()));

        Assert.True(result.Success == accepted, $"{secondsLater}s after 5 wrong codes: {result.Error ?? "accepted"}");
    }

    /// <summary>
    /// Guards the fix: a correct code before the 5th wrong one starts the count again.
    /// </summary>
    [Fact]
    public async Task CorrectCode_StartsTheCountAgain()
    {
        using var context = Seed();
        var service = Service(context, UserId);

        for (var i = 0; i < 4; i++) await service.Confirm(Code(WrongCode()));
        Assert.True((await service.Confirm(Code(CurrentCode()))).Success);

        for (var i = 0; i < 4; i++) await service.Confirm(Code(WrongCode()));
        Assert.True((await service.Confirm(Code(CurrentCode()))).Success, "4 wrong codes after a correct one locked code entry");
    }

    /// <summary>
    /// Only the current code and the one either side of it are accepted, for a phone clock that is slightly out.
    /// </summary>
    [Theory]
    [InlineData(-30, true)]
    [InlineData(30, true)]
    [InlineData(-120, false)]
    [InlineData(120, false)]
    public async Task CodeFromAnotherTime_IsAcceptedOnlyWithinTheWindow(int secondsFromNow, bool accepted)
    {
        using var context = Seed();
        var service = Service(context, UserId);

        var result = await service.Confirm(Code(CodeAt(DateTime.UtcNow.AddSeconds(secondsFromNow))));

        Assert.True(result.Success == accepted, $"A code from {secondsFromNow}s: {result.Error ?? "accepted"}");
    }

    /// <summary>
    /// Guards the fix: wrong codes entered during a lockout don't extend it.
    /// </summary>
    [Fact]
    public async Task WrongCodesDuringLockout_DontExtendIt()
    {
        using var context = Seed();
        var service = Service(context, UserId);
        for (var i = 0; i < 5; i++) await service.Confirm(Code(WrongCode()));

        _clock.Advance(TimeSpan.FromMinutes(10));
        for (var i = 0; i < 5; i++) await service.Confirm(Code(WrongCode()));
        _clock.Advance(TimeSpan.FromMinutes(5).Add(TimeSpan.FromSeconds(1)));
        var result = await service.Confirm(Code(CurrentCode()));

        Assert.True(result.Success, result.Error);
    }

    /// <summary>
    /// A super admin's MFA reset clears a lockout and gives the user a new key: after setting MFA up again, codes
    /// from the new authenticator entry work and codes from the old one don't.
    /// </summary>
    [Fact]
    public async Task ResetBySuperAdmin_ClearsTheLockoutAndTheOldKey()
    {
        using var context = Seed();
        var service = Service(context, UserId);
        for (var i = 0; i < 5; i++) await service.Confirm(Code(WrongCode()));

        Assert.True((await Service(context, AdminId).Remove(UserId)).Success);
        Assert.True((await service.Setup(new MfaSetupModel { ConfirmationCode = CurrentCodeAfterReset(context) })).Success);

        Assert.False((await service.Confirm(Code(CurrentCode()))).Success, "The old authenticator entry still works after a reset");
        var result = await service.Confirm(Code(CurrentCodeAfterReset(context)));

        Assert.True(result.Success, result.Error);
    }

    /// <summary>
    /// A trusted-device cookie skips the code only for the user it was issued to, until it expires, and only if it
    /// was issued after their last password change and MFA reset.
    /// </summary>
    [Theory]
    [InlineData("Unchanged", true)]
    [InlineData("Issued to another user", false)]
    [InlineData("Expired", false)]
    [InlineData("Password changed since", false)]
    [InlineData("MFA reset since", false)]
    [InlineData("Not a cookie we issued", false)]
    public async Task TrustedDevice_SkipsCodeOnlyWhileValid(string change, bool accepted)
    {
        using var context = Seed();
        var service = Service(context, UserId);
        var cookie = (change == "Issued to another user" ? Service(context, AdminId) : service).TrustDeviceCode();

        _clock.Advance(TimeSpan.FromMinutes(1));
        switch (change)
        {
            case "Expired":
                _clock.Advance(TimeSpan.FromDays(TrustDeviceInDays));
                break;
            case "Password changed since":
                context.Users.Single(x => x.Id == UserId).LastPasswordChangedDate = _clock.GetUtcNow().UtcDateTime;
                context.SaveChanges();
                break;
            case "MFA reset since":
                await Service(context, AdminId).Remove(UserId);
                Assert.True((await service.Setup(new MfaSetupModel { ConfirmationCode = CurrentCodeAfterReset(context) })).Success);
                break;
            case "Not a cookie we issued":
                cookie = "not-a-cookie";
                break;
        }

        Assert.Equal(accepted, await service.ConfirmSkipCode(cookie));
    }

    // ---------------------------------------------------------------------------------------
    // Helpers
    // ---------------------------------------------------------------------------------------

    private DataContext Seed()
    {
        var context = new DataContext(_fixture.SetupInMemoryDatabase().Options);
        context.Users.AddRange(User(UserId, "staff@example.com", Role.CompanyAdmin), User(AdminId, "admin@example.com", Role.Administrator));
        context.SaveChanges();

        // Settings saved before the Mfa section existed, as every existing user has them.
        var settings = "{\"WhatsNew\":1}";
        context.Database.ExecuteSql($"UPDATE Users SET Settings = {settings} WHERE Id = {UserId}");
        context.ChangeTracker.Clear();
        return context;
    }

    private static User User(int id, string email, Role role) => new()
    {
        Id = id,
        Guid = Guid.NewGuid(),
        Email = email,
        PasswordSalt = Salt,
        IsMfaEnabled = true,
        Status = UserStatus.Activated,
        CreatedDate = new DateTime(2000, 1, 1),
        UpdatedDate = new DateTime(2000, 1, 1),
        UserRoles = [new UserRole { Role = role }],
    };

    private MfaService Service(DataContext context, int userId)
    {
        var role = userId == AdminId ? Role.Administrator : Role.CompanyAdmin;
        var principal = new UserDataPrincipal(new UserData([new UserRoleModel { Role = role }]) { UserId = userId, Email = "user@example.com" });
        var sessions = new UserSessionService(context, new CachingService(), _config, null);
        return new MfaService(principal, context, _config, null, sessions, _clock, _protection, null);
    }

    private static MfaConfirmModel Code(string code) => new() { ConfirmationCode = code };

    private static string Key => $"{Secret}{Salt}";

    private static string CurrentCode() => new TwoFactorAuthenticator().GetCurrentPIN(Key);

    private static string CodeAt(DateTime when) => new TwoFactorAuthenticator().GetCurrentPIN(Key, when);

    /// <summary>
    /// The current code from the authenticator entry the user sets up after an MFA reset, which gives them a new key.
    /// </summary>
    private static string CurrentCodeAfterReset(DataContext context) =>
        new TwoFactorAuthenticator().GetCurrentPIN($"{Key}{context.Users.Single(x => x.Id == UserId).Settings.Mfa.KeySalt}");

    /// <summary>
    /// The current code with its last digit changed. It could match a neighbouring step's code only by a one in a
    /// million chance.
    /// </summary>
    private static string WrongCode()
    {
        var code = CurrentCode();
        return code[..^1] + (char)('0' + (code[^1] - '0' + 5) % 10);
    }
}
