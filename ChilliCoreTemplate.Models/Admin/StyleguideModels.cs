using ChilliSource.Cloud.Web;
using ChilliSource.Cloud.Web.MVC;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.ComponentModel.DataAnnotations;

namespace ChilliCoreTemplate.Models.Admin;

/// <summary>
/// Sample model for the UI catalogue's Forms page. One property per field template, so the page can
/// render the same model once per field layout. Nothing here is persisted.
/// </summary>
public class StyleguideFormModel
{
    [Required, MaxLength(100), DisplayName("Organisation name"), Placeholder("e.g. Example Pty Ltd")]
    [HelpText("Shown on every email sent on your behalf")]
    public string Name { get; set; }

    [DisplayName("Contact email"), EmailAddressWeb]
    [HelpText("Only used for account correspondence", DisplayAsTooltip = true)]
    public string Email { get; set; }

    [DisplayName("Amount")]
    public decimal? Amount { get; set; }

    [DisplayName("Number of seats"), Range(0, 500)]
    public int SeatCount { get; set; }

    [DisplayName("Internal notes")]
    public string Notes { get; set; }

    [DisplayName("Customer message")]
    public string Message { get; set; }

    [DisplayName("New password")]
    public string Password { get; set; }

    [DisplayName("Starts on")]
    public DateTime? StartOn { get; set; }

    [DisplayName("Follow up on")]
    public DateTime? FollowUpOn { get; set; }

    [DisplayName("Send at")]
    public DateTime? ScheduledFor { get; set; }

    // string, not TimeSpan - the ClockPicker template casts a non-DateTime value straight to string,
    // so a TimeSpan? throws an InvalidCastException on render.
    [DisplayName("Reminder time")]
    public string ReminderAt { get; set; }

    [DisplayName("From")]
    public DateTime? DateFrom { get; set; }

    [DisplayName("To")]
    public DateTime? DateTo { get; set; }

    [Required, DisplayName("Status")]
    public StyleguideStatus? Status { get; set; }

    public SelectList StatusList { get; set; }

    [DisplayName("Contact"), Radio(Inline = false)]
    public bool ContactPerson { get; set; }

    public SelectList ContactPreferenceList { get; set; }

    [DisplayName("Inline choice"), Radio(Inline = true)]
    public bool InlineChoice { get; set; }

    [DisplayName("Topics")]
    public List<int> Topics { get; set; } = [];

    public SelectList TopicList { get; set; }

    [CheckBox, DisplayName("Active"), HelpText("Inactive records keep their data but stop receiving emails")]
    public bool IsActive { get; set; }

    // IsAlternative swaps the tick box for a Bootstrap switch - same input, same posted value.
    [CheckBox(IsAlternative = true, Label = "Email the customer before each renewal"), DisplayName("Send reminders")]
    public bool SendReminders { get; set; }

    [DisplayName("Supporting document")]
    public IFormFile File { get; set; }

    [DisplayName("Logo"), HelpText("Shows the remove control once a file has been stored")]
    public IFormFile Logo { get; set; }

    // No matching SelectList property: an enum renders a dropdown on its own, and [EmptyItem]
    // supplies the leading blank option's text.
    [EmptyItem("Any status"), DisplayName("Status filter")]
    public StyleguideStatus? StatusFilter { get; set; }

    [EmptyItem, DisplayName("Role")]
    public Role? Role { get; set; }

    [DisplayName("Customer"), HelpText("Server-backed - type two letters to search")]
    public int? CustomerId { get; set; }

    public SelectList CustomerList { get; set; }

    [DisplayName("Reference")]
    public string Reference { get; set; } = "REF-000123";
}

public enum StyleguideStatus
{
    [Description("Draft")]
    Draft = 1,

    [Description("Active")]
    Active,

    [Description("Archived")]
    Archived
}

/// <summary>
/// Row shape for the Patterns page's DataTables demo. Served from a static in-memory list so the
/// page works against an empty database.
/// </summary>
public class StyleguideRowModel
{
    public int Id { get; set; }

    public string Reference { get; set; }

    public string Customer { get; set; }

    public string Status { get; set; }

    public string StatusLabel { get; set; }

    public bool IsArchived { get; set; }

    public decimal Total { get; set; }
}

public class StyleguideListModel
{
    [DisplayName("Status")]
    public string Status { get; set; }

    public SelectList StatusList { get; set; }

    [DisplayName("Archived")]
    public bool? IsArchived { get; set; }

    public SelectList ArchivedList { get; set; }

    public string Search { get; set; }
}
