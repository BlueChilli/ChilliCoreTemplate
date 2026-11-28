using ChilliSource.Cloud.Web.MVC;
using Microsoft.AspNetCore.Mvc;
using ChilliCoreTemplate.Models;
using ChilliCoreTemplate.Models.Admin;
using ChilliCoreTemplate.Service.Admin;
using ChilliCoreTemplate.Web;
using System.Threading.Tasks;
using Microsoft.Extensions.DependencyInjection;
using DataTables.AspNet.AspNetCore;
using DataTables.AspNet.Core;
using ChilliCoreTemplate.Models.Api;
using ChilliCoreTemplate.Service.EmailAccount;
using System;
using System.Net.Mime;
using ChilliSource.Core.Extensions;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Hosting;

namespace ChilliCoreTemplate.Web.Areas.Admin.Controllers
{

    [Area("Admin")]
    [CustomAuthorize(Roles = AccountCommon.Administrator)]
    public class BulkImportController : Controller
    {
        private readonly BulkImportService _service;
        private readonly IWebHostEnvironment _env;

        public BulkImportController(BulkImportService service, IWebHostEnvironment environment)
        {
            _service = service;
            _env = environment;
        }

        public ActionResult Index()
        {
            return Mvc.Admin.BulkImport_List.Redirect(this);
        }

        public virtual ActionResult List()
        {
            return this.ServiceCall(_service.List).Call();
        }

        public ActionResult Download(int id)
        {
            return this.ServiceCall(() => _service.Download(id))
                .OnSuccess(m =>
                {
                    //Prefix the environment name outside production so downloads from different environments can't be confused
                    var env = _env.IsProduction() ? "" : $"{_env.EnvironmentName}_";
                    return new FileStreamResult(m, MediaTypeNames.Application.Zip)
                    {
                        FileDownloadName = $"{env}BulkImport_{id}_{DateTime.UtcNow.ToTimezone().ToIsoDate()}.zip"
                    };
                })
                .Call();
        }
    }
}