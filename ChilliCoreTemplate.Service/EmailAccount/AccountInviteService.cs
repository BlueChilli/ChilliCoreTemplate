using ChilliCoreTemplate.Data.EmailAccount;
using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Models.EmailAccount;
using ChilliSource.Cloud.Core;
using ChilliSource.Cloud.Core.LinqMapper;
using ChilliSource.Cloud.Web;
using ChilliSource.Core.Extensions;
using CsvHelper;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace ChilliCoreTemplate.Service.EmailAccount
{
    public partial class AccountService
    {
        public List<AccountViewModel> GetPendingInvites()
        {
            return VisibleUsers()
                .Where(a => a.Status != UserStatus.Deleted && a.UserRoles.Any(r => r.Status == RoleStatus.Invited))
                .OrderBy(a => a.InvitedDate)
                .Materialize<User, AccountViewModel>()
                .ToList();
        }

        public ServiceResult<AccountViewModel> Invite(InviteEditModel model, bool sendEmail, bool isReInvite = false)
        {
            var createModel = _mapper.Map<UserCreateModel>(model);
            createModel.IsReinvite = isReInvite;

            var createAccountRequest = Create(createModel);
            if (createAccountRequest.Success)
            {
                var account = createAccountRequest.Result;
                model.Token = account.GetToken(UserTokenType.Invite);
                model.Inviter = User?.Identity?.Name;
                var role = model.InviteRole;
                if (role.CompanyId.HasValue && role.CompanyName == null)
                {
                    role.CompanyName = Context.Companies.Where(x => x.Id == role.CompanyId.Value).Select(x => x.Name).FirstOrDefault();
                }

                if (sendEmail)
                {
                    if (String.IsNullOrEmpty(account.Email)) return ServiceResult<AccountViewModel>.AsError("Account is missing email address to send invite");
                    _email.QueueMail(RazorTemplates.InviteUser, account.Email, new RazorTemplateDataModel<InviteEditModel> { Data = model });
                }

                return ServiceResult<AccountViewModel>.AsSuccess(_mapper.Map<AccountViewModel>(account));
            }
            else
            {
                return ServiceResult<AccountViewModel>.AsError("Account already exists");
            }
        }

        public ServiceResult Invite_Resend(UserTokenModel model)
        {
            var user = GetAccountByEmail(model.Email, includeDeleted: true);
            var inviteModel = _mapper.Map<InviteEditModel>(user);
            return ServiceResult.CopyFrom(Invite(inviteModel, sendEmail: true));
        }

        public ServiceResult<AccountViewModel> Invite_Resend(int id)
        {
            var account = GetAccount(id, visibleUsers: true);
            if (account == null) return ServiceResult<AccountViewModel>.AsError("User not found");
            var model = _mapper.Map<InviteEditModel>(account);
            return Invite(model, sendEmail: true, isReInvite: true);
        }

        public ServiceResult<UserData> Invite_Confirm(ResetPasswordViewModel model)
        {
            var user = Context.Users.FirstOrDefault(a => a.Email == model.Email);
            if (user == null || user.Status == UserStatus.Deleted) return ServiceResult<UserData>.AsError("Your invitation has been cancelled.");

            var result = this.Password_Reset(model); //Reset of password will confirm the account
            if (!result.Success) return ServiceResult<UserData>.AsError("Your invitation has expired. Please request another invitation.");

            return ServiceResult<UserData>.AsSuccess(MapUserData(user, null));
        }

        private void Invite_Confirm(User user, string token = null)
        {
            var tokenKey = token == null ? null : ShortGuid.Decode(token);
            var invitedRoles = user.UserRoles.Where(x => x.Status == RoleStatus.Invited && (tokenKey == null || (x.Tokens != null && x.Tokens.Any(t => t.Token == tokenKey)))).ToList();
            if (invitedRoles.Any())
            {
                invitedRoles.ForEach(x => x.Status = null);
                if (user.Status == UserStatus.Registered)
                {
                    user.Status = UserStatus.Activated;
                    user.ActivatedDate = DateTime.UtcNow;
                }

                Activity_Add(new UserActivity { UserId = user.Id, ActivityType = ActivityType.Activate, EntityId = user.Id, EntityType = EntityType.User });
            }
        }

        public ServiceResult Invite_Confirm_Validate(UserTokenModel model)
        {
            var user = GetAccountByEmail(model.Email, includeDeleted: true);
            if (user == null) return ServiceResult.AsError($"Invitation not found for {model.Email}");
            if (user.Status == UserStatus.Deleted) return ServiceResult.AsError("Your invitation has been cancelled.");
            if (user.Status == UserStatus.Activated) return ServiceResult.AsError($"Account {model.Email} already has a password set. Click login to go to the login page.");

            return Token_Validate(user, model.Token);
        }

        public ServiceResult<int> Invite_Upload(InviteUploadModel model)
        {
            var result = 0;
            try
            {
                using (var inputStream = model.InviteFile.OpenReadStream())
                using (var reader = new CsvReader(new StreamReader(inputStream), CultureInfo.InvariantCulture))
                {
                    var users = reader.GetRecords<InviteUploadItemModel>().ToList();

                    foreach (var user in users)
                    {
                        if (user.Role == Role.Administrator) continue;

                        var inviteModel = _mapper.Map<InviteEditModel>(user);
                        //inviteModel.CompanyId = Context.Companies.FirstOrDefault(c => c.Name == user.CompanyName)?.Id;
                        //if (inviteModel.CompanyId == null) continue;

                        inviteModel.InviteRole = new InviteRoleViewModel()
                        {
                            Role = user.Role
                        };

                        var invite = Invite(inviteModel, sendEmail: false);
                        if (invite.Success) result++;
                    }

                    return ServiceResult<int>.AsSuccess(result);
                }
            }
            catch (Exception ex)
            {
                return ServiceResult<int>.AsError(ex.Message);
            }
        }

        //public ServiceResult<UserImportResultModel> ImportUsers(UserImportModel model)
        //{
        //    var errors = new List<string>();
        //    var csvConfig = new CsvConfiguration(CultureInfo.InvariantCulture) { HasHeaderRecord = true, TrimOptions = TrimOptions.Trim };
        //    var users = new List<UserCreateModel>();
        //    int rowCount = 0;
        //    var imported = new List<UserImportedModel>();

        //    try
        //    {
        //        using (var inputStream = model.CsvFile.OpenReadStream())
        //        using (var reader = new CsvReader(new StreamReader(inputStream), csvConfig))
        //        {
        //            reader.Read();
        //            reader.ReadHeader();
        //            var headerRow = reader.Context.Reader.HeaderRecord;
        //            while (reader.Read())
        //            {
        //                var user = new UserCreateModel();
        //                rowCount++;
        //                var columns = reader.Context.Reader.ColumnCount;
        //                if (columns != headerRow.Count())
        //                {
        //                    return ServiceResult<UserImportResultModel>.AsError(error: $"Error in row {rowCount}. Each row must contain the same number of columns as the header row. Found {columns}, expected {headerRow.Count()}.");
        //                }

        //                for (int i = 0; i < columns; i++)
        //                {
        //                    var data = reader.GetField(i);
        //                    if (!Enum.TryParse<ColumnNameEnum>(headerRow[i].RemoveSpaces(), true, out var header))
        //                    {
        //                        return ServiceResult<UserImportResultModel>.AsError(error: $"Error parsing header row found {headerRow[i].RemoveSpaces()} expecting Email, FirstName, LastName, or Role.");
        //                    }
        //                    switch (header)
        //                    {
        //                        case ColumnNameEnum.LastName:
        //                            user.LastName = ValidateField(errors, rowCount, data, header, 25);
        //                            break;
        //                        case ColumnNameEnum.FirstName:
        //                            user.FirstName = ValidateField(errors, rowCount, data, header, 25);
        //                            break;
        //                        case ColumnNameEnum.Email:
        //                            user.Email = ValidateEmail(errors, rowCount, data, header, 100);
        //                            break;
        //                    }
        //                }
        //                if (errors.Count > 0) return ServiceResult<UserImportResultModel>.AsError(error: String.Join("<br>", errors));
        //                users.Add(user);
        //            }
        //        }
        //        foreach (var user in users)
        //        {
        //            user.Status = model.Status.Value;
        //            if (model.Roles != null)
        //            {
        //                user.UserRoles.Add(new RoleSelectionViewModel()
        //                {
        //                    Role = model.Roles.Value,
        //                    CompanyId = model.CompanyId
        //                });
        //            }

        //            var createAccountRequest = Create(user);
        //            if (createAccountRequest.Success)
        //            {
        //                var account = createAccountRequest.Result;
        //                imported.Add(new UserImportedModel
        //                {
        //                    Email = account.Email,
        //                    FirstName = account.FirstName,
        //                    LastName = account.LastName,
        //                    //InviteUrl = model.Status.Value == UserStatus.Invited ? _config.ResolveUrl("~/EmailAccount/ConfirmInvite", new UserTokenModel
        //                    //{
        //                    //    Token = account.GetToken(UserTokenType.Invite),
        //                    //    Email = account.Email
        //                    //}) : ""
        //                });
        //            }
        //        }
        //    }
        //    catch (Exception ex)
        //    {
        //        ex.LogException();
        //        return ServiceResult<UserImportResultModel>.AsError(error: ex.Message);
        //    }

        //    var path = _fileStorage.Save(new StorageCommand { Extension = ".csv", Folder = "Temp" }.SetByteArraySource(Encoding.UTF8.GetBytes(imported.ToCsvFile())));
        //    var result = new UserImportResultModel
        //    {
        //        Processed = rowCount,
        //        Invited = imported.Count(),
        //        Path = path
        //    };
        //    return ServiceResult<UserImportResultModel>.AsSuccess(result);
        //}

        //public byte[] ImportUsersResult(string path)
        //{
        //    if (_fileStorage.Exists(path))
        //    {
        //        var data = _fileStorage.GetContent(path);
        //        _fileStorage.Delete(path);
        //        return data.ReadToByteArray();
        //    }
        //    return null;
        //}

        private string ValidateField(List<string> errors, int rowCount, string data, ColumnNameEnum header, int maxLength, bool isRequired = true)
        {
            if (isRequired && String.IsNullOrWhiteSpace(data)) errors.Add($"{header.GetDescription()} in line {rowCount} is empty.");
            if (data.Length > maxLength) errors.Add($"{header.GetDescription()} in line {rowCount} is too long.");
            return data;
        }

        private string ValidateEmail(List<string> errors, int rowCount, string data, ColumnNameEnum header, int maxLength)
        {
            ValidateField(errors, rowCount, data, header, maxLength);
            if (!new EmailAddressWebAttribute().IsValid(data))
            {
                errors.Add($"{header.GetDescription()} in line {rowCount} is not valid.");
                return null;
            }
            return data;
        }

        private enum ColumnNameEnum
        {
            LastName,
            FirstName,
            Email,
        }

        private class UserImportedModel
        {
            public string FirstName { get; set; }

            public string LastName { get; set; }

            public string Email { get; set; }

            public string InviteUrl { get; set; }
        }

    }
}
