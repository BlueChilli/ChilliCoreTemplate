using ChilliCoreTemplate.Models;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.Extensions.DependencyInjection;
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;

namespace ChilliCoreTemplate.Web.Api
{
    /// <summary>
    /// Requires the X-Private-Key header to match ProjectSettings:Api:PrivateApiKeys:{Type}.
    /// Fails with 404 rather than 401/403 so the route does not advertise itself. A blank or missing key in config
    /// disables the endpoint entirely.
    /// </summary>
    [AttributeUsage(AttributeTargets.Class | AttributeTargets.Method)]
    public class PrivateApiKeyAttribute : Attribute, IAuthorizationFilter
    {
        public const string HeaderName = "X-Private-Key";

        public PrivateApiKeyType Type { get; }

        public PrivateApiKeyAttribute(PrivateApiKeyType type)
        {
            this.Type = type;
        }

        public void OnAuthorization(AuthorizationFilterContext context)
        {
            var config = context.HttpContext.RequestServices.GetService<ProjectSettings>();
            var provided = context.HttpContext.Request.Headers[HeaderName].ToString();

            if (!IsValid(config?.ApiSettings.PrivateApiKeys, Type, provided))
            {
                context.Result = new NotFoundResult();
            }
        }

        public static bool IsValid(IDictionary<PrivateApiKeyType, string> keys, PrivateApiKeyType type, string provided)
        {
            if (keys == null || !keys.TryGetValue(type, out var expected)) return false;
            if (String.IsNullOrWhiteSpace(expected) || String.IsNullOrEmpty(provided)) return false;

            //case-insensitive, still constant-time
            return CryptographicOperations.FixedTimeEquals(
                Encoding.UTF8.GetBytes(expected.ToUpperInvariant()),
                Encoding.UTF8.GetBytes(provided.ToUpperInvariant()));
        }
    }
}
