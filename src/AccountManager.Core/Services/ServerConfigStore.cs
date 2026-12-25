using System.Text.Json;
using System.Text.Json.Serialization;
using AccountManager.Contracts;

namespace AccountManager.Core.Services;

public sealed partial class ServerConfigStore
{
    [JsonSourceGenerationOptions(WriteIndented = true, PropertyNameCaseInsensitive = true)]
    [JsonSerializable(typeof(ServerConfig))]
    [JsonSerializable(typeof(SmtpConfig))]
    [JsonSerializable(typeof(ThemeConfig))]
    [JsonSerializable(typeof(EmailThemeConfig))]
    [JsonSerializable(typeof(EmailNotificationsConfig))]
    private sealed partial class PrettyConfigJsonContext : JsonSerializerContext;

    private readonly string _configPath;

    public ServerConfigStore(string configPath)
    {
        _configPath = configPath;
    }

    public static string TryReadLanguageOrSystem(string configPath)
    {
        try
        {
            if (File.Exists(configPath))
            {
                var json = File.ReadAllText(configPath);
                var raw = JsonSerializer.Deserialize(json, ContractsJsonContext.Default.ServerConfig);
                if (raw is not null && LocalizationService.TryMapLanguage(raw.Language, out var mapped))
                {
                    return mapped;
                }
            }
        }
        catch
        {

        }

        return LocalizationService.ResolveSystemLanguage();
    }

    public static bool IsRunningInContainer()
    {
        var value = Environment.GetEnvironmentVariable("DOTNET_RUNNING_IN_CONTAINER");
        return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(value, "1", StringComparison.Ordinal);
    }

    public static string ResolveDataDirectory()
    {
        var envDir = Environment.GetEnvironmentVariable("AM_DATA_DIR");
        if (!string.IsNullOrWhiteSpace(envDir))
        {
            return Path.GetFullPath(envDir.Trim());
        }

        return Path.Combine(AppContext.BaseDirectory, "data");
    }

    public static ServerConfig CreateDefaultConfig()
    {
        var envLang = Environment.GetEnvironmentVariable("AM_LANGUAGE");
        var language = LocalizationService.TryMapLanguage(envLang, out var mappedLang)
            ? mappedLang
            : LocalizationService.ResolveSystemLanguage();

        var envBrand = Environment.GetEnvironmentVariable("AM_BRAND_NAME");
        var brandName = ServerConfigValidator.TryValidateBrandName(envBrand, out var validBrand, out _)
            ? validBrand
            : ServerConfig.DefaultBrandName;

        var listenPort = int.TryParse(Environment.GetEnvironmentVariable("AM_PORT"), out var p) && p is >= 1 and <= 65535
            ? p
            : ServerConfig.DefaultListenPort;

        var adminPort = int.TryParse(Environment.GetEnvironmentVariable("AM_ADMIN_PORT"), out var ap) && ap is >= 1 and <= 65535 && ap != listenPort
            ? ap
            : ServerConfig.DefaultAdminPanelPort;

        var envPublicBase = (Environment.GetEnvironmentVariable("AM_PUBLIC_BASE_URL") ?? string.Empty).Trim().TrimEnd('/');
        var publicBaseUrl = Uri.TryCreate(envPublicBase, UriKind.Absolute, out var parsedPub) &&
                            (parsedPub.Scheme == Uri.UriSchemeHttp || parsedPub.Scheme == Uri.UriSchemeHttps) &&
                            string.IsNullOrEmpty(parsedPub.Query) &&
                            string.IsNullOrEmpty(parsedPub.Fragment)
            ? envPublicBase
            : string.Empty;

        return new ServerConfig
        {
            BrandName = brandName,
            ListenPort = listenPort,
            AdminPanelPort = adminPort,
            PublicBaseUrl = publicBaseUrl,
            Language = language,
            EnableAdminPanel = IsRunningInContainer(),
            AllowAdminPanelPublicAccess = true
        };
    }

    public ServerConfig LoadOrCreateDefault()
    {
        if (!File.Exists(_configPath))
        {
            var defaults = CreateDefaultConfig();
            Save(defaults);
            return defaults;
        }

        try
        {
            var json = File.ReadAllText(_configPath);
            var raw = JsonSerializer.Deserialize(json, PrettyConfigJsonContext.Default.ServerConfig);
            if (raw is null ||
                !ServerConfigValidator.TryValidate(
                    raw.ListenIp,
                    raw.ListenPort.ToString(),
                    raw.Smtp,
                    out var normalized,
                    out _,
                    raw.PublicBaseUrl,
                    raw.Theme,
                    raw.Language,
                    raw.AutoStartDesktop,
                    raw.EmailTheme,
                    raw.EmailNotifications,
                    raw.BrandName,
                    raw.EnableAdminPanel,
                    raw.AllowAdminPanelPublicAccess,
                    raw.AdminPanelPort.ToString()) ||
                normalized is null)
            {
                return ResetToDefaults();
            }

            return normalized;
        }
        catch
        {
            return ResetToDefaults();
        }
    }

    public void Save(ServerConfig config)
    {
        var directory = Path.GetDirectoryName(_configPath);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        var json = JsonSerializer.Serialize(config, PrettyConfigJsonContext.Default.ServerConfig);
        File.WriteAllText(_configPath, json);
    }

    private ServerConfig ResetToDefaults()
    {
        var defaults = CreateDefaultConfig();
        Save(defaults);
        return defaults;
    }
}
