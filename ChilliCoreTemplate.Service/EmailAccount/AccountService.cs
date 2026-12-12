using ChilliCoreTemplate.Data;
using ChilliCoreTemplate.Data.EmailAccount;
using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Models.Admin;
using ChilliCoreTemplate.Models.EmailAccount;
using ChilliSource.Cloud.Core;
using ChilliSource.Cloud.Core.Distributed;
using ChilliSource.Cloud.Core.LinqMapper;
using ChilliSource.Cloud.Web;
using ChilliSource.Core.Extensions;
using LinqKit;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using StackExchange.Profiling;
using Mapster;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Linq.Expressions;
using System.Security.Principal;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Service.EmailAccount
{
    public partial class AccountService : Service<DataContext>
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ProjectSettings _config;
        private readonly IFileStorage _fileStorage;
        private readonly ITemplateViewRenderer _templateViewRenderer;
        private readonly EmailQueueService _email;
        private readonly UserSessionService _session;
        private readonly FileStoragePath _fileStoragePath;
        private readonly SmsService _sms;

        public AccountService(IPrincipal user,
            DataContext context,
            UserSessionService session,
            SmsService sms,
            IServiceProvider serviceProvider,
            IFileStorage fileStorage,
            ITemplateViewRenderer templateViewRenderer,
            ProjectSettings config,
            EmailQueueService email,
            FileStoragePath fileStoragePath)
            : base(user, context)
        {
            _session = session;
            _serviceProvider = serviceProvider;
            _fileStorage = fileStorage;
            _templateViewRenderer = templateViewRenderer;
            _config = config;
            _sms = sms;
            _email = email;
            _fileStoragePath = fileStoragePath;
        }

        public const string ProfilePhotoFolder = "Profile";

        public bool IsApi { get => _email.IsApi; set => _email.IsApi = value; }

        public IQueryable<User> VisibleUsers()
        {
            return VisibleUsers(this);
        }

        internal static IQueryable<User> VisibleUsers(Service<DataContext> svc, bool ignoreMasterCompany = false)
        {
            var userData = svc.User.UserData();

            if (userData == null)
                return Enumerable.Empty<User>().AsQueryable();

            if (userData.IsInRole(Role.Administrator))
            {
                return svc.Context.Users;
            }

            if (userData.IsInRole(Role.CompanyAdmin))
            {
                var companyId = userData.CompanyId;
                if (ignoreMasterCompany)
                    return svc.Context.Users.Where(u => u.UserRoles.Any(r => r.CompanyId == companyId));
                else
                    return svc.Context.Users.Where(u => u.UserRoles.Any(r => r.CompanyId == companyId || r.Company.MasterCompanyId == companyId));
            }

            return svc.Context.Users.Where(u => u.Id == userData.UserId);
        }

        internal User GetAccountByEmail(string email, bool includeDeleted = false)
        {
            return GetAccountByEmail(Context, email, includeDeleted);
        }

        internal static User GetAccountByEmail(DataContext context, string email, bool includeDeleted = false)
        {
            var hash = CommonLibrary.CalculateHash(email);
            var account = context.Users.Where(a =>
                    a.EmailHash == hash &&
                    a.Email == email &&
                    (includeDeleted || a.Status != UserStatus.Deleted))
                .Include(u => u.Tokens)
                .Include(u => u.UserRoles).ThenInclude(u => u.Company).ThenInclude(c => c.MasterCompany)
                .FirstOrDefault();

            return account;
        }

        internal User GetAccountByPhone(string phone, bool includeDeleted = false)
        {
            var hash = Data.EmailAccount.User.GetPhoneHash(phone);
            var account = Context.Users.Where(a =>
                    a.PhoneHash == hash &&
                    a.Phone == phone &&
                    (includeDeleted || a.Status != UserStatus.Deleted))
                .Include(u => u.Tokens)
                .Include(u => u.UserRoles).ThenInclude(u => u.Company)
                .FirstOrDefault();

            return account;
        }

        internal int? GetIdByEmail(string email)
        {
            var hash = CommonLibrary.CalculateHash(email);
            var id = Context.Users.Where(a =>
                    a.EmailHash == hash &&
                    a.Email == email &&
                    a.Status != UserStatus.Deleted)
                .Select(a => (int?)a.Id)
                .FirstOrDefault();
            return id;
        }

        public ServiceResult<UserDataPrincipal> Login(SessionEditModel viewModel, Action<UserDataPrincipal> loginAction, bool isApi = false)
        {
            var result = ServiceResult<UserDataPrincipal>.AsError("You entered an incorrect email or password");

            User account = GetAccountByEmail(viewModel.Email, includeDeleted: true);

            if (account == null)
            {
                _email.QueueMail_Distinct(RazorTemplates.AccountNotRegistered, viewModel.Email, new RazorTemplateDataModel<string> { Data = viewModel.Email });
                return result;
            }

            if (account.Status == UserStatus.Deleted)
            {
                var request = Password_ResetRequest(account);
                if (request.Success)
                {
                    result.Error = "We have sent you a forgot password email so you can reactivate your account.";
                }
                return result;
            }

            if (account.UserRoles.Count == 1 && account.UserRoles.First().Status == RoleStatus.Invited)
            {
                result.Error = "We have resent your invitation email. Please check your email to complete your registration.";

                Token_Add(account, UserTokenType.Invite, new TimeSpan(7, 0, 0, 0));
                Context.SaveChanges();

                var inviteModel = account.Adapt<InviteEditModel>();
                _email.QueueMail(RazorTemplates.InviteUser, inviteModel.Email, new RazorTemplateDataModel<InviteEditModel> { Data = inviteModel });

                return result;
            }

            if (account.UserRoles.All(x => x.CompanyId.HasValue && x.Company.IsDeleted))
            {
                return ServiceResult<UserDataPrincipal>.AsError($"Your account has been temporarily suspended due to inactivity. Please contact us at {Constants.Phone} or {Constants.Email} to reactivate it.");
            }

            if (account.IsTooManyRetries)
            {
                return result;
            }

            if (account.PasswordHash == null)
            {
                result.Error = $"A password has not been set for this account. Please check for an email sent to {viewModel.Email.ToLower()} so a password can be created.";

                Password_ResetRequest(account);

                return result;
            }

            if (!account.ConfirmPassword(viewModel.Password, _config.ProjectId.Value))
            {
                account.NumOfRetries = Math.Max(1, account.NumOfRetries + 1);
                account.LastRetryDate = DateTime.UtcNow;

                Context.SaveChanges();

                return result;
            }

            LoginRecord(account);

            if (account.Status == UserStatus.Registered)
            {
                if (_config.UserConfirmationMethod == UserConfirmationMethod.Link)
                {
                    if (account.CreatedDate < DateTime.UtcNow.AddHours(-1)) SendVerificationReminderEmail(account, isApi);
                }
                else
                {
                    if (account.CreatedDate < DateTime.UtcNow.AddMinutes(-5)) Password_OneTime(account);
                }
            }

            result.Success = true;
            result.Error = string.Empty;

            var principal = result.Result = CreatePrincipal(account, CreateUserDeviceId(account, viewModel.DeviceId));
            loginAction(principal);

            return result;
        }

        private void LoginRecord(User user)
        {
            user.NumOfRetries = 0;
            user.LastLoginDate = DateTime.UtcNow;
            user.LoginCount += 1;

            Activity_Add(Context, new UserActivity { UserId = user.Id, ActivityType = ActivityType.Create, EntityId = user.Id, EntityType = EntityType.Session });
        }

        public ServiceResult<UserDataPrincipal> LoginWithToken(UserTokenModel model, Action<UserDataPrincipal> loginAction, string deviceId = null)
        {
            var userRequest = User_GetAccountByEmailToken(model);
            if (!userRequest.Success) return ServiceResult<UserDataPrincipal>.CopyFrom(userRequest);
            var user = userRequest.Result;

            Activate(user);
            LoginRecord(user);

            var session = Session_Create(user, CreateUserDeviceId(user, deviceId), TimeSpan.FromDays(1), loginAction);
            return ServiceResult<UserDataPrincipal>.AsSuccess(session);
        }

        public ServiceResult<UserDataPrincipal> LoginWithCode(UserTokenModel model, Action<UserDataPrincipal> loginAction, string deviceId = null)
        {
            var userRequest = User_GetAccountByOneTimePassword(model);
            if (!userRequest.Success) return ServiceResult<UserDataPrincipal>.CopyFrom(userRequest);
            var user = userRequest.Result;

            Activate(user);
            LoginRecord(user);

            var session = Session_Create(user, CreateUserDeviceId(user, deviceId), TimeSpan.FromDays(1), loginAction);
            return ServiceResult<UserDataPrincipal>.AsSuccess(session);
        }

        public UserDataPrincipal CreatePrincipal(int userId)
        {
            return CreatePrincipal(GetAccount(userId), null);
        }

        public UserDataPrincipal CreatePrincipal(User user, int? userDeviceId)
        {
            var userData = CreateUserData(user, userDeviceId);
            return new UserDataPrincipal(userData);
        }

        private void ValidateAccountRolesLoaded(User user)
        {
            if (user.UserRoles == null)
            {
                throw new ArgumentException("user.AccountRoles not loaded.");
            }
        }

        public Task<string> CreateAsync(User user, int? userDeviceId, DateTime ExpiresOn)
        {
            var userData = MapUserData(user, userDeviceId);

            return _session.CreateAsync(userData, ExpiresOn);
        }

        private UserData MapUserData(User user, int? userDeviceId)
        {
            return _session.MapUserData(user, userDeviceId);
        }

        public UserData CreateUserData(User user, int? userDeviceId)
        {
            ValidateAccountRolesLoaded(user);
            var userData = MapUserData(user, userDeviceId);

            return userData;
        }

        internal int? CreateUserDeviceId(User account, string deviceId)
        {
            if (String.IsNullOrEmpty(deviceId))
                return null;

            return CreateUserDevice(account, deviceId).Id;
        }

        internal UserDevice CreateUserDevice(User account, string deviceId)
        {
            var device = Context.UserDevices.FirstOrDefault(d => d.UserId == account.Id && d.DeviceId == deviceId);
            if (device == null)
            {
                device = Context.UserDevices.Add(new UserDevice
                {
                    UserId = account.Id,
                    PinToken = Guid.NewGuid(), //Setting pin token because it is indexed.
                    DeviceId = deviceId,
                    LastLoginDate = DateTime.Now
                }).Entity;

                Context.SaveChanges();

                //Dealing with concurrency
                device = Context.UserDevices.FirstOrDefault(d => d.UserId == account.Id && d.DeviceId == deviceId);
            }

            return device;
        }

        internal List<PushNotificationDevice> UserDevice_List(List<int> userIds)
        {
            return Context.UserDevices
                .Where(x => userIds.Contains(x.UserId) && x.PushTokenId != null && x.User.Status != UserStatus.Deleted)
                .Select(x => new PushNotificationDevice { UserId = x.Id, TokenId = x.PushTokenId, Provider = x.PushProvider.Value })
                .ToList();
        }

        internal UserDataPrincipal CreateImpersonationTicket(User account, Action<UserDataPrincipal> loginAction)
        {
            var currentUser = User.UserData();
            var impersonatedUser = MapUserData(account, null);
            impersonatedUser.ImpersonatedBy(currentUser);

            var principal = new UserDataPrincipal(impersonatedUser);
            loginAction(principal);

            return principal;
        }

        public ServiceResult<UserDataPrincipal> ImpersonateCompany(int companyId, Action<UserDataPrincipal> loginAction)
        {
            var adminAccount = Context.UserRoles.FirstOrDefault(a => a.CompanyId == companyId && a.User.Status != UserStatus.Deleted && a.Role.HasFlag(Role.CompanyAdmin));

            if (adminAccount == null) return ServiceResult<UserDataPrincipal>.AsError("Company does not have administrator account that can be impersonated");

            return ImpersonateAccount(adminAccount.UserId, loginAction);
        }

        public ServiceResult<UserDataPrincipal> ImpersonateAccount(int accountId, Action<UserDataPrincipal> loginAction)
        {
            var userData = User.UserData();
            if (userData == null) return ServiceResult<UserDataPrincipal>.AsError("Not found or access denied.");
            if (accountId == userData.UserId) return ServiceResult<UserDataPrincipal>.AsError("You cannot impersonate yourself.");

            var account = this.Get<AccountViewModel>(accountId, visibleOnly: true);
            if (account == null || !userData.CanImpersonate(account))
                return ServiceResult<UserDataPrincipal>.AsError("Not found or access denied.");

            var data = this.GetAccount(accountId);

            var ticket = CreateImpersonationTicket(data, loginAction);

            return ServiceResult<UserDataPrincipal>.AsSuccess(ticket);
        }

        public ServiceResult<UserDataPrincipal> RemoveImpersonation(Action<UserDataPrincipal> loginAction)
        {
            var userData = User?.UserData();
            if (userData == null) return ServiceResult<UserDataPrincipal>.AsError();

            if (!userData.IsImpersonated())
                return ServiceResult<UserDataPrincipal>.AsError("Error, account is not impersonated");

            userData = userData.RemoveImpersonation();

            var principal = new UserDataPrincipal(userData);
            loginAction(principal);

            return ServiceResult<UserDataPrincipal>.AsSuccess(principal);
        }

        internal ServiceResult AddNewAccountRoles(User account, params RoleSelectionViewModel[] roleSelections)
        {
            var rolesRequest = CreateNewAccountRoles(account, roleSelections);
            if (!rolesRequest.Success) return ServiceResult.CopyFrom(rolesRequest);

            MergeAccountRoles(account, rolesRequest.Result, deleteUnmatched: false);

            return ServiceResult.AsSuccess();
        }

        internal ServiceResult<List<UserRole>> CreateNewAccountRoles(User account, params RoleSelectionViewModel[] roleSelections)
        {
            return CreateNewAccountRoles(account, (IList<RoleSelectionViewModel>)roleSelections);
        }

        internal ServiceResult<List<UserRole>> CreateNewAccountRoles(User account, IList<RoleSelectionViewModel> roleSelections)
        {
            var accountRoles = new List<UserRole>();

            foreach (var selectedRole in roleSelections)
            {
                if (selectedRole.Role.IsCompanyRole() || selectedRole.CompanyGuid.HasValue)
                {
                    if (selectedRole.CompanyId == null)
                    {
                        if (!String.IsNullOrEmpty(selectedRole.CompanyName))
                        {
                            using (var scope = _serviceProvider.CreateScope())
                            {
                                var db = scope.ServiceProvider.GetRequiredService<DataContext>();
                                var company = db.Companies.Add(Company.CreateNew(selectedRole.CompanyName)).Entity;
                                db.SaveChanges();
                                roleSelections.Where(x => x.Role.IsCompanyRole()).ToList().ForEach(x => x.CompanyId = company.Id);
                            }
                        }
                        else if (selectedRole.CompanyGuid.HasValue)
                        {
                            selectedRole.CompanyId = Context.Companies.Where(x => x.Guid == selectedRole.CompanyGuid.Value).Select(x => x.Id).FirstOrDefault();
                        }
                        if (selectedRole.CompanyId == null) return ServiceResult<List<UserRole>>.AsError("Company not selected for a company role");
                    }
                }
                else
                {
                    selectedRole.CompanyId = null;
                    selectedRole.CompanyName = null;
                }

                accountRoles.Add(new UserRole()
                {
                    User = account,
                    CreatedAt = DateTime.UtcNow,
                    Role = selectedRole.Role,
                    Status = selectedRole.Status,
                    CompanyId = selectedRole.CompanyId
                });
            }

            return ServiceResult<List<UserRole>>.AsSuccess(accountRoles);
        }

        private void MergeAccountRoles(User account, List<UserRole> newRoles, bool deleteUnmatched)
        {
            if (account.UserRoles == null)
            {
                throw new ApplicationException("Account roles not loaded");
            }

            Expression<Func<UserRole, UserRole, bool>> matchPredicate =
                (a, b) => (a.UserId == b.UserId || a.User == b.User)
                         && a.Role == b.Role
                         && a.CompanyId == b.CompanyId;

            if (deleteUnmatched)
            {
                var removeList = account.UserRoles.AsQueryable().AsExpandable()
                                    .Where(currentRole => !newRoles.Any(r => matchPredicate.Invoke(currentRole, r)))
                                    .ToList();

                removeList.ForEach(r =>
                {
                    account.UserRoles.Remove(r);
                    Context.UserRoles.Remove(r);
                });
            }

            foreach (var newRole in newRoles)
            {
                var existing = account.UserRoles.AsQueryable().AsExpandable()
                                          .Where(currentRole => matchPredicate.Invoke(currentRole, newRole))
                                          .FirstOrDefault();

                if (existing == null)
                {
                    account.UserRoles.Add(newRole);
                }
            }
        }

        public ServiceResult<UserData> Create(RegistrationViewModel model, bool sendEmail = true)
        {
            var createModel = model.Adapt<UserCreateModel>();

            var createAccountRequest = Create(createModel);
            var account = createAccountRequest.Result;
            if (createAccountRequest.Success)
            {
                if (!model.IsAnonymous)
                {
                    if (_config.UserConfirmationMethod == UserConfirmationMethod.Link && sendEmail) SendWelcomeEmail(account);
                }

                return ServiceResult<UserData>.AsSuccess(MapUserData(account, null));
            }
            else
            {
                if (!model.IsAnonymous && sendEmail && !String.IsNullOrEmpty(model.Email))
                    _email.QueueMail_Distinct(RazorTemplates.AccountAlreadyRegistered, model.Email, new RazorTemplateDataModel<string> { Data = model.Email }, new TimeSpan(24, 0, 0));

                return ServiceResult<UserData>.AsError("Already registered");
            }
        }

        public ServiceResult<AccountViewModel> CreateOrGet(RegistrationViewModel model, bool sendEmail = true)
        {
            int? userId = null;
            if (!String.IsNullOrEmpty(model.ExternalId)) userId = Context.Users.HasExternalId(model.ExternalId).Where(x => x.Status != UserStatus.Deleted).Select(x => (int?)x.Id).FirstOrDefault();
            if (userId == null) userId = GetIdByEmail(model.Email);

            if (userId == null)
            {
                var createRequest = Create(model, sendEmail);
                if (!createRequest.Success) return ServiceResult<AccountViewModel>.CopyFrom(createRequest);
                userId = createRequest.Result.UserId;
            }

            return ServiceResult<AccountViewModel>.AsSuccess(Get<AccountViewModel>(userId.Value, false));
        }

        public ServiceResult AccountRoles_Add(UserAddRoleModel model)
        {
            if (!IsAdmin) return ServiceResult.AsError("Not found or access denied.");

            var account = this.VisibleUsers().Where(a => a.Id == model.Id)
                            .Include(a => a.UserRoles)
                            .FirstOrDefault();

            if (account == null)
            {
                return ServiceResult.AsError("Not found or access denied.");
            }

            if (account.UserRoles.Any(x => x.Role == model.Role.Value)) return ServiceResult.AsError($"User already has role {model.Role.Value.GetDescription()}");

            var role = new UserRole();
            account.UserRoles.Add(role);
            role.Role = model.Role.Value;

            if (role.Role.IsCompanyRole())
            {
                if (model.CompanyId == null) return ServiceResult.AsError("Company must be selected for a company role");
                role.CompanyId = model.CompanyId;
            }
            else
            {
                role.CompanyId = null;
            }

            account.UpdatedDate = DateTime.UtcNow;
            Context.SaveChanges();

            Activity_Add(Context, new UserActivity { UserId = model.Id, ByUserId = UserId.Value, ActivityType = ActivityType.Create, EntityId = role.Id, EntityType = EntityType.Role });

            return ServiceResult.AsSuccess();
        }

        public ServiceResult AccountRoles_Remove(UserRemoveRoleModel model)
        {
            if (!IsAdmin) return ServiceResult.AsError("Not found or access denied.");

            var account = this.VisibleUsers().Where(a => a.Id == model.Id)
                .Include(a => a.UserRoles)
                .FirstOrDefault();

            if (account == null)
            {
                return ServiceResult.AsError("Not found or access denied.");
            }

            var userRole = account.UserRoles.Where(x => x.Role == model.Role).FirstOrDefault();

            if (userRole != null)
            {
                Context.UserRoles.Remove(userRole);
                account.UpdatedDate = DateTime.UtcNow;
                Context.SaveChanges();

                Activity_Add(Context, new UserActivity { UserId = model.Id, ByUserId = UserId.Value, ActivityType = ActivityType.Delete, EntityType = EntityType.Role, JsonData = new { userRole.Role }.ToJson() });
            }

            return ServiceResult.AsSuccess();
        }


        private ServiceResult<User> Create(UserCreateModel model)
        {
            if (model.Status == UserStatus.Anonymous && String.IsNullOrEmpty(model.Email))
            {
                model.Email = _config.EmailTemplate.Email.Replace("@", $"+{Guid.NewGuid().ToShortGuid()}@");
            }

            var account = String.IsNullOrEmpty(model.Email) ? GetAccountByPhone(model.Phone, includeDeleted: true) : GetAccountByEmail(model.Email, includeDeleted: true);

            var isInvited = (account == null && model.UserRoles.Any(x => x.Status == RoleStatus.Invited)) || (account != null && model.IsReinvite && account.UserRoles.Count == 1 && account.UserRoles.First().Status == RoleStatus.Invited);
            var inviteCompanyRole = account != null && model.IsReinvite && model.UserRoles.Any(x => x.Role.IsCompanyRole() && !account.UserRoles.Any(x => x.Role.IsIn(Role.Administrator, Role.CompanyAdmin, Role.CompanyUser)));
            if (account == null || isInvited || inviteCompanyRole || account.Status == UserStatus.Deleted || account.Status == UserStatus.Anonymous)
            {
                if (account == null)
                {
                    account = Context.Users.Add(new User() { Guid = Guid.NewGuid(), CreatedDate = DateTime.UtcNow, UpdatedDate = DateTime.UtcNow, UserRoles = new List<UserRole>() }).Entity;
                }

                if (!inviteCompanyRole)
                    model.Adapt(account);

                if (!String.IsNullOrEmpty(model.Password))
                {
                    Password_Set(account, model.Password);
                }

                var newRolesResponse = CreateNewAccountRoles(account, model.UserRoles);
                if (!newRolesResponse.Success)
                    return ServiceResult<User>.CopyFrom(newRolesResponse);

                MergeAccountRoles(account, newRolesResponse.Result, deleteUnmatched: !inviteCompanyRole);

                if (isInvited)
                {
                    account.InvitedDate = DateTime.UtcNow;
                    Token_Add(account, UserTokenType.Invite, new TimeSpan(7, 0, 0, 0));
                }
                else if (inviteCompanyRole)
                {
                    Token_Add(account, UserTokenType.Invite, new TimeSpan(365, 0, 0, 0));
                }
                else if (model.Status == UserStatus.Registered)
                {
                    if (_config.UserConfirmationMethod == UserConfirmationMethod.Link)
                        Token_Add(account, UserTokenType.Activate, new TimeSpan(14, 0, 0, 0));
                    else
                        Password_OneTime(account);
                }

                if (model.ProfilePhotoFile != null) account.ProfilePhotoPath = _fileStorage.Save(new StorageCommand { Folder = ProfilePhotoFolder }.SetHttpPostedFileSource(model.ProfilePhotoFile));
                else if (!String.IsNullOrEmpty(model.ProfilePhotoUrl)) account.ProfilePhotoPath = _fileStorage.Save(new StorageCommand { Folder = ProfilePhotoFolder }.SetUrlSource(model.ProfilePhotoUrl));

                Context.SaveChanges();

                Activity_Add(new UserActivity { UserId = account.Id, ActivityType = ActivityType.Create, EntityId = account.Id, EntityType = EntityType.User });

                return ServiceResult<User>.AsSuccess(account);
            }
            return ServiceResult<User>.AsError(account, String.IsNullOrEmpty(model.Email) ? "Phone is already registered" : "Email is already registered");
        }

        internal static async Task<ServiceResult<User>> Create(DataContext context, string email, string firstName, string lastName, Role role)
        {
            var user = new User
            {
                Guid = Guid.NewGuid(),
                CreatedDate = DateTime.UtcNow,
                UpdatedDate = DateTime.UtcNow,
                Email = email,
                FirstName = firstName,
                LastName = lastName,
                Status = UserStatus.Registered,
                UserRoles =
                [
                    new UserRole
                    {
                        Role = role,
                        CreatedAt = DateTime.UtcNow,
                        Status = RoleStatus.Invited
                    }
                ]
            };
            context.Users.Add(user);
            await context.SaveChangesAsync();

            return ServiceResult<User>.AsSuccess(user);
        }

        private void SendWelcomeEmail(User account, bool isApi = false)
        {
            if (String.IsNullOrEmpty(account.Email)) return;

            var companyId = account.GetLatestUserRole()?.CompanyId;

            _email.QueueMail(RazorTemplates.WelcomeEmail, account.Email, new RazorTemplateDataModel<RegistrationCompleteViewModel>
            {
                Data = new RegistrationCompleteViewModel
                {
                    FirstName = account.FirstName,
                    Email = account.Email,
                    Token = account.GetToken(UserTokenType.Activate),
                    IsApi = isApi
                }
            });
        }

        public ServiceResult Activate(UserTokenModel model)
        {
            var userRequest = User_GetAccountByEmailToken(model);
            if (!userRequest.Success) return ServiceResult.CopyFrom(userRequest);

            return Activate(userRequest.Result);
        }

        internal ServiceResult Activate(User user)
        {
            if (user != null && user.Status == UserStatus.Registered)
            {
                user.Status = UserStatus.Activated;
                user.ActivatedDate = DateTime.UtcNow;
                Context.SaveChanges();

                if (_config.UserConfirmationMethod == UserConfirmationMethod.OneTimePassword) SendWelcomeEmail(user);

                if (_config.HasMasterCompany && user.HasCompanyLoaded())
                {
                    var masterCompanyId = user.GetFirstCompany().MasterCompanyId;
                    if (masterCompanyId.HasValue)
                        QueueCompanyAdminsMail(masterCompanyId.Value, RazorTemplates.MasterCompany_NewRegistration, new RazorTemplateDataModel<AccountViewModel>(user.Adapt<AccountViewModel>()));
                }

                Activity_Add(new UserActivity { UserId = user.Id, ActivityType = ActivityType.Activate, EntityId = user.Id, EntityType = EntityType.User });

                var sessions = Context.UserSessions.Where(x => x.UserId == user.Id).ToList();
                foreach (var session in sessions) _session.ClearSessionCache(session.SessionId.ToString());
            }

            return ServiceResult.AsSuccess();
        }

        public async Task SoftDeleteAsync(int userId)
        {
            var user = await Context.Users
                .Include(x => x.UserRoles)
                .Include(x => x.OAuths)
                .Where(x => x.Id == userId)
                .FirstAsync();

            if (user != null)
            {
                user.Status = UserStatus.Deleted;
                user.ClosedDate = DateTime.UtcNow;
                user.UpdatedDate = DateTime.UtcNow;

                user.FirstName = null;
                user.LastName = null;
                user.Email = $"{Guid.NewGuid()}@{new Uri(_config.PublicUrl).Domain()}";
                user.Phone = null;
                user.ProfilePhotoPath = null;

                if (user.UserRoles.Any()) Context.UserRoles.RemoveRange(user.UserRoles);

                foreach (var oauth in user.OAuths)
                {
                    if (oauth.Provider == Models.Api.OAuth.OAuthProvider.Apple)
                    {
                        await this.OAuth_Revoke(oauth);
                    }
                    Context.UserOAuths.Remove(oauth);
                }

                await Context.SaveChangesAsync();
            }
        }

        public ServiceResult Purge(int userId)
        {
            var user = Context.Users
                .Include(x => x.UserRoles)
                .Include(x => x.Sessions)
                .Include(x => x.Tokens)
                .Include(x => x.Activities)
                .Include(x => x.Devices)
                .Include(x => x.OAuths)
                .Where(x => x.Id == userId)
                .FirstOrDefault();
            if (user != null)
            {
                if (user.UserRoles.Any()) Context.UserRoles.RemoveRange(user.UserRoles);
                if (user.Sessions.Any()) Context.UserSessions.RemoveRange(user.Sessions);
                if (user.Tokens.Any()) Context.UserTokens.RemoveRange(user.Tokens);
                if (user.Activities.Any()) Context.UserActivities.RemoveRange(user.Activities);
                if (user.Devices.Any()) Context.UserDevices.RemoveRange(user.Devices);
                if (user.OAuths.Any()) Context.UserOAuths.RemoveRange(user.OAuths);

                Context.PushNotifications.Where(x => x.UserId == userId).ExecuteDelete();

                var logs = Context.ErrorLogs.Where(x => x.UserId == userId).ToList();
                if (logs.Any()) Context.ErrorLogs.RemoveRange(logs);

                var emails = Context.Emails.Where(x => x.UserId == userId).ToList();
                if (emails.Any()) Context.Emails.RemoveRange(emails);

                var emailUsers = Context.EmailUsers.Where(x => x.UserId == userId).ToList();
                if (emailUsers.Any()) Context.EmailUsers.RemoveRange(emailUsers);

                var sms = Context.SmsQueue.Where(x => x.UserId == userId).ToList();
                if (sms.Any()) Context.SmsQueue.RemoveRange(sms);
                Context.SaveChanges();

                Context.Users.Remove(user);
                Context.SaveChanges();
            }
            return ServiceResult.AsSuccess();
        }

        public T Get<T>(int id, bool visibleOnly) where T : class, new()
        {
            var query = visibleOnly ? this.VisibleUsers() : Context.Users;

            return query.Where(a => a.Id == id)
                        .Materialize<User, T>()
                        .FirstOrDefault();
        }

        public ServiceResult<AccountDetailsEditModel> GetForEdit(int accountId, bool visibleOnly = true)
        {
            var record = Get<AccountDetailsEditModel>(accountId, visibleOnly);

            if (record == null) return ServiceResult<AccountDetailsEditModel>.AsError("Account not found or access denied.");

            return ServiceResult<AccountDetailsEditModel>.AsSuccess(record);
        }

        public ServiceResult Update_Status(int userId, UserStatus status, bool isApi = false)
        {
            var user = GetAccount(userId);

            if (user == null) return ServiceResult.AsError("Not found");

            if (user.Status == UserStatus.Anonymous && status == UserStatus.Registered)
            {
                Token_Add(user, UserTokenType.Activate, new TimeSpan(14, 0, 0, 0));
                SendWelcomeEmail(user, isApi);
            }
            user.Status = status;
            Context.SaveChanges();

            return ServiceResult.AsSuccess();
        }

        public ServiceResult Update(AccountDetailsEditModel model, int userId, bool onBehalfOfUser = false, bool visibleOnly = true)
        {
            var currentSession = this.User?.Session();

            if (Exists(model.Email, userId))  return ServiceResult.AsError("The email address chosen is already registered");

            var query = visibleOnly ? this.VisibleUsers() : Context.Users;

            var user = query
                .Where(a => a.Id == userId)
                .Include(a => a.UserRoles)
                .ThenInclude((UserRole r) => r.Company)
                .FirstOrDefault();

            if (user == null) return ServiceResult.AsError("Not found");

            if (model.ProfilePhotoFile != null)
            {
                model.ProfilePhotoPath = _fileStorage.Save(new StorageCommand { Folder = ProfilePhotoFolder }.SetHttpPostedFileSource(model.ProfilePhotoFile));
            }

            user = model.Adapt(user);
            Context.SaveChanges();

            if (!onBehalfOfUser)
            {
                _session.ClearSessionCache(currentSession?.Id);
            }

            return ServiceResult.AsSuccess();
        }

        public async Task<ServiceResult<object>> ProfilePhoto_Add(int id, ImageFileModel model)
        {
            var user = await Context.Users.Where(a => a.Id == id).FirstOrDefaultAsync();

            if (user != null)
            {
                if (!String.IsNullOrEmpty(user.ProfilePhotoPath))
                    await _fileStorage.DeleteAsync(user.ProfilePhotoPath);

                user.ProfilePhotoPath = await _fileStorage.SaveAsync(new StorageCommand { Folder = ProfilePhotoFolder }.SetHttpPostedFileSource(model.ImageFile));

                await Context.SaveChangesAsync();
            }

            return ServiceResult<object>.AsSuccess();
        }

        public async Task<ServiceResult<object>> ProfilePhoto_Delete(int id)
        {
            var user = await Context.Users.Where(a => a.Id == id).FirstOrDefaultAsync();

            if (user != null && !String.IsNullOrEmpty(user.ProfilePhotoPath))
            {
                await _fileStorage.DeleteAsync(user.ProfilePhotoPath);
                user.ProfilePhotoPath = null;
                await Context.SaveChangesAsync();
            }

            return ServiceResult<object>.AsSuccess();
        }

        internal User GetAccount(int? id, bool includeDeleted = false, bool visibleUsers = false)
        {
            if (id == null)
                return null;

            var query = visibleUsers ? VisibleUsers(this).Where(a => a.Id == id) : Context.Users.Where(a => a.Id == id);

            if (!includeDeleted)
                query = query.Where(a => a.Status != UserStatus.Deleted);

            var account = query
                .Include(a => a.Tokens)
                .Include(a => a.UserRoles)
                .ThenInclude((UserRole r) => r.Company)
                .FirstOrDefault();

            return account;
        }

        public bool Exists(string email, int? accountId = null)
        {
            if (String.IsNullOrEmpty(email)) return false;
            var hash = CommonLibrary.CalculateHash(email);
            var query = Context.Users.Where(a => a.EmailHash == hash && a.Email == email);
            if (accountId.HasValue) query = query.Where(a => a.Id != accountId);
            else query = query.Where(a => a.Status != UserStatus.Deleted);
            return query.Any();
        }

        public bool Exists_Phone(string phone, int accountId)
        {
            if (String.IsNullOrEmpty(phone)) return false;
            var hash = Data.EmailAccount.User.GetPhoneHash(phone);
            return Context.Users.Any(a => a.PhoneHash == hash && a.Id != accountId && a.Phone == phone && a.Status != UserStatus.Deleted);
        }

        public void SendVerificationReminderEmail(int accountId, TimeSpan? timeout = null)
        {
            var account = this.GetAccount(accountId);
            this.SendVerificationReminderEmail(account, timeout: timeout);
        }

        internal void SendVerificationReminderEmail(User account, bool isApi = false, TimeSpan? timeout = null)
        {
            var token = account.Tokens.Where(t => t.Type == UserTokenType.Activate && t.Expiry > DateTime.UtcNow).FirstOrDefault();
            var emailModel = new RazorTemplateDataModel<RegistrationCompleteViewModel>(new RegistrationCompleteViewModel { FirstName = account.FirstName, Email = account.Email, IsApi = isApi });
            if (token == null)
            {
                var guid = Token_Add(account, UserTokenType.Activate, new TimeSpan(7, 0, 0, 0));
                emailModel.Data.Token = guid.ToShortGuid();
                _email.QueueMail(RazorTemplates.VerificationReminder, account.Email, emailModel);
            }
            else
            {
                emailModel.Data.Token = token.Token.ToShortGuid();
                _email.QueueMail_Distinct(RazorTemplates.VerificationReminder, account.Email, emailModel, timeout ?? new TimeSpan(24, 0, 0));
            }
        }

        public UserDataPrincipal Session_Create(int id, int? userDeviceId, TimeSpan expiry, Action<UserDataPrincipal> loginAction)
        {
            var user = GetAccount(id);
            return Session_Create(user, userDeviceId, expiry, loginAction);
        }

        internal UserDataPrincipal Session_Create(User user, int? userDeviceId, TimeSpan expiry, Action<UserDataPrincipal> loginAction)
        {
            var principal = CreatePrincipal(user, userDeviceId);
            //TODO: await async
            principal.Id = TaskHelper.GetResultSafeSync(() => _session.CreateAsync(principal.UserData, DateTime.UtcNow.Add(expiry)));
            loginAction(principal);

            return principal;
        }

        internal void Session_Replace(string id, User user, int? userDeviceId)
        {
            ValidateAccountRolesLoaded(user);

            var userData = MapUserData(user, userDeviceId);
            TaskHelper.GetResultSafeSync(() => _session.ReplaceAsync(id, userData));
        }

        public void Session_Clear(string id)
        {
            _session.ClearSessionCache(id);
        }

        public void Session_Clear(int userId)
        {
            var sessionIds = Context.UserSessions.Where(s => s.UserId == userId).Select(s => s.SessionId).ToList();
            foreach (var sessionId in sessionIds)
            {
                _session.ClearSessionCache(sessionId.ToString());
            }
        }

        public async Task Anonymous_CleanAsync(ITaskExecutionInfo executionInfo)
        {
            executionInfo.SendAliveSignal();
            if (executionInfo.IsCancellationRequested)
                return;

            if (_config.PurgeOldAnonymousAccounts)
            {
                //Delete old anonymous accounts
                var oneMonthAgo = DateTime.UtcNow.AddMonths(-1);
                var users = await Context.Users
                    .Where(x => x.Status == UserStatus.Anonymous && ((x.CreatedDate < oneMonthAgo && x.LastLoginDate == null) || x.LastLoginDate < oneMonthAgo))
                    .Take(50)
                    .Select(x => x.Id)
                    .ToListAsync();

                users.ForEach(x => Purge(x));
            }
        }
    }

    public class AccountServiceMappingConfig : IRegister
    {
        public void Register(TypeAdapterConfig config)
        {
            //Setters compute these from FirstName, LastName, Email, ExternalId, StripeId and Phone, so nothing may map into them
            config.ForDestinationType<User>()
                .Ignore(dest => dest.FullName, dest => dest.FirstNameIndex, dest => dest.LastNameIndex, dest => dest.FullNameIndex,
                    dest => dest.EmailHash, dest => dest.ExternalIdHash, dest => dest.StripeIdHash, dest => dest.PhoneHash);

            config.NewConfig<UserRole, UserRoleModel>()
                .Map(dest => dest.MasterCompanyId, src => src.Company != null ? src.Company.MasterCompanyId : null)
                .Map(dest => dest.CompanyName, src => src.Company != null ? src.Company.Name : null)
                .Map(dest => dest.CompanyIsDeleted, src => src.Company != null ? src.Company.IsDeleted : (bool?)null);
            config.NewConfig<UserRole, RoleSelectionViewModel>()
                .Map(dest => dest.CompanyName, src => src.Company != null ? src.Company.Name : null)
                .Map(dest => dest.CompanyGuid, src => src.Company != null ? src.Company.Guid : (Guid?)null);
            config.NewConfig<UserRole, InviteRoleViewModel>()
                .Map(dest => dest.CompanyName, src => src.Company != null ? src.Company.Name : null);

            config.NewConfig<User, UserData>()
                .Map(dest => dest.UserId, src => src.Id)
                .Map(dest => dest.CurrentRoles, src => src.UserRoles == null ? new List<UserRole>() : src.UserRoles.Where(x => x.CompanyId == null || x.Company == null || !x.Company.IsDeleted).ToList())
                .AfterMapping((src, dest) =>
                {
                    if (!dest.CurrentRoles.Any()) dest.SetCurrentRoles(new List<UserRoleModel> { new UserRoleModel { Role = Role.User } });
                    var company = src.GetFirstCompany();
                    if (company != null)
                    {
                        dest.CompanyId = company.Id;
                        dest.CompanyLogoPath = company.LogoPath;
                        dest.CompanyName = company.Name;
                        dest.CompanyIsSetup = company.IsSetup;
                        dest.Timezone = company.Timezone;
                        dest.IsMasterCompany = company.IsMasterCompany;
                    }
                });

            config.NewConfig<User, AccountViewModel>()
                .Map(dest => dest.UserRoles, src => src.UserRoles ?? new List<UserRole>());
            config.NewConfig<AccountViewModel, User>()
                .Ignore(dest => dest.UserRoles);
            config.NewConfig<User, UserBasicModel>();

            config.NewConfig<AccountDetailsEditModel, User>()
                .Map(dest => dest.UpdatedDate, src => DateTime.UtcNow)
                .IgnoreIf((src, dest) => src.ProfilePhotoFile == null, dest => dest.ProfilePhotoPath);

            config.NewConfig<UserActivity, UserActivityViewModel>()
                .Map(dest => dest.Account, src => src.User)
                .Map(dest => dest.ByUser, src => src.ByUser == null ? "Self" : src.ByUser.FullName + "<br/>" + src.ByUser.Email);
            config.NewConfig<UserActivityViewModel, UserActivity>()
                .Ignore(dest => dest.User, dest => dest.ByUser);

            config.NewConfig<AccountViewModel, RegistrationViewModel>();

            config.NewConfig<RegistrationViewModel, UserCreateModel>()
                .Map(dest => dest.Status, src => src.IsAnonymous ? UserStatus.Anonymous : UserStatus.Registered)
                .AfterMapping((src, dest) =>
                {
                    dest.UserRoles = [new RoleSelectionViewModel { Role = src.Roles, CompanyName = src.CompanyName, CompanyGuid = src.CompanyGuid }];
                });
            config.NewConfig<InviteEditModel, UserCreateModel>()
                .Map(dest => dest.Status, src => src.IsAnonymous ? UserStatus.Anonymous : UserStatus.Registered)
                .AfterMapping((src, dest) =>
                {
                    dest.UserRoles = [new RoleSelectionViewModel { Role = src.InviteRole.Role.Value, CompanyName = src.InviteRole.CompanyName, CompanyId = src.InviteRole.CompanyId, Status = src.IsAnonymous ? null : RoleStatus.Invited }];
                });

            config.NewConfig<UserCreateModel, User>()
                .Ignore(dest => dest.UserRoles);

            config.NewConfig<InviteEditModel, User>()
                .Map(dest => dest.InvitedDate, src => DateTime.UtcNow)
                .Map(dest => dest.Status, src => UserStatus.Registered);

            config.NewConfig<User, InviteEditModel>()
                .Map(dest => dest.InviteRole, src => src.UserRoles != null ? src.GetLatestUserRole() : null)
                .Map(dest => dest.Token, src => src.Tokens != null ? src.GetToken(UserTokenType.Invite) : null);

            config.NewConfig<InviteUploadItemModel, InviteEditModel>();
        }
    }
}