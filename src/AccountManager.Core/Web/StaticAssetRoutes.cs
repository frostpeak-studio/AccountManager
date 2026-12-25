using System.IO;
using System.Text;
using AccountManager.Contracts;
using AccountManager.Core.Services;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.StaticFiles;

namespace AccountManager.Core.Web;

public static class StaticAssetRoutes
{
    private static readonly FileExtensionContentTypeProvider ContentTypeProvider = CreateContentTypeProvider();

    private static FileExtensionContentTypeProvider CreateContentTypeProvider()
    {
        var provider = new FileExtensionContentTypeProvider();
        provider.Mappings[".ico"] = "image/x-icon";
        provider.Mappings[".webp"] = "image/webp";
        provider.Mappings[".svg"] = "image/svg+xml";
        provider.Mappings[".webmanifest"] = "application/manifest+json; charset=utf-8";
        return provider;
    }

    public static void UsePhysicalWebAssets(
        this WebApplication app,
        string rootDirectoryName,
        Func<ThemeConfig> getThemeConfig,
        Func<string> getBrandName,
        CustomFaviconService? faviconService = null,
        bool injectBrandIntoIndex = true)
    {
        var rootFullPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, rootDirectoryName));
        var fallbackFaviconPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "wwwroot", "favicon.ico"));
        var sharedStyleCssPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, "wwwroot", "css", "style.css"));

        app.Use(async (context, next) =>
        {
            if (HttpMethods.IsGet(context.Request.Method) || HttpMethods.IsHead(context.Request.Method))
            {
                var path = context.Request.Path.Value ?? "/";
                if (string.Equals(path, "/css/theme.css", StringComparison.OrdinalIgnoreCase))
                {
                    context.Response.ContentType = "text/css; charset=utf-8";
                    context.Response.Headers.CacheControl = "no-store, no-cache";
                    if (!HttpMethods.IsHead(context.Request.Method))
                    {
                        await context.Response.WriteAsync(BuildThemeCss(getThemeConfig()), context.RequestAborted);
                    }
                    return;
                }

                if (string.Equals(path, "/css/style.css", StringComparison.OrdinalIgnoreCase) &&
                    !TryResolvePhysicalFile(rootFullPath, "/css/style.css", out _) &&
                    File.Exists(sharedStyleCssPath))
                {
                    await WritePhysicalFileAsync(context, sharedStyleCssPath, "/css/style.css");
                    return;
                }

                if (string.Equals(path, "/favicon.ico", StringComparison.OrdinalIgnoreCase))
                {
                    if (faviconService is not null &&
                        faviconService.TryGetActiveFavicon(out var customFaviconBytes, out var customContentType))
                    {
                        context.Response.StatusCode = StatusCodes.Status200OK;
                        context.Response.ContentType = customContentType;
                        context.Response.ContentLength = customFaviconBytes.Length;
                        context.Response.Headers.CacheControl = "no-store, no-cache";
                        if (!HttpMethods.IsHead(context.Request.Method))
                        {
                            await context.Response.Body.WriteAsync(customFaviconBytes, context.RequestAborted);
                        }
                        return;
                    }

                    if (TryResolvePhysicalFile(rootFullPath, "/favicon.ico", out var localFavicon))
                    {
                        await WritePhysicalFileAsync(context, localFavicon, "/favicon.ico");
                        return;
                    }

                    if (File.Exists(fallbackFaviconPath))
                    {
                        await WritePhysicalFileAsync(context, fallbackFaviconPath, "/favicon.ico");
                        return;
                    }
                }

                var lookupPath = string.Equals(path, "/", StringComparison.Ordinal) ? "/index.html" : path;
                if (TryResolvePhysicalFile(rootFullPath, lookupPath, out var filePath))
                {
                    if (injectBrandIntoIndex && string.Equals(lookupPath, "/index.html", StringComparison.OrdinalIgnoreCase))
                    {
                        await WriteBrandedIndexFileAsync(context, filePath, getBrandName());
                        return;
                    }

                    await WritePhysicalFileAsync(context, filePath, lookupPath);
                    return;
                }
            }

            await next();
        });
    }

    public static void MapPhysicalSpaFallback(
        this WebApplication app,
        string rootDirectoryName,
        Func<string> getBrandName,
        bool injectBrandIntoIndex = true,
        string? missingIndexPlaceholderText = null)
    {
        var rootFullPath = Path.GetFullPath(Path.Combine(AppContext.BaseDirectory, rootDirectoryName));

        app.MapFallback(async context =>
        {
            var path = context.Request.Path.Value ?? "/";
            if ((!HttpMethods.IsGet(context.Request.Method) && !HttpMethods.IsHead(context.Request.Method)) ||
                path.StartsWith("/api/", StringComparison.OrdinalIgnoreCase) ||
                string.Equals(path, "/api", StringComparison.OrdinalIgnoreCase) ||
                path.StartsWith("/.well-known/", StringComparison.OrdinalIgnoreCase))
            {
                context.Response.StatusCode = StatusCodes.Status404NotFound;
                return;
            }

            if (TryResolvePhysicalFile(rootFullPath, "/index.html", out var indexFilePath))
            {
                if (injectBrandIntoIndex)
                {
                    await WriteBrandedIndexFileAsync(context, indexFilePath, getBrandName());
                }
                else
                {
                    await WritePhysicalFileAsync(context, indexFilePath, "/index.html");
                }
                return;
            }

            if (!string.IsNullOrEmpty(missingIndexPlaceholderText))
            {
                context.Response.StatusCode = StatusCodes.Status200OK;
                context.Response.ContentType = "text/plain; charset=utf-8";
                if (!HttpMethods.IsHead(context.Request.Method))
                {
                    await context.Response.WriteAsync(missingIndexPlaceholderText, context.RequestAborted);
                }
                return;
            }

            context.Response.StatusCode = StatusCodes.Status404NotFound;
        });
    }

    private static bool TryResolvePhysicalFile(string rootFullPath, string requestPath, out string resolvedFilePath)
    {
        resolvedFilePath = string.Empty;
        if (string.IsNullOrWhiteSpace(requestPath) || !Directory.Exists(rootFullPath))
        {
            return false;
        }

        var relative = requestPath.TrimStart('/').Replace('/', Path.DirectorySeparatorChar);
        if (string.IsNullOrWhiteSpace(relative))
        {
            return false;
        }

        string candidate;
        try
        {
            candidate = Path.GetFullPath(Path.Combine(rootFullPath, relative));
        }
        catch
        {
            return false;
        }

        var normalizedRoot = rootFullPath.EndsWith(Path.DirectorySeparatorChar)
            ? rootFullPath
            : rootFullPath + Path.DirectorySeparatorChar;
        if (!candidate.StartsWith(normalizedRoot, StringComparison.OrdinalIgnoreCase))
        {
            return false;
        }

        if (!File.Exists(candidate))
        {
            return false;
        }

        resolvedFilePath = candidate;
        return true;
    }

    private static async Task WriteBrandedIndexFileAsync(HttpContext context, string filePath, string rawBrandName)
    {
        var brandName = string.IsNullOrWhiteSpace(rawBrandName)
            ? KernelConstants.DefaultBrandName
            : rawBrandName.Trim();
        var encodedBrand = System.Net.WebUtility.HtmlEncode(brandName);
        var html = await File.ReadAllTextAsync(filePath, Encoding.UTF8, context.RequestAborted);
        html = html.Replace("<title>FrostPeak Account</title>", $"<title>{encodedBrand} Account</title>", StringComparison.Ordinal);
        html = html.Replace("<head>", $"<head>\n    <meta name=\"fp-brand\" content=\"{encodedBrand}\">", StringComparison.Ordinal);
        var bytes = Encoding.UTF8.GetBytes(html);

        context.Response.StatusCode = StatusCodes.Status200OK;
        context.Response.ContentType = "text/html; charset=utf-8";
        context.Response.ContentLength = bytes.Length;
        context.Response.Headers.CacheControl = "no-store, no-cache";
        if (!HttpMethods.IsHead(context.Request.Method))
        {
            await context.Response.Body.WriteAsync(bytes, context.RequestAborted);
        }
    }

    private static async Task WritePhysicalFileAsync(HttpContext context, string filePath, string routePath)
    {
        var fileInfo = new FileInfo(filePath);
        context.Response.StatusCode = StatusCodes.Status200OK;
        context.Response.ContentType = ResolveContentType(ContentTypeProvider, routePath);
        context.Response.ContentLength = fileInfo.Length;
        context.Response.Headers.CacheControl = ResolveCacheControl(routePath);
        if (string.Equals(routePath, "/sw.js", StringComparison.OrdinalIgnoreCase))
        {
            context.Response.Headers["Service-Worker-Allowed"] = "/";
        }
        if (!HttpMethods.IsHead(context.Request.Method))
        {
            await context.Response.SendFileAsync(filePath, context.RequestAborted);
        }
    }

    private static string ResolveContentType(FileExtensionContentTypeProvider provider, string routePath)
    {
        if (routePath.EndsWith(".js", StringComparison.OrdinalIgnoreCase))
        {
            return "application/javascript; charset=utf-8";
        }
        if (routePath.EndsWith(".css", StringComparison.OrdinalIgnoreCase))
        {
            return "text/css; charset=utf-8";
        }
        if (routePath.EndsWith(".html", StringComparison.OrdinalIgnoreCase))
        {
            return "text/html; charset=utf-8";
        }
        return provider.TryGetContentType(routePath, out var mime)
            ? mime
            : "application/octet-stream";
    }

    private static string ResolveCacheControl(string routePath)
    {
        if (routePath.EndsWith(".html", StringComparison.OrdinalIgnoreCase) ||
            routePath.EndsWith(".js", StringComparison.OrdinalIgnoreCase) ||
            routePath.EndsWith(".css", StringComparison.OrdinalIgnoreCase) ||
            routePath.EndsWith(".webmanifest", StringComparison.OrdinalIgnoreCase))
        {
            return "no-cache";
        }
        return "public, max-age=3600";
    }

    private static string BuildThemeCss(ThemeConfig theme)
    {
        var sb = new StringBuilder();
        sb.AppendLine(":root {");
        sb.AppendLine($"  --bg-color: {theme.LightBgColor};");
        sb.AppendLine($"  --text-color: {theme.LightTextColor};");
        sb.AppendLine($"  --card-bg: {theme.LightCardBg};");
        sb.AppendLine($"  --input-border: {theme.LightBorderColor};");
        sb.AppendLine($"  --dropdown-bg: {theme.LightDropdownBg};");
        sb.AppendLine($"  --input-bg: {theme.LightInputBg};");
        sb.AppendLine($"  --accent: {theme.Accent};");
        sb.AppendLine($"  --accent-hover: {theme.AccentHover};");
        sb.AppendLine($"  --on-accent: {theme.OnAccent};");
        sb.AppendLine($"  --radius: {theme.RadiusPx}px;");
        sb.AppendLine("}");
        sb.AppendLine();
        sb.AppendLine("@media (prefers-color-scheme: dark) {");
        sb.AppendLine("  :root {");
        sb.AppendLine($"    --bg-color: {theme.DarkBgColor};");
        sb.AppendLine($"    --text-color: {theme.DarkTextColor};");
        sb.AppendLine($"    --card-bg: {theme.DarkCardBg};");
        sb.AppendLine($"    --input-border: {theme.DarkBorderColor};");
        sb.AppendLine($"    --dropdown-bg: {theme.DarkDropdownBg};");
        sb.AppendLine($"    --input-bg: {theme.DarkInputBg};");
        sb.AppendLine("  }");
        sb.AppendLine("}");
        return sb.ToString();
    }
}
