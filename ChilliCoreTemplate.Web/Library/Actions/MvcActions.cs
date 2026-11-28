using ChilliCoreTemplate.Models;
using Microsoft.AspNetCore.Mvc;
using System;
using System.Collections.Generic;

namespace ChilliCoreTemplate.Web
{
    public static class Mvc
    {
        public static readonly RootActions Root = new RootActions();
        public static readonly AdminActions Admin = new AdminActions();
        public static readonly CompanyActions Company = new CompanyActions();
    }

    public class RootActions : MvcActionContainer
    {
        public RootActions() : base(area: null) { }

        public readonly IMvcActionDefinition Public_Index = MvcAction();
        public readonly IMvcActionDefinition Public_DownloadApp = MvcAction();

        public readonly IMvcActionDefinition Error_Index = MvcAction();
        public readonly IMvcActionDefinition Error_Message = MvcAction();

        public readonly IMvcActionDefinition EmailAccount_Login = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_LoginOAuth = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_LoginWithToken = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_ChooseRole = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_SelectRole = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_Registration = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_RegistrationOAuth = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_RegistrationActivationSent = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_RegistrationComplete = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_ForgotPassword = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_ForgotPasswordSent = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_ResetPassword = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_ResetPasswordSuccess = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_Invite_Confirm = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_Invite_ConfirmSuccess = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_Invite_Resend = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_Details = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_ChangePassword = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_ChangeDetails = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_Logout = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_EmailRedirect = MvcAction();
        public readonly IMvcActionDefinition EmailAccount_EmailUnsubscribe = MvcAction();

        public readonly IMvcActionDefinition Mfa_Entry = MvcAction();
        public readonly IMvcActionDefinition Mfa_Enable = MvcAction();
        public readonly IMvcActionDefinition Mfa_Confirm = MvcAction();
        public readonly IMvcActionDefinition Mfa_Remove = MvcAction();

        public readonly IMvcActionDefinition Entry_Index = MvcAction();
        public readonly IMvcActionDefinition Entry_ImpersonateRedirect = MvcAction();
    }

    public class AdminActions : MvcActionContainer
    {
        public AdminActions() : base(area: "Admin") { }

        public readonly IMvcActionDefinition Default = MvcAction();

        public readonly IMvcActionDefinition Company = MvcAction();
        public readonly IMvcActionDefinition Company_List = MvcAction();
        public readonly IMvcActionDefinition Company_ListData = MvcAction();
        public readonly IMvcActionDefinition Company_ListJson = MvcAction();
        public readonly IMvcActionDefinition Company_Edit = MvcAction();
        public readonly IMvcActionDefinition Company_Detail = MvcAction();
        public readonly IMvcActionDefinition Company_Delete = MvcAction();
        public readonly IMvcActionDefinition Company_Purge = MvcAction();
        public readonly IMvcActionDefinition Company_Export = MvcAction();
        public readonly IMvcActionDefinition Company_Admin_List = MvcAction();
        public readonly IMvcActionDefinition Company_Admin_Detail = MvcAction();
        public readonly IMvcActionDefinition Company_Admin_Add = MvcAction();
        public readonly IMvcActionDefinition Company_Admin_Remove = MvcAction();
        public readonly IMvcActionDefinition Company_Admin_Resend = MvcAction();
        public readonly IMvcActionDefinition Company_Impersonate = MvcAction();

        public readonly IMvcActionDefinition User_Users = MvcAction();
        public readonly IMvcActionDefinition User_Users_Query = MvcAction();
        public readonly IMvcActionDefinition User_Users_Json = MvcAction();
        public readonly IMvcActionDefinition User_Users_Details = MvcAction();
        public readonly IMvcActionDefinition User_Statistics = MvcAction();
        public readonly IMvcActionDefinition User_Impersonate = MvcAction();
        public readonly IMvcActionDefinition User_UndoImpersonate = MvcAction();
        public readonly IMvcActionDefinition User_ResetPassword = MvcAction();
        public readonly IMvcActionDefinition User_ChangeDetails = MvcAction();
        public readonly IMvcActionDefinition User_ChangeStatus = MvcAction();
        public readonly IMvcActionDefinition User_ChangeRole = MvcAction();
        public readonly IMvcActionDefinition User_AddRole = MvcAction();
        public readonly IMvcActionDefinition User_RemoveRole = MvcAction();
        public readonly IMvcActionDefinition User_Purge = MvcAction();
        public readonly IMvcActionDefinition User_Activity = MvcAction();
        public readonly IMvcActionDefinition User_ActivityQuery = MvcAction();
        public readonly IMvcActionDefinition User_ActivityDetail = MvcAction();
        public readonly IMvcActionDefinition User_Invite = MvcAction();
        public readonly IMvcActionDefinition User_InviteResend = MvcAction();
        public readonly IMvcActionDefinition User_InviteUpload = MvcAction();
        public readonly IMvcActionDefinition User_Import = MvcAction();
        public readonly IMvcActionDefinition User_ImportResult = MvcAction();
        public readonly IMvcActionDefinition User_Export = MvcAction();
        public readonly IMvcActionDefinition User_Sms_List = MvcAction();
        public readonly IMvcActionDefinition User_Sms_Query = MvcAction();
        public readonly IMvcActionDefinition User_Sms_Detail = MvcAction();
        public readonly IMvcActionDefinition User_Error_List = MvcAction();
        public readonly IMvcActionDefinition User_Error_Query = MvcAction();
        public readonly IMvcActionDefinition User_Error_Detail = MvcAction();

        public readonly IMvcActionDefinition Email_List = MvcAction();
        public readonly IMvcActionDefinition Email_ListData = MvcAction();
        public readonly IMvcActionDefinition Email_Detail = MvcAction();
        public readonly IMvcActionDefinition Email_Resend = MvcAction();
        public readonly IMvcActionDefinition Email_Preview = MvcAction();
        public readonly IMvcActionDefinition Email_PreviewShow = MvcAction();

        public readonly IMvcActionDefinition Notification_List = MvcAction();
        public readonly IMvcActionDefinition Notification_ListData = MvcAction();
        public readonly IMvcActionDefinition Notification_Detail = MvcAction();

        public readonly IMvcActionDefinition Data = MvcAction();

        public readonly IMvcActionDefinition BulkImport_List = MvcAction();
        public readonly IMvcActionDefinition BulkImport_Download = MvcAction();

        public readonly IMvcActionDefinition Migration_Import = MvcAction();
        public readonly IMvcActionDefinition Styleguide_Index = MvcAction();
        public readonly IMvcActionDefinition Styleguide_Foundations = MvcAction();
        public readonly IMvcActionDefinition Styleguide_Components = MvcAction();
        public readonly IMvcActionDefinition Styleguide_Forms = MvcAction();
        public readonly IMvcActionDefinition Styleguide_Patterns = MvcAction();
        public readonly IMvcActionDefinition Styleguide_Maintain = MvcAction();
        public readonly IMvcActionDefinition Styleguide_ListData = MvcAction();
        public readonly IMvcActionDefinition Styleguide_CustomerListJson = MvcAction();
        public readonly IMvcActionDefinition Styleguide_DemoModal = MvcAction();
        public readonly IMvcActionDefinition Styleguide_DemoOffCanvas = MvcAction();

        // One action per size: a modal/offcanvas shell takes its DOM id from the action, so showing
        // every ModalSize live needs a distinct action per size.
        public readonly IMvcActionDefinition Styleguide_ModalSmall = MvcAction();
        public readonly IMvcActionDefinition Styleguide_ModalMedium = MvcAction();
        public readonly IMvcActionDefinition Styleguide_ModalLarge = MvcAction();
        public readonly IMvcActionDefinition Styleguide_ModalExtraLarge = MvcAction();
        public readonly IMvcActionDefinition Styleguide_ModalExtraExtraLarge = MvcAction();

        public readonly IMvcActionDefinition Styleguide_OffCanvasSmall = MvcAction();
        public readonly IMvcActionDefinition Styleguide_OffCanvasMedium = MvcAction();
        public readonly IMvcActionDefinition Styleguide_OffCanvasLarge = MvcAction();
        public readonly IMvcActionDefinition Styleguide_OffCanvasExtraLarge = MvcAction();
        public readonly IMvcActionDefinition Styleguide_OffCanvasExtraExtraLarge = MvcAction();
    }

    public class CompanyActions : MvcActionContainer
    {
        public CompanyActions() : base(area: "Company") { }

        public readonly IMvcActionDefinition Default = MvcAction();

        public readonly IMvcActionDefinition User_List = MvcAction();
        public readonly IMvcActionDefinition User_ListData = MvcAction();
        public readonly IMvcActionDefinition User_Detail = MvcAction();
        public readonly IMvcActionDefinition User_Impersonate = MvcAction();
        public readonly IMvcActionDefinition User_UndoImpersonate = MvcAction();
        public readonly IMvcActionDefinition User_ResetPassword = MvcAction();
        public readonly IMvcActionDefinition User_Update = MvcAction();
        public readonly IMvcActionDefinition User_ChangeRole = MvcAction();
        public readonly IMvcActionDefinition User_Invite = MvcAction();
        public readonly IMvcActionDefinition User_InviteResend = MvcAction();
        public readonly IMvcActionDefinition User_InviteUpload = MvcAction();

        public readonly IMvcActionDefinition Company_Settings = MvcAction();

        public readonly IMvcActionDefinition Company_List = MvcAction();
        public readonly IMvcActionDefinition Company_ListData = MvcAction();
        public readonly IMvcActionDefinition Company_Edit = MvcAction();
        public readonly IMvcActionDefinition Company_Delete = MvcAction();
        public readonly IMvcActionDefinition Company_Impersonate = MvcAction();
        public readonly IMvcActionDefinition Company_Admin_List = MvcAction();
        public readonly IMvcActionDefinition Company_Admin_Detail = MvcAction();
        public readonly IMvcActionDefinition Company_Admin_Add = MvcAction();
        public readonly IMvcActionDefinition Company_Admin_Remove = MvcAction();
    }
}