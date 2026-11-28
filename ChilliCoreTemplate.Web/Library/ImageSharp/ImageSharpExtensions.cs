using ChilliCoreTemplate.Service;
using ChilliSource.Cloud.ImageSharp;
using ChilliSource.Cloud.Web.MVC;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.Extensions.DependencyInjection;
using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.Memory;
using SixLabors.ImageSharp.Web.Caching;
using SixLabors.ImageSharp.Web.Commands;
using SixLabors.ImageSharp.Web.DependencyInjection;
using SixLabors.ImageSharp.Web.Middleware;
using SixLabors.ImageSharp.Web.Processors;
using SixLabors.ImageSharp.Web.Providers;
using System;
using System.Threading.Tasks;

namespace ChilliCoreTemplate.Web
{
    public static class ImageSharpExtensions
    {
        public static void ConfigureImageSharp(IServiceCollection services)
        {
            //See https://github.com/SixLabors/ImageSharp.Web for more options
            services.AddOptions<ImageSharpMiddlewareOptions>()
                .Configure<IHttpContextAccessor>((options, httpContextAccessor) =>
                {
                    options.Configuration.ImageFormatsManager.SetEncoder(JpegFormat.Instance, new JpegEncoder { Quality = 90 });
                    options.Configuration.ImageFormatsManager.SetEncoder(PngFormat.Instance, new PngEncoder { CompressionLevel = PngCompressionLevel.DefaultCompression });

                    options.OnParseCommandsAsync = ImageSharpExtensions.EnhanceParsedCommand;
                });

            services.AddImageSharp()
                .SetRequestParser<QueryCollectionRequestParser>()
                .SetCache<PhysicalFileSystemCache>()
                //image providers
                .RemoveProvider<PhysicalFileSystemProvider>()
                .AddProvider<CloudStorageImageProvider>() //IRemoteStorage adapter (must be tried first otherwise never called)
                .AddProvider<PhysicalFileSystemProvider>()
                //image processors
                .AddProcessor<AutoOrientImageSharpProcessor>()
                .AddProcessor<RotateImageSharpProcessor>();
        }

        //https://docs.sixlabors.com/articles/imagesharp.web/processingcommands.html
        public static Task EnhanceParsedCommand(ImageCommandContext c)
        {
            MutateCommand(c, "w", "width");
            MutateCommand(c, "h", "height");
            MutateCommand(c, "mode", "rmode");
            MutateCommand(c, "q", "quality");

            var widthCommand = c.Commands.GetValueOrDefault(ResizeWebProcessor.Width);
            if (!uint.TryParse(widthCommand, out var width))
            {
                c.Commands.Remove(ResizeWebProcessor.Width);
            }
            var heightCommand = c.Commands.GetValueOrDefault(ResizeWebProcessor.Height);
            if (!uint.TryParse(heightCommand, out var height))
            {
                c.Commands.Remove(ResizeWebProcessor.Height);
            }

            if (width > 2000) c.Commands.Remove(ResizeWebProcessor.Width);
            if (height > 2000) c.Commands.Remove(ResizeWebProcessor.Height);

            RemoveIfUnparseable<Color>(c, ResizeWebProcessor.Color);
            RemoveIfUnparseable<Color>(c, BackgroundColorWebProcessor.Color);

            return Task.CompletedTask;
        }

        // Mail clients and link scanners mangle resize URLs, so drop a value the processor would throw on rather than fail the whole image request.
        private static void RemoveIfUnparseable<T>(ImageCommandContext c, string command)
        {
            var value = c.Commands.GetValueOrDefault(command);
            if (value == null) return;

            try
            {
                c.Parser.ParseValue<T>(value, c.Culture);
            }
            catch (Exception ex) when (ex is ArgumentException or FormatException)
            {
                c.Commands.Remove(command);
            }
        }

        private static void MutateCommand(ImageCommandContext commandContext, string commandA, string commandB)
        {
            if (commandContext.Context.Request.Query.ContainsKey(commandA) && !commandContext.Commands.Contains(commandB))
            {
                commandContext.Commands[commandB] = commandContext.Context.Request.Query[commandA];
            }
        }

        public static ImageSharpHelper Resizer(this IHtmlHelper helper)
        {
            var storagePath = helper.ViewContext.HttpContext.RequestServices.GetRequiredService<FileStoragePath>();
            return storagePath.CreateImageSharpHelper();
        }
    }
}