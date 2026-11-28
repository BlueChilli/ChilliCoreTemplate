using ChilliSource.Cloud.Web.MVC;
using Microsoft.AspNetCore.Html;

namespace ChilliCoreTemplate.Web
{
    public class DatePickerFieldTemplateOptions : FieldTemplateOptionsBase
    {
        public DatePickerFieldTemplateOptions() : base() { }
        public DatePickerFieldTemplateOptions(FieldTemplateOptionsBase other) : base(other) { }

        public override string GetViewPath()
        {
            return "FieldTemplates/DatePicker";
        }

        public IHtmlContent PreAddOn { get; set; }

        public IHtmlContent PostAddOn { get; set; }
        public bool FutureDateEnabled { get; set; } = true;
        public bool PastDateEnabled { get; set; } = true;

        // With PastDateEnabled or FutureDateEnabled off, whether today is still allowed (false: from tomorrow / up to yesterday).
        public bool TodayEnabled { get; set; } = true;
        public bool WeekendsEnabled { get; set; } = true;
        public bool TodayButton { get; set; } = true;
        public bool ClearButton { get; set; } = false;
    }
}