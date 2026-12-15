using ChilliSource.Cloud.Core;
using ChilliSource.Cloud.Web.MVC;
using ChilliSource.Core.Extensions;
using FoolProof.Core;
using Microsoft.AspNetCore.Mvc;
using Newtonsoft.Json;
using System;
using System.ComponentModel.DataAnnotations;

namespace ChilliCoreTemplate.Models.EmailAccount
{
    public class MfaSetupModel : MfaConfirmModel
    {
        public string SetupCode { get; set; }
        public string QrCodeImage { get; set; }
    }

    public class MfaConfirmModel
    {
        [MaxLength(100), Required]
        public string ConfirmationCode { get; set; }


        [CheckBox(Label = "Trust this device")]
        public bool TrustDevice { get; set; }


        public static string SkipCodeKey = "mfaskipcode";
    }
}
