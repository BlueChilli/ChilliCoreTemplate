using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Models.Admin;
using ChilliSource.Core.Extensions;
using DataTables.AspNet.AspNetCore;
using DataTables.AspNet.Core;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.AspNetCore.Mvc.Rendering;
using System;
using System.Collections.Generic;
using System.Linq;

namespace ChilliCoreTemplate.Web.Areas.Admin.Controllers;

/// <summary>
/// The UI catalogue. Renders the real tag helpers and field templates so the reference cannot drift
/// from the components it documents.
///
/// Deliberately has no service dependencies - every model is built here, so the pages render against
/// an empty database and never depend on tenant data.
///
/// A developer tool: every action returns 404 when <see cref="AppSettingsEnvironment.IsProduction"/>,
/// and MenuConfigByRole drops the menu entry in the same case.
/// </summary>
[Area("Admin")]
[CustomAuthorize(Roles = AccountCommon.Administrator)]
public class StyleguideController : Controller
{
    public override void OnActionExecuting(ActionExecutingContext context)
    {
        if (AppSettingsEnvironment.IsProduction)
        {
            context.Result = NotFound();
            return;
        }

        base.OnActionExecuting(context);
    }

    public ActionResult Index()
    {
        return Mvc.Admin.Styleguide_Foundations.Redirect(this);
    }

    public ActionResult Foundations()
    {
        return View("StyleguideFoundations");
    }

    public ActionResult Components()
    {
        return View("StyleguideComponents", StyleguideCatalogue.Components);
    }

    public ActionResult Forms()
    {
        return View("StyleguideForms", SampleForm());
    }

    [HttpPost, ActionName("Forms")]
    public ActionResult FormsPost(StyleguideFormModel model)
    {
        // No persistence - the point is to show validation and the repopulated field templates.
        Populate(model);

        if (ModelState.IsValid)
        {
            TempData[PageMessage.Key()] = PageMessage.Success("Form is valid. Nothing was saved - this is the UI catalogue.");
        }

        return View("StyleguideForms", model);
    }

    public ActionResult Patterns()
    {
        return View("StyleguidePatterns", new StyleguideListModel
        {
            StatusList = new SelectList(SampleRows.Select(x => x.Status).Distinct().OrderBy(x => x)),
            ArchivedList = new SelectList(
                new[]
                {
                    new SelectListItem("Not archived", "false"),
                    new SelectListItem("Archived", "true")
                },
                "Value", "Text")
        });
    }

    public ActionResult Maintain()
    {
        return View("StyleguideMaintain");
    }

    /// <summary>Feeds the ajaxChosen demo on the Forms page. Shape matches the real *_ListJson actions.</summary>
    [HttpPost]
    public IActionResult CustomerListJson(string q = null)
    {
        var matches = SampleRows
            .Where(x => String.IsNullOrEmpty(q) || x.Customer.Contains(q, StringComparison.OrdinalIgnoreCase))
            .Take(10)
            .Select(x => new { value = x.Id, text = x.Customer });

        return Json(new { Data = matches });
    }

    // Size demos. Each shell needs its own action - see the comment in MvcActions.
    public ActionResult ModalSmall() => Sized(ModalSize.Small);
    public ActionResult ModalMedium() => Sized(ModalSize.Medium);
    public ActionResult ModalLarge() => Sized(ModalSize.Large);
    public ActionResult ModalExtraLarge() => Sized(ModalSize.ExtraLarge);
    public ActionResult ModalExtraExtraLarge() => Sized(ModalSize.ExtraExtraLarge);

    public ActionResult OffCanvasSmall() => SizedOffCanvas(ModalSize.Small);
    public ActionResult OffCanvasMedium() => SizedOffCanvas(ModalSize.Medium);
    public ActionResult OffCanvasLarge() => SizedOffCanvas(ModalSize.Large);
    public ActionResult OffCanvasExtraLarge() => SizedOffCanvas(ModalSize.ExtraLarge);
    public ActionResult OffCanvasExtraExtraLarge() => SizedOffCanvas(ModalSize.ExtraExtraLarge);

    private ActionResult Sized(ModalSize size) => PartialView("StyleguideDemoSizedModal", size);

    private ActionResult SizedOffCanvas(ModalSize size) => PartialView("StyleguideDemoSizedOffCanvas", size);

    /// <summary>
    /// DataTables feed for the Patterns page.
    ///
    /// Filters arrive as named parameters from the ajax data callback and bind as optional action
    /// parameters - the current pattern. Only free-text search comes through IDataTablesRequest.
    /// </summary>
    [HttpPost]
    public IActionResult ListData(IDataTablesRequest model, string status = null, bool? isArchived = null)
    {
        var total = SampleRows.Count;

        var rows = SampleRows.AsEnumerable();

        if (!String.IsNullOrEmpty(status))
        {
            rows = rows.Where(x => x.Status == status);
        }

        if (isArchived.HasValue)
        {
            rows = rows.Where(x => x.IsArchived == isArchived.Value);
        }

        var search = model.Search?.Value;
        if (!String.IsNullOrEmpty(search))
        {
            rows = rows.Where(x =>
                x.Reference.Contains(search, StringComparison.OrdinalIgnoreCase) ||
                x.Customer.Contains(search, StringComparison.OrdinalIgnoreCase));
        }

        var filtered = rows.ToList();
        var page = filtered.Skip(model.Start).Take(model.Length).ToList();

        return model.GetActionResult(total, filtered.Count, page);
    }

    public ActionResult DemoModal()
    {
        return PartialView("StyleguideDemoModal", SampleForm());
    }

    [HttpPost, ActionName("DemoModal")]
    public ActionResult DemoModalPost(StyleguideFormModel model)
    {
        Populate(model);
        return PartialView("StyleguideDemoModal", model);
    }

    public ActionResult DemoOffCanvas()
    {
        return PartialView("StyleguideDemoOffCanvas", SampleForm());
    }

    private static StyleguideFormModel SampleForm()
    {
        var model = new StyleguideFormModel();
        Populate(model);
        return model;
    }

    private static void Populate(StyleguideFormModel model)
    {
        model.StatusList = new SelectList(
            Enum.GetValues<StyleguideStatus>()
                .Select(x => new SelectListItem(x.GetDescription(), ((int)x).ToString())),
            "Value", "Text", model.Status.HasValue ? ((int)model.Status.Value).ToString() : null);

        model.ContactPreferenceList = new SelectList(
            new[]
            {
                new SelectListItem("The organisation", "false"),
                new SelectListItem("A specific person", "true")
            },
            "Value", "Text", model.ContactPerson.ToString().ToLowerInvariant());

        model.TopicList = new SelectList(
            new[]
            {
                new SelectListItem("Product news", "1"),
                new SelectListItem("Events", "2"),
                new SelectListItem("Service updates", "3")
            },
            "Value", "Text");

        // Deliberately small: an ajaxChosen field is populated from its json endpoint, so the initial
        // list only needs whatever is already selected.
        model.CustomerList = new SelectList(
            SampleRows.Take(3).Select(x => new SelectListItem(x.Customer, x.Id.ToString())),
            "Value", "Text", model.CustomerId?.ToString());
    }

    /// <summary>Static rows for the DataTables demo. Deterministic so the page looks the same on every load.</summary>
    private static readonly List<StyleguideRowModel> SampleRows = BuildSampleRows();

    private static List<StyleguideRowModel> BuildSampleRows()
    {
        var customers = new[]
        {
            "Jane Citizen", "John Citizen", "Alex Example", "Sam Sample",
            "Taylor Test", "Jordan Demo", "Casey Placeholder", "Morgan Example",
            "Riley Sample", "Avery Citizen", "Quinn Test", "Harper Demo",
            "Jamie Example", "Robin Sample", "Drew Citizen", "Parker Test",
            "Reese Demo", "Skyler Example", "Rowan Sample", "Emerson Citizen"
        };

        var statuses = new[] { "Draft", "Active", "Archived" };
        var labels = new Dictionary<string, string>
        {
            ["Draft"] = "secondary",
            ["Active"] = "success",
            ["Archived"] = "warning"
        };

        return customers
            .Select((customer, i) =>
            {
                var status = statuses[i % statuses.Length];
                return new StyleguideRowModel
                {
                    Id = i + 1,
                    Reference = $"REF-{1000 + i}",
                    Customer = customer,
                    Status = status,
                    StatusLabel = labels[status],
                    IsArchived = status == "Archived",
                    Total = 450 + (i * 37.5m)
                };
            })
            .ToList();
    }
}
