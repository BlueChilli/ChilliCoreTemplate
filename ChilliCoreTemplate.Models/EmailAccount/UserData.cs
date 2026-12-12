using ChilliCoreTemplate.Models.Api;
using ChilliSource.Core.Extensions;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ChilliCoreTemplate.Models.EmailAccount
{
    public class UserData
    {
        private UserRoleModel[] _currentRoles = new UserRoleModel[0];

        public UserData() { }

        public UserData(IEnumerable<UserRoleModel> roles)
        {
            this.SetCurrentRoles(roles);
        }

        public void SetCurrentRoles(IEnumerable<UserRoleModel> roles)
        {
            this._currentRoles = roles.Select(r => (UserRoleModel)r.Clone()).ToArray();
        }

        public UserRoleModel[] CurrentRoles { get { return _currentRoles; } set { this.SetCurrentRoles(value); } }

        public List<Role> Roles => this._currentRoles.Select(r => r.Role).ToList();

        public int UserId { get; set; }

        public UserStatus Status { get; set; }

        public bool IsMfaVerified { get; set; }

        public string Name => $"{FirstName} {LastName}".Trim();

        public string FirstName { get; set; }

        public string LastName { get; set; }

        public string Email { get; set; }

        public string Phone { get; set; }

        public string ProfilePhotoPath { get; set; }

        public string Timezone { get; set; }

        public int? CompanyId { get; set; }

        public string CompanyLogoPath { get; set; }

        public string CompanyName { get; set; }

        public bool CompanyIsSetup { get; set; }

        public bool IsMasterCompany { get; set; }

        public UserData Impersonator { get; set; }

        public int? UserDeviceId { get; set; }

        internal string IdentityName()
        {
            return String.IsNullOrEmpty(Name) ? "Unknown" : Name;
        }

        public UserData Clone()
        {
            var clone = (UserData)this.MemberwiseClone();
            clone.SetCurrentRoles(this.CurrentRoles);

            clone.Impersonator = this.Impersonator != null ? this.Impersonator.Clone() : null;
            return clone;
        }

        public UserData GetImpersonator()
        {
            if (Impersonator != null) return Impersonator;
            return this;
        }

        public bool IsImpersonated()
        {
            return (Impersonator != null && Impersonator.UserId != this.UserId);
        }

        public void ImpersonatedBy(UserData currentUser)
        {
            if (currentUser != null)
            {
                this.Impersonator = currentUser.Clone();
                this.IsMfaVerified = this.ImpersonationChain().Any(x => x.IsMfaVerified);
            }
        }

        /// <summary>The session data to restore when impersonation stops: a copy of the impersonator, or this when not impersonated.</summary>
        public UserData RemoveImpersonation()
        {
            return this.Impersonator == null ? this : this.Impersonator.Clone();
        }

        public bool CanImpersonate(AccountViewModel target)
        {
            return target.Id != UserId && target.Status != UserStatus.Deleted && this.CurrentRoles.Any(currentRole => target.UserRoles.Any(targetRole => currentRole.CanImpersonate(targetRole)));
        }

        private IEnumerable<UserRoleApiModel> GetCurrentRolesApiModel()
        {
            return this.CurrentRoles.Select(r => new UserRoleApiModel() { Role = r.Role, CompanyId = r.CompanyId });
        }

        public  ImpersonatorSummaryApiModel ImpersonatorSummary(UserData impersonator)
        {
            if (impersonator == null) return null;
            return new ImpersonatorSummaryApiModel
            {
                FirstName = impersonator.FirstName,
                LastName = impersonator.LastName,
                Roles = impersonator.GetCurrentRolesApiModel().ToList(),
                Email = impersonator.Email
            };
        }

        public List<UserData> ImpersonationChain()
        {
            var chain = new List<UserData>();
            var user = this;
            while (user.IsImpersonated())
            {
                chain.Insert(0, user.Impersonator);
                user = user.Impersonator;
            }
            return chain;
        }

        public bool IsInRole(Role role)
        {
            return this.CurrentRoles.Any(r => r.Role == role);
        }

        public bool IsInRole(UserRoleModel accountRoleModel)
        {
            return this.CurrentRoles.Any(r => r.Equals(accountRoleModel));
        }

        public IEnumerable<int?> GetCompanyIds()
        {
            return this.CurrentRoles.Where(r => r.Role.IsCompanyRole() && r.CompanyId != null)
                       .Select(r => r.CompanyId);
        }
    }

    public class UserRoleModel : ICloneable
    {
        public Role Role { get; set; }

        public RoleStatus? Status { get; set; }

        public int? CompanyId { get; set; }

        public int? MasterCompanyId { get; set; }

        public string CompanyName { get; set; }

        public bool? CompanyIsDeleted { get; set; }

        public bool CanImpersonate(UserRoleModel other)
        {
            if (this.Role.IsCompanyRole())
            {
                if (this.CompanyId == other.CompanyId && this.Role == Role.CompanyAdmin && other.Role.IsIn(Role.CompanyUser)) return true;
                if (this.CompanyId == other.MasterCompanyId) return this.Role == Role.CompanyAdmin;
                return false;
            }

            return this.Role == Role.Administrator && other.Role != Role.Administrator && (other.CompanyIsDeleted == null || !other.CompanyIsDeleted.Value);
        }

        public override bool Equals(object obj)
        {
            var cast = (obj as UserRoleModel);
            if (cast == null)
                return false;

            return this.Role == cast.Role && this.CompanyId == cast.CompanyId;
        }

        public object Clone()
        {
            return this.MemberwiseClone();
        }
    }
}

