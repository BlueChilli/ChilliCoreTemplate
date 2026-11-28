using ChilliCoreTemplate.Web;
using ChilliSource.Cloud.Core;
using HtmlAgilityPack;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Abstractions;
using Microsoft.AspNetCore.Mvc.Routing;
using Microsoft.AspNetCore.Routing;
using System;
using Xunit;

namespace ChilliCoreTemplate.Tests.Misc;

public class EmailBuilderTests
{
    public static readonly Guid EmailId = new("cc520abc-07ac-4626-b810-f1f06baa3001");
    private const string BaseUrl = "https://unit.test/EmailAccount/EmailRedirect";

    [Theory]
    [ClassData(typeof(EmbeddedLinksTestData))]
    public void EmbeddedLinks_UrlTrack_Test(string input, string expected)
    {
        var emailBuilder = EmailBuilder.CreateDefault(null, new TestUrlHelper(), EmailConstants.EmailOptions);
        var doc = new HtmlDocument();
        doc.LoadHtml(input);
        emailBuilder.UrlTrack_EmbeddedLinks(doc, EmailId, "templateId");
        var output = doc.DocumentNode.OuterHtml;
        Assert.Equal(expected, output);
    }

    public static string BuildTrackedUrl(Guid emailId, string url, int linkId)
    {
        return $"{BaseUrl}?emailId={emailId.ToShortGuid()}&url={Uri.EscapeDataString(url)}&linkId={linkId}";
    }

    private sealed class TestUrlHelper : IUrlHelper
    {
        public TestUrlHelper()
        {
            var httpContext = new DefaultHttpContext();
            httpContext.Request.Scheme = "https";
            httpContext.Request.Host = new HostString("unit.test");
            ActionContext = new ActionContext(httpContext, new RouteData(), new ActionDescriptor());
        }

        public ActionContext ActionContext { get; }

        public string Action(UrlActionContext actionContext) => throw new NotImplementedException();

        public string Content(string contentPath) => contentPath;

        public bool IsLocalUrl(string url) => true;

        public string Link(string routeName, object values)
        {
            return RouteUrl(new UrlRouteContext
            {
                RouteName = routeName,
                Values = values
            });
        }

        public string RouteUrl(UrlRouteContext routeContext)
        {
            var values = new RouteValueDictionary(routeContext.Values);
            var controller = values["controller"]?.ToString();
            var action = values["action"]?.ToString();
            var emailId = values["EmailId"]?.ToString();
            var url = values["Url"]?.ToString();
            var linkId = values["LinkId"]?.ToString();
            var scheme = routeContext.Protocol ?? ActionContext.HttpContext.Request.Scheme;
            var host = ActionContext.HttpContext.Request.Host.Value;

            return $"{scheme}://{host}/{controller}/{action}?emailId={emailId}&url={Uri.EscapeDataString(url ?? string.Empty)}&linkId={linkId}";
        }
    }
}

public class EmbeddedLinksTestData : TheoryData<string, string>
{
    public EmbeddedLinksTestData()
    {
        Add("<p>Plain text only</p>", "<p>Plain text only</p>");
        Add("<a>Missing href</a>", "<a>Missing href</a>");
        Add("<a href=\"\">Empty href</a>", "<a href=\"\">Empty href</a>");
        Add(
            "<p><a href=\"https://example.com/a\">A</a> and <a href=\"/b\">B</a></p>",
            $"<p><a href=\"{EmailBuilderTests.BuildTrackedUrl(EmailBuilderTests.EmailId, "https://example.com/a", 1)}\">A</a> and <a href=\"{EmailBuilderTests.BuildTrackedUrl(EmailBuilderTests.EmailId, "/b", 2)}\">B</a></p>"
        );
    }
}
