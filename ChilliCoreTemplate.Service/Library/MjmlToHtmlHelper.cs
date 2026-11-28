using ChilliCoreTemplate.Models;
using Mjml.Net;
using System.IO;
using System.Threading.Tasks;
using System.Web;

namespace ChilliCoreTemplate.Service
{
    public static class MjmlToHtmlHelper
    {
        internal static async Task<string> RenderAsync(string html)
        {
            if (html.Contains("<mjml>"))
            {
                var mjmlRenderer = new MjmlRenderer();
                mjmlRenderer.AddHtmlAttributes();
                var options = new MjmlOptions
                {
                    Beautify = false,
                    FileLoader = () => new DiskFileLoader(),
                    //Applies mj-html-attributes and <mj-style inline="inline"> after rendering (only RenderAsync runs post processors)
                    PostProcessors = [AngleSharpPostProcessor.Default]
                };
                var result = await mjmlRenderer.RenderAsync(HttpUtility.HtmlDecode(html), options);

                return result.Html;            
            }
            return html;
        }
    }

    public class DiskFileLoader : IFileLoader
    {
        private string basePath = MyServer.MapPath("Views\\Emails\\Include\\");

        private string GetPath(string path) => Path.Combine(basePath, Path.GetFileName(path));

        public bool ContainsFile(string path)
        {
            return File.Exists(GetPath(path));
        }

        public string LoadText(string path)
        {
            return File.ReadAllText(GetPath(path));
        }
    }
}
