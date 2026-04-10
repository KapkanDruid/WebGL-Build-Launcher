using System.Collections.Concurrent;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;

namespace UnityWebGlTestServer.Behaviors;

public sealed class UnityWebGlCompressionBehavior
{
    private readonly ConcurrentDictionary<string, string?> _contentEncodingCache = new(StringComparer.OrdinalIgnoreCase);
    private readonly bool _shouldUseContentEncodingForUnityWebFiles;

    public UnityWebGlCompressionBehavior(string webRootPath)
    {
        _shouldUseContentEncodingForUnityWebFiles = ResolveUnityWebEncodingMode(webRootPath);
    }

    public void ConfigureContentTypes(FileExtensionContentTypeProvider provider)
    {
        provider.Mappings[".data"] = "application/octet-stream";
        provider.Mappings[".framework.js"] = "application/javascript";
        provider.Mappings[".js"] = "application/javascript";
        provider.Mappings[".loader.js"] = "application/javascript";
        provider.Mappings[".mem"] = "application/octet-stream";
        provider.Mappings[".symbols.json"] = "application/json";
        provider.Mappings[".unityweb"] = "application/octet-stream";
        provider.Mappings[".wasm"] = "application/wasm";
    }

    public void ApplyHeaders(string physicalPath, IHeaderDictionary headers)
    {
        string fileName = Path.GetFileName(physicalPath);
        string normalizedFileName = GetNormalizedFileName(fileName);
        string normalizedExtension = Path.GetExtension(normalizedFileName);

        if (TryResolveContentType(normalizedExtension, out string? contentType))
        {
            headers.ContentType = contentType;
        }

        string? contentEncoding = ResolveContentEncoding(physicalPath, fileName);
        if (!string.IsNullOrWhiteSpace(contentEncoding))
        {
            headers.ContentEncoding = contentEncoding;
        }
    }

    private static bool TryResolveContentType(string normalizedExtension, out string? contentType)
    {
        contentType = normalizedExtension.ToLowerInvariant() switch
        {
            ".data" => "application/octet-stream",
            ".html" => "text/html; charset=utf-8",
            ".js" => "application/javascript",
            ".json" => "application/json",
            ".mem" => "application/octet-stream",
            ".wasm" => "application/wasm",
            _ => null
        };

        return contentType is not null;
    }

    private string? ResolveContentEncoding(string physicalPath, string fileName)
    {
        if (fileName.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
        {
            return "gzip";
        }

        if (fileName.EndsWith(".br", StringComparison.OrdinalIgnoreCase))
        {
            return "br";
        }

        if (!fileName.EndsWith(".unityweb", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (!_shouldUseContentEncodingForUnityWebFiles)
        {
            return null;
        }

        return _contentEncodingCache.GetOrAdd(physicalPath, DetectUnityWebContentEncoding);
    }

    private static string GetNormalizedFileName(string fileName)
    {
        if (fileName.EndsWith(".gz", StringComparison.OrdinalIgnoreCase))
        {
            return fileName[..^3];
        }

        if (fileName.EndsWith(".br", StringComparison.OrdinalIgnoreCase))
        {
            return fileName[..^3];
        }

        if (fileName.EndsWith(".unityweb", StringComparison.OrdinalIgnoreCase))
        {
            return fileName[..^9];
        }

        return fileName;
    }

    private static string? DetectUnityWebContentEncoding(string physicalPath)
    {
        using FileStream fileStream = File.OpenRead(physicalPath);
        Span<byte> headerBuffer = stackalloc byte[2];
        int bytesRead = fileStream.Read(headerBuffer);

        if (bytesRead >= 2 && headerBuffer[0] == 0x1F && headerBuffer[1] == 0x8B)
        {
            return "gzip";
        }

        return "br";
    }

    private static bool ResolveUnityWebEncodingMode(string webRootPath)
    {
        if (!Directory.Exists(webRootPath))
        {
            return true;
        }

        string[] loaderFiles = Directory.GetFiles(webRootPath, "*.loader.js", SearchOption.AllDirectories);
        foreach (string loaderFile in loaderFiles)
        {
            string loaderContent = File.ReadAllText(loaderFile);
            if (loaderContent.Contains("decompressionFallback", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        string indexFilePath = Path.Combine(webRootPath, "index.html");
        if (File.Exists(indexFilePath))
        {
            string indexContent = File.ReadAllText(indexFilePath);
            if (indexContent.Contains("decompressionFallback", StringComparison.OrdinalIgnoreCase))
            {
                return false;
            }
        }

        return true;
    }
}
