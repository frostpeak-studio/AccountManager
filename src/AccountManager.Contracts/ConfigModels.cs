using System.Globalization;
using System.Net;
using System.Net.Mail;
using System.Net.Sockets;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace AccountManager.Contracts;

public sealed record SmtpConfig
{
    public const int DefaultPort = 587;
    public const string DefaultFromName = "FrostPeak Studio";
    public const string DefaultSecurityMode = "auto";

    public string Host { get; init; } = string.Empty;
    public int Port { get; init; } = DefaultPort;
    public string SecurityMode { get; init; } = DefaultSecurityMode;
    public string FromEmail { get; init; } = string.Empty;
    public string FromName { get; init; } = DefaultFromName;
    public string Username { get; init; } = string.Empty;
    public string Password { get; init; } = string.Empty;

    [JsonIgnore]
    public bool IsConfigured =>
        !string.IsNullOrWhiteSpace(Host) &&
        Port is >= 1 and <= 65535 &&
        !string.IsNullOrWhiteSpace(FromEmail);

    [JsonIgnore]
    public string SummaryText => IsConfigured
        ? LocalizationService.Format("SmtpConfiguredSummary", Host, Port, FromEmail)
        : LocalizationService.T("SmtpUnconfiguredSummary");
}

public sealed record ThemeConfig
{
    public const int DefaultRadiusPx = 0;
    public const int MinRadiusPx = 0;
    public const int MaxRadiusPx = 64;

    public const string DefaultAccent = "#3e66c9";
    public const string DefaultAccentHover = "#2f4ea1";
    public const string DefaultOnAccent = "#ffffff";

    public const string DefaultLightBgColor = "#e9edf7";
    public const string DefaultLightTextColor = "#0a0a0a";
    public const string DefaultLightCardBg = DefaultLightBgColor;
    public const string DefaultLightBorderColor = "#ccd4e0";
    public const string DefaultLightDropdownBg = "#f8faff";
    public const string DefaultLightInputBg = "rgba(128, 128, 128, 0.06)";

    public const string DefaultDarkBgColor = "#0a0d17";
    public const string DefaultDarkTextColor = "#e9e9e9";
    public const string DefaultDarkCardBg = DefaultDarkBgColor;
    public const string DefaultDarkBorderColor = "#2a2f3d";
    public const string DefaultDarkDropdownBg = "#1a1f2e";
    public const string DefaultDarkInputBg = "rgba(255, 255, 255, 0.04)";

    public int RadiusPx { get; init; } = DefaultRadiusPx;
    public string Accent { get; init; } = DefaultAccent;
    public string AccentHover { get; init; } = DefaultAccentHover;
    public string OnAccent { get; init; } = DefaultOnAccent;

    public string LightBgColor { get; init; } = DefaultLightBgColor;
    public string LightTextColor { get; init; } = DefaultLightTextColor;
    public string LightCardBg { get; init; } = DefaultLightCardBg;
    public string LightBorderColor { get; init; } = DefaultLightBorderColor;
    public string LightDropdownBg { get; init; } = DefaultLightDropdownBg;
    public string LightInputBg { get; init; } = DefaultLightInputBg;

    public string DarkBgColor { get; init; } = DefaultDarkBgColor;
    public string DarkTextColor { get; init; } = DefaultDarkTextColor;
    public string DarkCardBg { get; init; } = DefaultDarkCardBg;
    public string DarkBorderColor { get; init; } = DefaultDarkBorderColor;
    public string DarkDropdownBg { get; init; } = DefaultDarkDropdownBg;
    public string DarkInputBg { get; init; } = DefaultDarkInputBg;
}

public sealed record EmailThemeConfig
{
    public const string DefaultOuterBgColor = "#e9edf7";
    public const string DefaultCardBgColor = "#f8faff";
    public const string DefaultBorderColor = "#ccd4e0";
    public const string DefaultTextColor = "#0a0a0a";
    public const string DefaultSecondaryTextColor = "#555e70";
    public const string DefaultFooterTextColor = "#667085";
    public const string DefaultAccentColor = "#3e66c9";
    public const string DefaultOnAccentColor = "#ffffff";

    public string OuterBgColor { get; init; } = DefaultOuterBgColor;
    public string CardBgColor { get; init; } = DefaultCardBgColor;
    public string BorderColor { get; init; } = DefaultBorderColor;
    public string TextColor { get; init; } = DefaultTextColor;
    public string SecondaryTextColor { get; init; } = DefaultSecondaryTextColor;
    public string FooterTextColor { get; init; } = DefaultFooterTextColor;
    public string AccentColor { get; init; } = DefaultAccentColor;
    public string OnAccentColor { get; init; } = DefaultOnAccentColor;
}

public sealed record EmailNotificationsConfig
{
    public const string DefaultRegisterPath = "/personal-info";
    public const string DefaultSecurityPath = "/security/activity";

    public string GlobalBaseUrl { get; init; } = string.Empty;

    public bool RegisterEnabled { get; init; } = true;
    public string RegisterPath { get; init; } = DefaultRegisterPath;

    public bool LoginEnabled { get; init; } = true;
    public string LoginPath { get; init; } = DefaultSecurityPath;

    public bool LogoutEnabled { get; init; } = false;
    public string LogoutPath { get; init; } = DefaultSecurityPath;

    public bool OAuthAuthorizeEnabled { get; init; } = true;
    public string OAuthAuthorizePath { get; init; } = DefaultSecurityPath;

    public bool SecurityChangeEnabled { get; init; } = true;
    public string SecurityChangePath { get; init; } = DefaultSecurityPath;

    public string? BuildActionUrl(string? relativePath)
    {
        if (string.IsNullOrWhiteSpace(GlobalBaseUrl) || string.IsNullOrWhiteSpace(relativePath))
        {
            return null;
        }

        var baseUrl = GlobalBaseUrl.Trim().TrimEnd('/');
        var trimmedPath = relativePath.Trim();
        if (!trimmedPath.StartsWith('/'))
        {
            trimmedPath = "/" + trimmedPath;
        }

        return $"{baseUrl}{trimmedPath}";
    }
}

public sealed record ServerConfig
{
    public const string DefaultListenIp = "0.0.0.0";
    public const int DefaultListenPort = 50000;
    public const int DefaultAdminPanelPort = 50001;
    public const string DefaultBrandName = KernelConstants.DefaultBrandName;
    public const int MaxBrandNameLength = 64;

    public string BrandName { get; init; } = DefaultBrandName;
    public string ListenIp { get; init; } = DefaultListenIp;
    public int ListenPort { get; init; } = DefaultListenPort;
    public bool EnableAdminPanel { get; init; } = false;
    public bool AllowAdminPanelPublicAccess { get; init; } = true;
    public int AdminPanelPort { get; init; } = DefaultAdminPanelPort;
    public string PublicBaseUrl { get; init; } = string.Empty;
    public string Language { get; init; } = string.Empty;
    public bool AutoStartDesktop { get; init; } = true;
    public SmtpConfig Smtp { get; init; } = new();
    public ThemeConfig Theme { get; init; } = new();
    public EmailThemeConfig EmailTheme { get; init; } = new();
    public EmailNotificationsConfig EmailNotifications { get; init; } = new();

    [JsonIgnore]
    public string ListenUrl => FormatListenUrl(ListenIp, ListenPort);

    [JsonIgnore]
    public string AdminListenUrl => FormatListenUrl(AllowAdminPanelPublicAccess ? "0.0.0.0" : "127.0.0.1", AdminPanelPort);

    public static string FormatListenUrl(string listenIp, int listenPort)
    {
        if (IPAddress.TryParse(listenIp, out var ip) && ip.AddressFamily == AddressFamily.InterNetworkV6)
        {
            return $"http://[{ip}]:{listenPort}";
        }

        return $"http://{listenIp}:{listenPort}";
    }
}

public static partial class ServerConfigValidator
{
    private static readonly HashSet<string> AllowedSecurityModes = new(StringComparer.OrdinalIgnoreCase)
    {
        "auto",
        "ssl",
        "starttls",
        "none"
    };

    [GeneratedRegex("^#(?:[0-9a-fA-F]{3}|[0-9a-fA-F]{4}|[0-9a-fA-F]{6}|[0-9a-fA-F]{8})$")]
    private static partial Regex HexColorRegex();

    [GeneratedRegex(@"^rgba?\(\s*(\d{1,3})\s*,\s*(\d{1,3})\s*,\s*(\d{1,3})(?:\s*,\s*(0|1|0?\.\d+|1\.0+))?\s*\)$", RegexOptions.IgnoreCase)]
    private static partial Regex RgbColorRegex();

    public static bool TryValidateBrandName(string? rawBrandName, out string normalizedBrandName, out string? errorMessage)
    {
        var trimmed = (rawBrandName ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            normalizedBrandName = string.Empty;
            errorMessage = LocalizationService.T("ValBrandNameEmpty");
            return false;
        }

        if (trimmed.Length > ServerConfig.MaxBrandNameLength || trimmed.Any(char.IsControl))
        {
            normalizedBrandName = string.Empty;
            errorMessage = LocalizationService.Format("ValBrandNameTooLong", ServerConfig.MaxBrandNameLength);
            return false;
        }

        normalizedBrandName = trimmed;
        errorMessage = null;
        return true;
    }

    public static bool TryValidate(
        string? listenIp,
        string? listenPortText,
        SmtpConfig? smtp,
        out ServerConfig? config,
        out string? errorMessage,
        string? publicBaseUrl = null,
        ThemeConfig? theme = null,
        string? language = null,
        bool autoStartDesktop = true,
        EmailThemeConfig? emailTheme = null,
        EmailNotificationsConfig? emailNotifications = null,
        string? brandName = null,
        bool enableAdminPanel = false,
        bool allowAdminPanelPublicAccess = true,
        string? adminPanelPortText = null)
    {
        config = null;

        var trimmedIp = listenIp?.Trim();
        if (string.IsNullOrWhiteSpace(trimmedIp))
        {
            errorMessage = LocalizationService.T("ValListenIpEmpty");
            return false;
        }

        if (!IPAddress.TryParse(trimmedIp, out var parsedIp))
        {
            errorMessage = LocalizationService.T("ValListenIpInvalid");
            return false;
        }

        var trimmedPort = listenPortText?.Trim();
        if (!int.TryParse(trimmedPort, out var port) || port < 1 || port > 65535)
        {
            errorMessage = LocalizationService.T("ValListenPortInvalid");
            return false;
        }

        var adminPort = ServerConfig.DefaultAdminPanelPort;
        if (adminPanelPortText is not null)
        {
            var trimmedAdminPort = adminPanelPortText.Trim();
            if (!int.TryParse(trimmedAdminPort, out adminPort) || adminPort < 1 || adminPort > 65535)
            {
                errorMessage = LocalizationService.T("ValAdminPortInvalid");
                return false;
            }
        }

        if (enableAdminPanel && adminPort == port)
        {
            errorMessage = LocalizationService.T("ValAdminPortConflict");
            return false;
        }

        var normalizedPublicBaseUrl = string.Empty;
        if (!string.IsNullOrWhiteSpace(publicBaseUrl))
        {
            var trimmedBase = publicBaseUrl.Trim().TrimEnd('/');
            if (!Uri.TryCreate(trimmedBase, UriKind.Absolute, out var parsedBase) ||
                (parsedBase.Scheme != Uri.UriSchemeHttp && parsedBase.Scheme != Uri.UriSchemeHttps) ||
                !string.IsNullOrEmpty(parsedBase.Query) ||
                !string.IsNullOrEmpty(parsedBase.Fragment))
            {
                errorMessage = LocalizationService.T("ValPublicUrlInvalid");
                return false;
            }

            normalizedPublicBaseUrl = trimmedBase;
        }

        var normalizedBrandName = TryValidateBrandName(brandName, out var validBrand, out _)
            ? validBrand
            : ServerConfig.DefaultBrandName;
        var normalizedLanguage = LocalizationService.TryMapLanguage(language, out var mappedLang)
            ? mappedLang
            : LocalizationService.ResolveSystemLanguage();
        var normalizedSmtp = NormalizeSmtpOrDefault(smtp);
        var normalizedTheme = NormalizeThemeOrDefault(theme);
        var normalizedEmailTheme = NormalizeEmailThemeOrDefault(emailTheme);
        if (!TryValidateNotificationBaseUrl(emailNotifications?.GlobalBaseUrl, out var normalizedNotifyBase, out var baseErr))
        {
            errorMessage = baseErr;
            return false;
        }
        var normalizedEmailNotifications = NormalizeEmailNotificationsOrDefault(emailNotifications) with
        {
            GlobalBaseUrl = normalizedNotifyBase
        };
        config = new ServerConfig
        {
            BrandName = normalizedBrandName,
            ListenIp = parsedIp.ToString(),
            ListenPort = port,
            EnableAdminPanel = enableAdminPanel,
            AllowAdminPanelPublicAccess = allowAdminPanelPublicAccess,
            AdminPanelPort = adminPort,
            PublicBaseUrl = normalizedPublicBaseUrl,
            Language = normalizedLanguage,
            AutoStartDesktop = autoStartDesktop,
            Smtp = normalizedSmtp,
            Theme = normalizedTheme,
            EmailTheme = normalizedEmailTheme,
            EmailNotifications = normalizedEmailNotifications
        };
        errorMessage = null;
        return true;
    }

    public static bool TryNormalizeCssColor(string? rawValue, out string normalizedColor)
    {
        normalizedColor = string.Empty;
        var trimmed = (rawValue ?? string.Empty).Trim();
        if (string.IsNullOrEmpty(trimmed))
        {
            return false;
        }

        if (HexColorRegex().IsMatch(trimmed))
        {
            normalizedColor = trimmed.ToLowerInvariant();
            return true;
        }

        var match = RgbColorRegex().Match(trimmed);
        if (!match.Success)
        {
            return false;
        }

        if (!int.TryParse(match.Groups[1].Value, out var r) || r > 255 ||
            !int.TryParse(match.Groups[2].Value, out var g) || g > 255 ||
            !int.TryParse(match.Groups[3].Value, out var b) || b > 255)
        {
            return false;
        }

        if (match.Groups[4].Success)
        {
            if (!double.TryParse(match.Groups[4].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out var alpha) ||
                alpha < 0 || alpha > 1)
            {
                return false;
            }

            normalizedColor = $"rgba({r}, {g}, {b}, {alpha.ToString("0.###", CultureInfo.InvariantCulture)})";
            return true;
        }

        normalizedColor = $"rgb({r}, {g}, {b})";
        return true;
    }

    public static ThemeConfig NormalizeThemeOrDefault(ThemeConfig? theme)
    {
        var defaults = new ThemeConfig();
        if (theme is null)
        {
            return defaults;
        }

        var lightBg = TryNormalizeCssColor(theme.LightBgColor, out var lBg) ? lBg : defaults.LightBgColor;
        var darkBg = TryNormalizeCssColor(theme.DarkBgColor, out var dBg) ? dBg : defaults.DarkBgColor;

        return new ThemeConfig
        {
            RadiusPx = Math.Clamp(theme.RadiusPx, ThemeConfig.MinRadiusPx, ThemeConfig.MaxRadiusPx),
            Accent = TryNormalizeCssColor(theme.Accent, out var accent) ? accent : defaults.Accent,
            AccentHover = TryNormalizeCssColor(theme.AccentHover, out var accentHover) ? accentHover : defaults.AccentHover,
            OnAccent = TryNormalizeCssColor(theme.OnAccent, out var onAccent) ? onAccent : defaults.OnAccent,
            LightBgColor = lightBg,
            LightTextColor = TryNormalizeCssColor(theme.LightTextColor, out var lightText) ? lightText : defaults.LightTextColor,
            LightCardBg = TryNormalizeCssColor(theme.LightCardBg, out var lightCard) ? lightCard : lightBg,
            LightBorderColor = TryNormalizeCssColor(theme.LightBorderColor, out var lightBorder) ? lightBorder : defaults.LightBorderColor,
            LightDropdownBg = TryNormalizeCssColor(theme.LightDropdownBg, out var lightDrop) ? lightDrop : defaults.LightDropdownBg,
            LightInputBg = TryNormalizeCssColor(theme.LightInputBg, out var lightInput) ? lightInput : defaults.LightInputBg,
            DarkBgColor = darkBg,
            DarkTextColor = TryNormalizeCssColor(theme.DarkTextColor, out var darkText) ? darkText : defaults.DarkTextColor,
            DarkCardBg = TryNormalizeCssColor(theme.DarkCardBg, out var darkCard) ? darkCard : darkBg,
            DarkBorderColor = TryNormalizeCssColor(theme.DarkBorderColor, out var darkBorder) ? darkBorder : defaults.DarkBorderColor,
            DarkDropdownBg = TryNormalizeCssColor(theme.DarkDropdownBg, out var darkDrop) ? darkDrop : defaults.DarkDropdownBg,
            DarkInputBg = TryNormalizeCssColor(theme.DarkInputBg, out var darkInput) ? darkInput : defaults.DarkInputBg
        };
    }

    public static bool TryValidateTheme(
        string? radiusText,
        string? accentText,
        string? accentHoverText,
        string? onAccentText,
        string? lightBgText,
        string? lightTextText,
        string? lightCardText,
        string? lightBorderText,
        string? lightDropdownText,
        string? lightInputText,
        string? darkBgText,
        string? darkTextText,
        string? darkCardText,
        string? darkBorderText,
        string? darkDropdownText,
        string? darkInputText,
        out ThemeConfig? validated,
        out string? errorMessage)
    {
        validated = null;
        if (!int.TryParse((radiusText ?? string.Empty).Trim(), out var radiusPx) ||
            radiusPx < ThemeConfig.MinRadiusPx ||
            radiusPx > ThemeConfig.MaxRadiusPx)
        {
            errorMessage = LocalizationService.Format("ValRadiusInvalid", ThemeConfig.MinRadiusPx, ThemeConfig.MaxRadiusPx);
            return false;
        }

        if (!TryNormalizeCssColor(accentText, out var accent))
        {
            errorMessage = LocalizationService.T("ValAccentInvalid");
            return false;
        }
        if (!TryNormalizeCssColor(accentHoverText, out var accentHover))
        {
            errorMessage = LocalizationService.T("ValAccentHoverInvalid");
            return false;
        }
        if (!TryNormalizeCssColor(onAccentText, out var onAccent))
        {
            errorMessage = LocalizationService.T("ValOnAccentInvalid");
            return false;
        }

        if (!TryNormalizeCssColor(lightBgText, out var lightBg) ||
            !TryNormalizeCssColor(lightTextText, out var lightText) ||
            !TryNormalizeCssColor(lightCardText, out var lightCard) ||
            !TryNormalizeCssColor(lightBorderText, out var lightBorder) ||
            !TryNormalizeCssColor(lightDropdownText, out var lightDrop) ||
            !TryNormalizeCssColor(lightInputText, out var lightInput))
        {
            errorMessage = LocalizationService.T("ValLightThemeInvalid");
            return false;
        }

        if (!TryNormalizeCssColor(darkBgText, out var darkBg) ||
            !TryNormalizeCssColor(darkTextText, out var darkText) ||
            !TryNormalizeCssColor(darkCardText, out var darkCard) ||
            !TryNormalizeCssColor(darkBorderText, out var darkBorder) ||
            !TryNormalizeCssColor(darkDropdownText, out var darkDrop) ||
            !TryNormalizeCssColor(darkInputText, out var darkInput))
        {
            errorMessage = LocalizationService.T("ValDarkThemeInvalid");
            return false;
        }

        validated = new ThemeConfig
        {
            RadiusPx = radiusPx,
            Accent = accent,
            AccentHover = accentHover,
            OnAccent = onAccent,
            LightBgColor = lightBg,
            LightTextColor = lightText,
            LightCardBg = lightCard,
            LightBorderColor = lightBorder,
            LightDropdownBg = lightDrop,
            LightInputBg = lightInput,
            DarkBgColor = darkBg,
            DarkTextColor = darkText,
            DarkCardBg = darkCard,
            DarkBorderColor = darkBorder,
            DarkDropdownBg = darkDrop,
            DarkInputBg = darkInput
        };
        errorMessage = null;
        return true;
    }

    public static EmailThemeConfig NormalizeEmailThemeOrDefault(EmailThemeConfig? theme)
    {
        var defaults = new EmailThemeConfig();
        if (theme is null)
        {
            return defaults;
        }

        return new EmailThemeConfig
        {
            OuterBgColor = TryNormalizeCssColor(theme.OuterBgColor, out var outerBg) ? outerBg : defaults.OuterBgColor,
            CardBgColor = TryNormalizeCssColor(theme.CardBgColor, out var cardBg) ? cardBg : defaults.CardBgColor,
            BorderColor = TryNormalizeCssColor(theme.BorderColor, out var border) ? border : defaults.BorderColor,
            TextColor = TryNormalizeCssColor(theme.TextColor, out var text) ? text : defaults.TextColor,
            SecondaryTextColor = TryNormalizeCssColor(theme.SecondaryTextColor, out var secText) ? secText : defaults.SecondaryTextColor,
            FooterTextColor = TryNormalizeCssColor(theme.FooterTextColor, out var footerText) ? footerText : defaults.FooterTextColor,
            AccentColor = TryNormalizeCssColor(theme.AccentColor, out var accent) ? accent : defaults.AccentColor,
            OnAccentColor = TryNormalizeCssColor(theme.OnAccentColor, out var onAccent) ? onAccent : defaults.OnAccentColor
        };
    }

    public static bool TryValidateEmailTheme(
        string? outerBgText,
        string? cardBgText,
        string? borderText,
        string? textText,
        string? secondaryTextText,
        string? footerTextText,
        string? accentText,
        string? onAccentText,
        out EmailThemeConfig? validated,
        out string? errorMessage)
    {
        validated = null;
        if (!TryNormalizeCssColor(outerBgText, out var outerBg) ||
            !TryNormalizeCssColor(cardBgText, out var cardBg) ||
            !TryNormalizeCssColor(borderText, out var border) ||
            !TryNormalizeCssColor(textText, out var text) ||
            !TryNormalizeCssColor(secondaryTextText, out var secText) ||
            !TryNormalizeCssColor(footerTextText, out var footerText) ||
            !TryNormalizeCssColor(accentText, out var accent) ||
            !TryNormalizeCssColor(onAccentText, out var onAccent))
        {
            errorMessage = LocalizationService.T("ValEmailThemeInvalid");
            return false;
        }

        validated = new EmailThemeConfig
        {
            OuterBgColor = outerBg,
            CardBgColor = cardBg,
            BorderColor = border,
            TextColor = text,
            SecondaryTextColor = secText,
            FooterTextColor = footerText,
            AccentColor = accent,
            OnAccentColor = onAccent
        };
        errorMessage = null;
        return true;
    }

    public static bool TryValidateNotificationBaseUrl(string? rawBaseUrl, out string normalizedBaseUrl, out string? errorMessage)
    {
        normalizedBaseUrl = string.Empty;
        if (string.IsNullOrWhiteSpace(rawBaseUrl))
        {
            errorMessage = null;
            return true;
        }

        var trimmed = rawBaseUrl.Trim().TrimEnd('/');
        if (!Uri.TryCreate(trimmed, UriKind.Absolute, out var parsed) ||
            (parsed.Scheme != Uri.UriSchemeHttp && parsed.Scheme != Uri.UriSchemeHttps) ||
            !string.IsNullOrEmpty(parsed.Query) ||
            !string.IsNullOrEmpty(parsed.Fragment))
        {
            errorMessage = LocalizationService.T("ValEmailNotifyBaseUrlInvalid");
            return false;
        }

        normalizedBaseUrl = trimmed;
        errorMessage = null;
        return true;
    }

    public static bool TryValidateNotificationPath(string? rawPath, out string normalizedPath, out string? errorMessage)
    {
        normalizedPath = string.Empty;
        if (string.IsNullOrWhiteSpace(rawPath))
        {
            errorMessage = null;
            return true;
        }

        var trimmed = rawPath.Trim();
        if (trimmed.Contains("://", StringComparison.Ordinal) ||
            trimmed.Any(char.IsWhiteSpace))
        {
            errorMessage = LocalizationService.T("ValEmailNotifyPathInvalid");
            return false;
        }

        if (!trimmed.StartsWith('/'))
        {
            trimmed = "/" + trimmed;
        }

        normalizedPath = trimmed;
        errorMessage = null;
        return true;
    }

    public static EmailNotificationsConfig NormalizeEmailNotificationsOrDefault(EmailNotificationsConfig? config)
    {
        var defaults = new EmailNotificationsConfig();
        if (config is null)
        {
            return defaults;
        }

        var baseUrl = TryValidateNotificationBaseUrl(config.GlobalBaseUrl, out var validBase, out _)
            ? validBase
            : defaults.GlobalBaseUrl;

        return new EmailNotificationsConfig
        {
            GlobalBaseUrl = baseUrl,
            RegisterEnabled = config.RegisterEnabled,
            RegisterPath = NormalizeStoredPathOrDefault(config.RegisterPath, defaults.RegisterPath),
            LoginEnabled = config.LoginEnabled,
            LoginPath = NormalizeStoredPathOrDefault(config.LoginPath, defaults.LoginPath),
            LogoutEnabled = config.LogoutEnabled,
            LogoutPath = NormalizeStoredPathOrDefault(config.LogoutPath, defaults.LogoutPath),
            OAuthAuthorizeEnabled = config.OAuthAuthorizeEnabled,
            OAuthAuthorizePath = NormalizeStoredPathOrDefault(config.OAuthAuthorizePath, defaults.OAuthAuthorizePath),
            SecurityChangeEnabled = config.SecurityChangeEnabled,
            SecurityChangePath = NormalizeStoredPathOrDefault(config.SecurityChangePath, defaults.SecurityChangePath)
        };
    }

    private static string NormalizeStoredPathOrDefault(string? rawPath, string fallbackPath)
    {
        if (rawPath is null)
        {
            return fallbackPath;
        }

        return TryValidateNotificationPath(rawPath, out var normalized, out _)
            ? normalized
            : fallbackPath;
    }

    public static bool TryValidateSmtp(
        string? host,
        string? portText,
        string? securityMode,
        string? fromEmail,
        string? fromName,
        string? username,
        string? password,
        string? existingPassword,
        out SmtpConfig? smtp,
        out string? errorMessage)
    {
        smtp = null;

        var trimmedHost = (host ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedHost))
        {
            errorMessage = LocalizationService.T("ValSmtpHostEmpty");
            return false;
        }

        if (!int.TryParse(portText?.Trim(), out var port) || port < 1 || port > 65535)
        {
            errorMessage = LocalizationService.T("ValSmtpPortInvalid");
            return false;
        }

        var normalizedSecurity = (securityMode ?? SmtpConfig.DefaultSecurityMode).Trim().ToLowerInvariant();
        if (!AllowedSecurityModes.Contains(normalizedSecurity))
        {
            normalizedSecurity = SmtpConfig.DefaultSecurityMode;
        }

        var trimmedFromEmail = (fromEmail ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(trimmedFromEmail) ||
            !MailAddress.TryCreate(trimmedFromEmail, out var parsedMail) ||
            !string.Equals(parsedMail.Address, trimmedFromEmail, StringComparison.OrdinalIgnoreCase) ||
            !parsedMail.Host.Contains('.', StringComparison.Ordinal))
        {
            errorMessage = LocalizationService.T("ValSmtpFromInvalid");
            return false;
        }

        var trimmedFromName = string.IsNullOrWhiteSpace(fromName)
            ? SmtpConfig.DefaultFromName
            : fromName.Trim();

        var trimmedUsername = string.IsNullOrWhiteSpace(username)
            ? parsedMail.Address
            : username.Trim();

        var effectivePassword = string.IsNullOrEmpty(password)
            ? (existingPassword ?? string.Empty)
            : password;

        smtp = new SmtpConfig
        {
            Host = trimmedHost,
            Port = port,
            SecurityMode = normalizedSecurity,
            FromEmail = parsedMail.Address,
            FromName = trimmedFromName,
            Username = trimmedUsername,
            Password = effectivePassword
        };
        errorMessage = null;
        return true;
    }

    public static SmtpConfig NormalizeSmtpOrDefault(SmtpConfig? raw)
    {
        if (raw is null || string.IsNullOrWhiteSpace(raw.Host))
        {
            return new SmtpConfig();
        }

        var security = AllowedSecurityModes.Contains(raw.SecurityMode ?? string.Empty)
            ? raw.SecurityMode!.Trim().ToLowerInvariant()
            : SmtpConfig.DefaultSecurityMode;

        return new SmtpConfig
        {
            Host = raw.Host.Trim(),
            Port = raw.Port is >= 1 and <= 65535 ? raw.Port : SmtpConfig.DefaultPort,
            SecurityMode = security,
            FromEmail = (raw.FromEmail ?? string.Empty).Trim(),
            FromName = string.IsNullOrWhiteSpace(raw.FromName) ? SmtpConfig.DefaultFromName : raw.FromName.Trim(),
            Username = (raw.Username ?? string.Empty).Trim(),
            Password = raw.Password ?? string.Empty
        };
    }
}
