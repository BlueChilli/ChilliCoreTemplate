using Microsoft.AspNetCore.Mvc.Filters;
using System;

namespace ChilliCoreTemplate.Web;

/// <summary>
/// Lets a staff user who hasn't entered the MFA code reach an Admin or Company controller or action that
/// <see cref="MfaCheckConvention"/> would otherwise check. [AllowAnonymous] actions don't need it.
/// </summary>
[AttributeUsage(AttributeTargets.Class | AttributeTargets.Method, Inherited = true)]
public class MfaNotCheckedAttribute : Attribute, IFilterMetadata
{
}
