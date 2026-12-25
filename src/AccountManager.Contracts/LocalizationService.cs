using System.Globalization;

namespace AccountManager.Contracts;

public sealed record LanguageOption(string Code, string NativeName, string PickerLabel);

public static partial class LocalizationService
{
    public const string DefaultLanguage = "en-US";

    public static readonly IReadOnlyList<LanguageOption> SupportedLanguages =
    [
        new("en-US", "English", "Language"),
        new("es-ES", "Español", "Idioma/Language"),
        new("de-DE", "Deutsch", "Sprache/Language"),
        new("fr-FR", "Français", "Langue/Language"),
        new("ru-RU", "Русский", "Язык/Language"),
        new("zh-CN", "简体中文", "语言/Language"),
        new("zh-TW", "繁體中文", "語言/Language"),
        new("ja-JP", "日本語", "言語/Language"),
        new("ko-KR", "한국어", "언어/Language")
    ];

    private static string _currentLanguage = ResolveSystemLanguage();

    public static string CurrentLanguage
    {
        get => _currentLanguage;
        set => _currentLanguage = NormalizeLanguage(value);
    }

    public static LanguageOption GetCurrentOption() =>
        SupportedLanguages.FirstOrDefault(x => string.Equals(x.Code, _currentLanguage, StringComparison.OrdinalIgnoreCase))
        ?? SupportedLanguages[0];

    public static string ResolveSystemLanguage()
    {
        try
        {
            var uiCulture = CultureInfo.CurrentUICulture;
            var name = uiCulture.Name;
            if (!string.IsNullOrWhiteSpace(name) && TryMapLanguage(name, out var mapped))
            {
                return mapped;
            }

            if (!string.IsNullOrWhiteSpace(uiCulture.Parent.Name) && TryMapLanguage(uiCulture.Parent.Name, out mapped))
            {
                return mapped;
            }
        }
        catch
        {

        }

        return DefaultLanguage;
    }

    public static string NormalizeLanguage(string? rawLanguage) =>
        TryMapLanguage(rawLanguage, out var mapped) ? mapped : DefaultLanguage;

    public static bool TryMapLanguage(string? rawLanguage, out string canonicalCode)
    {
        canonicalCode = DefaultLanguage;
        var trimmed = (rawLanguage ?? string.Empty).Trim().Replace('_', '-');
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            return false;
        }

        var lower = trimmed.ToLowerInvariant();
        if (lower.StartsWith("zh-tw", StringComparison.Ordinal) ||
            lower.StartsWith("zh-hk", StringComparison.Ordinal) ||
            lower.StartsWith("zh-mo", StringComparison.Ordinal) ||
            lower.StartsWith("zh-hant", StringComparison.Ordinal))
        {
            canonicalCode = "zh-TW";
            return true;
        }

        if (lower == "zh" ||
            lower.StartsWith("zh-cn", StringComparison.Ordinal) ||
            lower.StartsWith("zh-sg", StringComparison.Ordinal) ||
            lower.StartsWith("zh-hans", StringComparison.Ordinal) ||
            lower.StartsWith("zh-", StringComparison.Ordinal))
        {
            canonicalCode = "zh-CN";
            return true;
        }

        if (lower == "es" || lower.StartsWith("es-", StringComparison.Ordinal))
        {
            canonicalCode = "es-ES";
            return true;
        }

        if (lower == "de" || lower.StartsWith("de-", StringComparison.Ordinal))
        {
            canonicalCode = "de-DE";
            return true;
        }

        if (lower == "fr" || lower.StartsWith("fr-", StringComparison.Ordinal))
        {
            canonicalCode = "fr-FR";
            return true;
        }

        if (lower == "ru" || lower.StartsWith("ru-", StringComparison.Ordinal))
        {
            canonicalCode = "ru-RU";
            return true;
        }

        if (lower == "ja" || lower.StartsWith("ja-", StringComparison.Ordinal))
        {
            canonicalCode = "ja-JP";
            return true;
        }

        if (lower == "ko" || lower.StartsWith("ko-", StringComparison.Ordinal))
        {
            canonicalCode = "ko-KR";
            return true;
        }

        if (lower == "en" || lower.StartsWith("en-", StringComparison.Ordinal))
        {
            canonicalCode = "en-US";
            return true;
        }

        return false;
    }

    public static string T(string key) => T(_currentLanguage, key);

    public static string T(string languageCode, string key)
    {
        var normalized = NormalizeLanguage(languageCode);
        if (DesktopStrings.TryGetValue(normalized, out var map) && map.TryGetValue(key, out var text))
        {
            return text;
        }

        if (DesktopStrings.TryGetValue(DefaultLanguage, out var fallbackMap) && fallbackMap.TryGetValue(key, out var fallback))
        {
            return fallback;
        }

        return key;
    }

    public static string Format(string key, params object?[] args) =>
        string.Format(CultureInfo.InvariantCulture, T(key), args);

    public static string Format(string languageCode, string key, params object?[] args) =>
        string.Format(CultureInfo.InvariantCulture, T(languageCode, key), args);

    public static string FormatGender(string? genderCode) => genderCode switch
    {
        "male" => T("GenderMale"),
        "female" => T("GenderFemale"),
        "other" => T("GenderOther"),
        "prefer_not_to_say" => T("GenderPreferNot"),
        _ => "-"
    };

    public static string FormatError(string? errorCode, string? fallbackMessage, string defaultKey)
    {
        if (!string.IsNullOrWhiteSpace(errorCode) &&
            DesktopStrings.TryGetValue(_currentLanguage, out var map) &&
            map.TryGetValue($"ApiErr_{errorCode}", out var translated))
        {
            return translated;
        }

        if (_currentLanguage == "zh-CN" && !string.IsNullOrWhiteSpace(fallbackMessage))
        {
            return fallbackMessage;
        }

        if (!string.IsNullOrWhiteSpace(errorCode) &&
            DesktopStrings.TryGetValue(DefaultLanguage, out var enMap) &&
            enMap.TryGetValue($"ApiErr_{errorCode}", out var enTranslated))
        {
            return enTranslated;
        }

        return !string.IsNullOrWhiteSpace(fallbackMessage) && _currentLanguage == "zh-CN"
            ? fallbackMessage
            : T(defaultKey);
    }
}
