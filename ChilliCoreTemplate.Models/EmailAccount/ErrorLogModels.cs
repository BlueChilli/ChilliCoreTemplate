using ChilliSource.Cloud.Web.MVC;
using ChilliSource.Core.Extensions;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Models.EmailAccount
{
    /// <summary>
    /// Minimum severity shown in the error list. The table can also hold Information and Warning events from the
    /// application's own code (see SerilogConfiguration.IsPersistedEvent), so the list defaults to <see cref="Errors"/>.
    /// </summary>
    public enum ErrorLogLevel
    {
        [Description("Errors only")]
        Errors = 0,

        [Description("Warnings and above")]
        Warnings = 1,

        [Description("All levels")]
        All = 2
    }

    public static class ErrorLogLevels
    {
        /// <summary>The Serilog level names that count as a genuine error. Alerts and digests are limited to these.</summary>
        public static readonly string[] Errors = { "Error", "Fatal" };

        public static readonly string[] Warnings = { "Warning", "Error", "Fatal" };

        /// <summary>The level names to filter on, or null for no filter.</summary>
        public static string[] For(ErrorLogLevel level)
        {
            return level switch
            {
                ErrorLogLevel.Errors => Errors,
                ErrorLogLevel.Warnings => Warnings,
                _ => null
            };
        }
    }

    public class ErrorListModel
    {
        public DateTime? DateFrom { get; set; } = DateTime.UtcNow.ToTimezone().AddDays(-7);
        public DateTime? DateTo { get; set; } = DateTime.UtcNow.ToTimezone();

        public ErrorLogLevel Level { get; set; } = ErrorLogLevel.Errors;

        [Placeholder("Search"), MaxLength(100)]
        public string Search { get; set; }
    }

    public class ErrorLogSummaryModel
    {
        public int Id { get; set; }

        [JsonIgnore]
        public DateTime Date { get; set; }

        public string DateDisplay { get { return Date.ToTimezone().ToIsoDateTime(); } }

        public string Level { get; set; }

        public int? UserId { get; set; }

        public string UserEmail { get; set; }

        public string Message { get; set; }

    }

    public class ErrorLogExpandedModel
    {
        public IDictionary<string, object> Properties { get; set; }

        public string Exception { get; set; }

        public List<ErrorLogPropertyModel> FlattenProperties(IDictionary<string, object> source, List<ErrorLogPropertyModel> destination, int level)
        {
            foreach(var key in source.Keys)
            {
                if (source[key] is IDictionary<string, object>)
                {
                    destination.Add(new ErrorLogPropertyModel
                    {
                        Level = level,
                        Property = key
                    });
                    destination = FlattenProperties(source[key] as IDictionary<string, object>, destination, level + 1);
                }
                else if (source[key] != null)
                {
                    destination.Add(new ErrorLogPropertyModel
                    {
                        Level = level,
                        Property = key,
                        Value = source[key].ToString()
                    });
                }
            }
            return destination;
        }

        public List<ErrorLogPropertyModel> GetFlattenProperties()
        {
            return FlattenProperties(Properties, new List<ErrorLogPropertyModel>(), 0);
        }
    }

    public class ErrorLogPropertyModel
    {
        public int Level { get; set; }

        public string Property { get; set; }

        public string Value { get; set; }

    }

    public class ErrorLogAlertEmail
    {
        public List<ErrorLogSummaryModel> Errors { get; set; }

        public string ErrorCount => Errors.Count == 1 ? "1 error" : Errors.Count == 99 ? "100 errors and more" : $"{Errors.Count} errors";
    }
}
