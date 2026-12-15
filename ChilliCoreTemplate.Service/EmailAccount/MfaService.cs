using ChilliCoreTemplate.Data;
using ChilliCoreTemplate.Data.EmailAccount;
using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Models.EmailAccount;
using ChilliSource.Cloud.Core;
using ChilliSource.Core.Extensions;
using Google.Authenticator;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Hosting;
using System;
using System.Linq;
using System.Security.Claims;
using System.Security.Principal;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Service.EmailAccount;

public class MfaService : Service<DataContext>
{
    private readonly ProjectSettings _config;
    private readonly IWebHostEnvironment _environment;
    private readonly UserSessionService _session;
    private readonly TimeProvider _time;
    private readonly IDataProtector _trustedDevice;
    private readonly IHttpContextAccessor _http;

    public MfaService(IPrincipal user, DataContext context, ProjectSettings config, IWebHostEnvironment environment, UserSessionService session,
        TimeProvider time, IDataProtectionProvider protection, IHttpContextAccessor http)
        : base(user, context)
    {
        _config = config;
        _environment = environment;
        _session = session;
        _time = time;
        _trustedDevice = protection.CreateProtector("ChilliCoreTemplate.Mfa.TrustedDevice");
        _http = http;
    }

    public static void AddClaim(HttpContext context)
    {
        var claims = context.User.Claims.ToList();
        claims.Add(new Claim("Mfa", "Verified"));
        var identity = new ClaimsIdentity(context.User.Identity, claims);
        context.User = new ClaimsPrincipal(identity);
    }

    public bool IsEnabled()
    {
        return Context.Users.Where(x => x.Id == UserId.Value).Select(x => x.IsMfaEnabled).FirstOrDefault();
    }

    public ServiceResult<MfaSetupModel> Setup()
    {
        var user = Context.Users.Where(x => x.Id == UserId.Value).FirstOrDefault();

        if (user.IsMfaEnabled) return ServiceResult<MfaSetupModel>.AsError("Mfa already enabled");

        var twoFactor = new TwoFactorAuthenticator();

        var name = _environment.IsProduction() ? _config.ProjectDisplayName : $"{_config.ProjectDisplayName} ({_environment.EnvironmentName})";
        var setupInfo = twoFactor.GenerateSetupCode(name, user.Email, TwoFactorKey(user), false, 3);

        var model = new MfaSetupModel
        {
            SetupCode = setupInfo.ManualEntryKey,
            QrCodeImage = setupInfo.QrCodeSetupImageUrl
        };

        return ServiceResult<MfaSetupModel>.AsSuccess(model);
    }

    public async Task<ServiceResult<object>> Setup(MfaSetupModel model)
    {
        var user = await Context.Users.Where(x => x.Id == UserId.Value).FirstOrDefaultAsync();

        if (user == null) return ServiceResult<object>.AsError("User not found");

        if (user.IsMfaEnabled) return ServiceResult.AsError("Mfa already enabled");

        if (IsValidCode(user, model.ConfirmationCode))
        {
            user.IsMfaEnabled = true;
            user.UpdatedDate = _time.GetUtcNow().UtcDateTime;
            await Context.SaveChangesAsync();
            await Activity(user.Id, ActivityType.Create);

            // Anyone else signed in as this user got in without MFA.
            var sessionId = User.Session()?.Id;
            await _session.DeleteForUserAsync(user.Id, exceptId: sessionId);

            var userData = User.UserData();
            userData.IsMfaVerified = true;
            await _session.ReplaceAsync(sessionId, userData);

            return ServiceResult.AsSuccess();
        }

        return ServiceResult.AsError("Confirmation code was not valid");
    }

    public async Task<ServiceResult<object>> Confirm(MfaConfirmModel model)
    {
        var user = await Context.Users.Where(x => x.Id == UserId.Value).FirstOrDefaultAsync();

        if (user == null) return ServiceResult<object>.AsError("User not found");

        if (!user.IsMfaEnabled) return ServiceResult.AsError("Mfa not enabled");

        var now = _time.GetUtcNow();
        var mfa = user.Settings?.Mfa;
        if (mfa?.LockedUntil > now) return Locked(mfa.LockedUntil.Value, now);

        if (IsValidCode(user, model.ConfirmationCode))
        {
            if (mfa?.FailedCodes != null || mfa?.LockedUntil != null)
            {
                mfa.FailedCodes = null;
                mfa.LockedUntil = null;
                await Context.SaveChangesAsync();
            }
            await Activity(user.Id, ActivityType.Verify);

            var userData = User.UserData();
            userData.IsMfaVerified = true;
            await _session.ReplaceAsync(User.Session()?.Id, userData);

            return ServiceResult.AsSuccess();
        }

        user.Settings ??= new();
        mfa = user.Settings.Mfa ??= new();
        if (mfa.LockedUntil != null) mfa.LockedUntil = null;
        mfa.FailedCodes = (mfa.FailedCodes ?? 0) + 1;

        if (mfa.FailedCodes >= MaxFailedCodes)
        {
            mfa.FailedCodes = null;
            mfa.LockedUntil = now.Add(LockoutLength);
            await Context.SaveChangesAsync();
            await Activity(user.Id, ActivityType.Lock);
            return Locked(mfa.LockedUntil.Value, now);
        }

        await Context.SaveChangesAsync();
        await Activity(user.Id, ActivityType.Fail);
        return ServiceResult.AsError("Confirmation code was not valid");
    }

    /// <summary>
    /// Wrong codes in a row before code entry is locked.
    /// </summary>
    public const int MaxFailedCodes = 5;

    public static readonly TimeSpan LockoutLength = TimeSpan.FromMinutes(15);

    /// <summary>
    /// Accepts the current code and the one either side of it, for a phone clock that is slightly out.
    /// </summary>
    private static readonly TimeSpan CodeWindow = TimeSpan.FromSeconds(30);

    private bool IsValidCode(User user, string code)
    {
        return new TwoFactorAuthenticator().ValidateTwoFactorPIN(TwoFactorKey(user), code, CodeWindow);
    }

    private static ServiceResult<object> Locked(DateTimeOffset lockedUntil, DateTimeOffset now)
    {
        var minutes = (int)Math.Ceiling((lockedUntil - now).TotalMinutes);
        return ServiceResult<object>.AsError($"Too many failed attempts. Try again in {minutes} minute{(minutes == 1 ? "" : "s")}.");
    }

    /// <summary>
    /// The trusted-device cookie value for the current user: who it was issued to and when.
    /// </summary>
    public string TrustDeviceCode()
    {
        return _trustedDevice.Protect($"{UserId.Value}|{_time.GetUtcNow().UtcTicks}");
    }

    /// <summary>
    /// Marks the session verified when the trusted-device cookie was issued to this user, hasn't expired, and was
    /// issued after their last password change and MFA reset.
    /// </summary>
    public async Task<bool> ConfirmSkipCode(string code)
    {
        if (string.IsNullOrEmpty(code) || _config.MfaSettings.TrustDeviceInDays == null) return false;

        string data;
        try
        {
            data = _trustedDevice.Unprotect(code);
        }
        catch (System.Security.Cryptography.CryptographicException)
        {
            return false;
        }

        var parts = data.Split('|');
        if (parts.Length != 2 || !int.TryParse(parts[0], out var userId) || !long.TryParse(parts[1], out var ticks)) return false;
        if (userId != UserId) return false;

        var issuedOn = new DateTimeOffset(ticks, TimeSpan.Zero);
        if (issuedOn.AddDays(_config.MfaSettings.TrustDeviceInDays.Value) <= _time.GetUtcNow()) return false;

        var user = await Context.Users.Where(x => x.Id == userId).FirstOrDefaultAsync();
        if (user == null || !user.IsMfaEnabled) return false;
        if (user.LastPasswordChangedDate > issuedOn.UtcDateTime) return false;
        if (user.Settings?.Mfa?.ResetOn > issuedOn) return false;

        await Activity(user.Id, ActivityType.Verify, trustedDevice: true);

        var userData = User.UserData();
        userData.IsMfaVerified = true;
        await _session.ReplaceAsync(User.Session()?.Id, userData);
        return true;
    }

    private string TwoFactorKey(User user)
    {
        return $"{_config.MfaSettings.Secret}{user.PasswordSalt}{user.Settings?.Mfa?.KeySalt}";
    }

    /// <summary>
    /// A super admin's MFA reset: the user sets MFA up again at their next login with a new key, so their old
    /// authenticator entry stops working, devices they trusted must enter the code again, and they are signed out
    /// everywhere.
    /// </summary>
    public async Task<ServiceResult<object>> Remove(int id)
    {
        var user = await Context.Users.Where(x => x.Id == id).FirstOrDefaultAsync();

        if (user == null) return ServiceResult<object>.AsError("User not found");

        user.IsMfaEnabled = false;
        user.Settings ??= new();
        user.Settings.Mfa = new() { ResetOn = _time.GetUtcNow(), KeySalt = Guid.NewGuid() };
        await Context.SaveChangesAsync();
        await Activity(user.Id, ActivityType.Delete, byUserId: UserId);

        await _session.DeleteForUserAsync(user.Id);

        return ServiceResult.AsSuccess();
    }

    private Task Activity(int userId, ActivityType type, int? byUserId = null, bool trustedDevice = false)
    {
        var ipAddress = _http?.HttpContext?.Connection.RemoteIpAddress?.ToString();
        return AccountService.Activity_AddAsync(Context, new UserActivity
        {
            UserId = userId,
            ByUserId = byUserId,
            ActivityType = type,
            EntityType = EntityType.Mfa,
            EntityId = userId,
            JsonData = new { IpAddress = ipAddress, TrustedDevice = trustedDevice ? true : (bool?)null }.ToJson(),
        });
    }
}
