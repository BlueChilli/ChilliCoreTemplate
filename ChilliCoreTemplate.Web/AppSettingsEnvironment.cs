using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Web
{
    /* See AppSettingsEnvironment.*.cs files for implementation details */
    public static partial class AppSettingsEnvironment
    {
        /// <summary>
        /// True only for the Release build. Usable from static initialisers
        /// </summary>
        public static bool IsProduction => EnvironmentName == "Production";
    }
}