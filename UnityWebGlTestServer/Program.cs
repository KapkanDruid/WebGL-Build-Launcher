using System.Diagnostics;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Windows.Forms;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Options;
using UnityWebGlTestServer.Controllers;
using UnityWebGlTestServer.Behaviors;
using UnityWebGlTestServer.Configuration;

namespace UnityWebGlTestServer;

public static class Program
{
    [STAThread]
    public static void Main(string[] args)
    {
        if (!TryStartServerMode(args))
        {
            RunLauncher();
        }
    }

    private static bool TryStartServerMode(string[] args)
    {
        string? buildPathArgument = TryGetArgumentValue(args, "--serve");
        if (string.IsNullOrWhiteSpace(buildPathArgument))
        {
            return false;
        }

        int port = ResolvePort(args);
        StartServer(buildPathArgument, port);
        return true;
    }

    private static void RunLauncher()
    {
        string? selectedBuildPath = SelectBuildPath();
        if (string.IsNullOrWhiteSpace(selectedBuildPath))
        {
            return;
        }

        string indexFilePath = Path.Combine(selectedBuildPath, "index.html");
        if (!File.Exists(indexFilePath))
        {
            MessageBox.Show(
                $"В выбранной папке не найден файл:{Environment.NewLine}{indexFilePath}",
                "Unity WebGL Test Server",
                MessageBoxButtons.OK,
                MessageBoxIcon.Warning);
            return;
        }

        string executablePath = Environment.ProcessPath ?? throw new InvalidOperationException("Executable path was not resolved.");
        int port = GetFreePort();

        ProcessStartInfo startInfo = new()
        {
            FileName = executablePath,
            Arguments = $"--serve \"{selectedBuildPath}\" --port {port}",
            UseShellExecute = false,
            CreateNoWindow = true,
            WindowStyle = ProcessWindowStyle.Hidden
        };

        Process.Start(startInfo);
    }

    private static void StartServer(string buildPath, int port)
    {
        WebApplicationBuilder builder = WebApplication.CreateBuilder(Array.Empty<string>());
        builder.WebHost.UseUrls($"http://127.0.0.1:{port}");

        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            [$"{WebGlServerOptions.SectionName}:BuildPath"] = buildPath,
            [$"{WebGlServerOptions.SectionName}:Port"] = port.ToString()
        });

        builder.Services
            .AddOptions<WebGlServerOptions>()
            .Bind(builder.Configuration.GetSection(WebGlServerOptions.SectionName))
            .ValidateOnStart();

        builder.Services.AddSingleton<UnityWebGlCompressionBehavior>(serviceProvider =>
        {
            IHostEnvironment hostEnvironment = serviceProvider.GetRequiredService<IHostEnvironment>();
            WebGlServerOptions serverOptions = serviceProvider.GetRequiredService<IOptions<WebGlServerOptions>>().Value;
            string webRootPath = BuildWebRootPath(hostEnvironment, serverOptions);

            return new UnityWebGlCompressionBehavior(webRootPath);
        });
        builder.Services.AddSingleton<UnityWebGlHtmlBehavior>();
        builder.Services.AddSingleton<UnityWebGlClientLifecycleBehavior>();
        builder.Services.AddHostedService(serviceProvider => serviceProvider.GetRequiredService<UnityWebGlClientLifecycleBehavior>());

        WebApplication app = builder.Build();
        WebGlServerOptions configuredOptions = app.Services.GetRequiredService<IOptions<WebGlServerOptions>>().Value;
        string webRootPath = BuildWebRootPath(app.Environment, configuredOptions);

        Directory.CreateDirectory(webRootPath);
        ConfigureStaticFiles(app, configuredOptions, webRootPath);
        MapSystemEndpoints(app, configuredOptions, webRootPath, port);
        OpenBrowserWhenReady(app, port);

        app.Run();
    }

    private static void ConfigureStaticFiles(WebApplication app, WebGlServerOptions configuredOptions, string webRootPath)
    {
        UnityWebGlCompressionBehavior compressionBehavior = app.Services.GetRequiredService<UnityWebGlCompressionBehavior>();
        FileExtensionContentTypeProvider contentTypeProvider = new();

        compressionBehavior.ConfigureContentTypes(contentTypeProvider);

        app.Use(async (context, next) =>
        {
            if (IsIndexRequest(context.Request.Path))
            {
                string entryFilePath = Path.Combine(webRootPath, configuredOptions.DefaultFileName);
                if (!File.Exists(entryFilePath))
                {
                    context.Response.StatusCode = StatusCodes.Status404NotFound;
                    await context.Response.WriteAsync(
                        $"""
                        Unity WebGL build was not found.

                        Put your exported build into:
                        {webRootPath}

                        Expected entry file:
                        {configuredOptions.DefaultFileName}
                        """);
                    return;
                }

                UnityWebGlHtmlBehavior htmlBehavior = app.Services.GetRequiredService<UnityWebGlHtmlBehavior>();
                string htmlContent = await File.ReadAllTextAsync(entryFilePath, context.RequestAborted);
                string preparedHtml = htmlBehavior.InjectLifecycleScript(htmlContent);

                context.Response.ContentType = "text/html; charset=utf-8";
                context.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
                await context.Response.WriteAsync(preparedHtml, context.RequestAborted);
                return;
            }

            await next();
        });

        app.UseStaticFiles(new StaticFileOptions
        {
            FileProvider = new PhysicalFileProvider(webRootPath),
            ContentTypeProvider = contentTypeProvider,
            ServeUnknownFileTypes = true,
            OnPrepareResponse = context =>
            {
                string? physicalPath = context.File.PhysicalPath;
                if (!string.IsNullOrWhiteSpace(physicalPath))
                {
                    compressionBehavior.ApplyHeaders(physicalPath, context.Context.Response.Headers);
                }

                context.Context.Response.Headers.CacheControl = "no-store, no-cache, must-revalidate";
            }
        });
    }

    private static void MapSystemEndpoints(WebApplication app, WebGlServerOptions configuredOptions, string webRootPath, int port)
    {
        app.MapGet("/health", () => Results.Ok(new
        {
            Status = "Ok",
            BuildPath = webRootPath,
            Port = port
        }));

        app.MapPost("/client/open", async (HttpContext context, UnityWebGlClientLifecycleBehavior lifecycleBehavior) =>
        {
            UnityWebGlClientRequest? request = await JsonSerializer.DeserializeAsync<UnityWebGlClientRequest>(context.Request.Body, cancellationToken: context.RequestAborted);
            if (request is null || string.IsNullOrWhiteSpace(request.ClientId))
            {
                return Results.BadRequest();
            }

            lifecycleBehavior.OpenClient(request.ClientId);
            return Results.Ok();
        });

        app.MapPost("/client/heartbeat", async (HttpContext context, UnityWebGlClientLifecycleBehavior lifecycleBehavior) =>
        {
            UnityWebGlClientRequest? request = await JsonSerializer.DeserializeAsync<UnityWebGlClientRequest>(context.Request.Body, cancellationToken: context.RequestAborted);
            if (request is null || string.IsNullOrWhiteSpace(request.ClientId))
            {
                return Results.BadRequest();
            }

            lifecycleBehavior.HeartbeatClient(request.ClientId);
            return Results.Ok();
        });

        app.MapPost("/client/close", async (HttpContext context, UnityWebGlClientLifecycleBehavior lifecycleBehavior) =>
        {
            UnityWebGlClientRequest? request = await JsonSerializer.DeserializeAsync<UnityWebGlClientRequest>(context.Request.Body, cancellationToken: context.RequestAborted);
            if (request is null || string.IsNullOrWhiteSpace(request.ClientId))
            {
                return Results.BadRequest();
            }

            lifecycleBehavior.CloseClient(request.ClientId);
            return Results.Ok();
        });

        app.MapFallback(() =>
        {
            string entryFilePath = Path.Combine(webRootPath, configuredOptions.DefaultFileName);
            if (File.Exists(entryFilePath))
            {
                return Results.NotFound();
            }

            return Results.Content(
                $"""
                Unity WebGL build was not found.

                Put your exported build into:
                {webRootPath}

                Expected entry file:
                {configuredOptions.DefaultFileName}
                """,
                "text/plain");
        });
    }

    private static string BuildWebRootPath(IHostEnvironment hostEnvironment, WebGlServerOptions serverOptions)
    {
        return Path.GetFullPath(Path.Combine(hostEnvironment.ContentRootPath, serverOptions.BuildPath));
    }

    private static void OpenBrowserWhenReady(WebApplication app, int port)
    {
        IHostApplicationLifetime applicationLifetime = app.Services.GetRequiredService<IHostApplicationLifetime>();
        applicationLifetime.ApplicationStarted.Register(() =>
        {
            ProcessStartInfo startInfo = new()
            {
                FileName = $"http://127.0.0.1:{port}/",
                UseShellExecute = true
            };

            Process.Start(startInfo);
        });
    }

    private static string? SelectBuildPath()
    {
        using FolderBrowserDialog folderBrowserDialog = new()
        {
            Description = "Выберите папку Unity WebGL билда",
            UseDescriptionForTitle = true,
            ShowNewFolderButton = false
        };

        DialogResult dialogResult = folderBrowserDialog.ShowDialog();
        return dialogResult == DialogResult.OK ? folderBrowserDialog.SelectedPath : null;
    }

    private static int ResolvePort(string[] args)
    {
        string? portArgument = TryGetArgumentValue(args, "--port");
        return int.TryParse(portArgument, out int parsedPort) ? parsedPort : 8080;
    }

    private static string? TryGetArgumentValue(string[] args, string argumentName)
    {
        for (int i = 0; i < args.Length - 1; i++)
        {
            if (string.Equals(args[i], argumentName, StringComparison.OrdinalIgnoreCase))
            {
                return args[i + 1];
            }
        }

        return null;
    }

    private static int GetFreePort()
    {
        TcpListener listener = new(IPAddress.Loopback, 0);
        listener.Start();

        try
        {
            return ((IPEndPoint)listener.LocalEndpoint).Port;
        }
        finally
        {
            listener.Stop();
        }
    }

    private static bool IsIndexRequest(PathString requestPath)
    {
        return requestPath == "/" || requestPath == "/index.html";
    }
}
