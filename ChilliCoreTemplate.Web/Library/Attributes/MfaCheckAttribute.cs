using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Models.EmailAccount;
using ChilliCoreTemplate.Web.Controllers;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ApplicationModels;
using Microsoft.AspNetCore.Mvc.Authorization;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Linq;

namespace ChilliCoreTemplate.Web;

/// <summary>
/// Sends a user who must use MFA, and hasn't entered the code in this session, to the code prompt.
/// Applied to every Admin and Company controller by <see cref="MfaCheckConvention"/>; put it on a staff
/// action outside those areas directly. Public ([AllowAnonymous]) actions and <see cref="MfaNotCheckedAttribute"/>
/// opt out.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public class MfaCheckAttribute : ActionFilterAttribute
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (context.Filters.OfType<MfaNotCheckedAttribute>().Any()) return;
        if (context.Filters.OfType<IAllowAnonymousFilter>().Any() || context.ActionDescriptor.EndpointMetadata.OfType<IAllowAnonymous>().Any()) return;

        var config = context.HttpContext.RequestServices.GetRequiredService<ProjectSettings>();
        if (!MustEnterCode(context.HttpContext.User?.UserData(), config)) return;

        context.Result = new RedirectToActionResult(nameof(MfaController.Entry), "Mfa", new { area = "" });
    }

    /// <summary>
    /// A logged-in user must use MFA, unless their email is whitelisted or their practice is still setting up.
    /// Impersonation counts as verified when the super admin entered the code.
    /// </summary>
    public static bool MustEnterCode(UserData userData, ProjectSettings config)
    {
        if (!config.MfaSettings.Enabled) return false;
        if (userData == null) return false;
        if (config.MfaSettings.IsWhitelisted(userData)) return false;
        if (!userData.CompanyIsSetup && userData.CompanyId.HasValue && !userData.IsMasterCompany) return false;

        return !(userData.IsMfaVerified || (userData.IsImpersonated() && userData.Impersonator.IsMfaVerified));
    }
}

/// <summary>
/// Adds <see cref="MfaCheckAttribute"/> to every Admin and Company controller, so a new staff controller is
/// checked by default.
/// </summary>
public class MfaCheckConvention : IControllerModelConvention
{
    public static readonly string[] Areas = ["Admin", "Company"];

    public void Apply(ControllerModel controller)
    {
        if (controller.RouteValues.TryGetValue("area", out var area) && Areas.Contains(area))
            controller.Filters.Add(new MfaCheckAttribute());
    }
}
