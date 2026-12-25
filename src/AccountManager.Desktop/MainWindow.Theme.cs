using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using AccountManager.Contracts;
using Border = System.Windows.Controls.Border;
using Brushes = System.Windows.Media.Brushes;
using Color = System.Windows.Media.Color;
using TextBox = System.Windows.Controls.TextBox;

namespace AccountManager.Desktop;

public partial class MainWindow
{
    private bool _themeFormInitialized;
    private bool _emailThemeFormInitialized;
    private bool _hasCustomFavicon;
    private EmailNotificationsConfig _editingNotifications = new();
    private Dictionary<Border, TextBox>? _swatchToTextBox;
    private Dictionary<TextBox, Border>? _textBoxToSwatch;

    private async Task RefreshFaviconStatusAsync()
    {
        try
        {
            var resp = await _pipeClient.GetFaviconAsync();
            if (resp.Success && resp.Favicon is not null)
            {
                ApplyFaviconStatusToUi(resp.Favicon);
            }
        }
        catch
        {

        }
    }

    private void ApplyFaviconStatusToUi(FaviconStatusDto favicon)
    {
        _hasCustomFavicon = favicon.HasCustomFavicon;
        StyleFaviconStatusText.Text = LocalizationService.T(_hasCustomFavicon ? "StyleFaviconCustom" : "StyleFaviconDefault");
        StyleFaviconResetButton.IsEnabled = _hasCustomFavicon;

        if (favicon.HasCustomFavicon && favicon.IconBytes is { Length: > 0 })
        {
            try
            {
                using var ms = new System.IO.MemoryStream(favicon.IconBytes);
                var bitmap = new System.Windows.Media.Imaging.BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;
                bitmap.StreamSource = ms;
                bitmap.EndInit();
                bitmap.Freeze();
                StyleFaviconPreviewImage.Source = bitmap;
                return;
            }
            catch
            {

            }
        }

        StyleFaviconPreviewImage.Source = new System.Windows.Media.Imaging.BitmapImage(
            new Uri("pack://application:,,,/accountmanager.ico", UriKind.Absolute));
    }

    private async void OnSelectFaviconClick(object sender, RoutedEventArgs e)
    {
        var dialog = new Microsoft.Win32.OpenFileDialog
        {
            Filter = "Icon Files (*.ico;*.png)|*.ico;*.png|All Files (*.*)|*.*",
            CheckFileExists = true,
            Multiselect = false
        };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        byte[] iconBytes;
        try
        {
            iconBytes = System.IO.File.ReadAllBytes(dialog.FileName);
        }
        catch (Exception ex)
        {
            ShowStyleStatus(ex.Message, isError: true);
            return;
        }

        var ext = System.IO.Path.GetExtension(dialog.FileName);
        StyleFaviconSelectButton.IsEnabled = false;
        StyleFaviconResetButton.IsEnabled = false;
        try
        {
            var resp = await _pipeClient.SaveFaviconAsync(iconBytes, ext);
            if (!resp.Success || resp.Favicon is null)
            {
                ShowStyleStatus(resp.ErrorMessage ?? LocalizationService.T("StyleFaviconInvalidFormat"), isError: true);
                return;
            }

            ApplyFaviconStatusToUi(resp.Favicon);
            ShowStyleStatus(LocalizationService.T("StyleSavedMsg"), isError: false);
        }
        catch (Exception ex)
        {
            ShowStyleStatus(LocalizationService.Format("KernelConnectionLostError", ex.Message), isError: true);
        }
        finally
        {
            StyleFaviconSelectButton.IsEnabled = true;
            StyleFaviconResetButton.IsEnabled = _hasCustomFavicon;
        }
    }

    private bool ConfirmResetDefaults() =>
        System.Windows.MessageBox.Show(
            this,
            LocalizationService.T("ConfirmResetMessage"),
            LocalizationService.T("ConfirmResetTitle"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning) == MessageBoxResult.Yes;

    private async void OnResetFaviconClick(object sender, RoutedEventArgs e)
    {
        if (!ConfirmResetDefaults())
        {
            return;
        }

        StyleFaviconSelectButton.IsEnabled = false;
        StyleFaviconResetButton.IsEnabled = false;
        try
        {
            var resp = await _pipeClient.SaveFaviconAsync(null, null);
            if (!resp.Success || resp.Favicon is null)
            {
                ShowStyleStatus(resp.ErrorMessage ?? LocalizationService.T("CfgApplyFailMsg"), isError: true);
                return;
            }

            ApplyFaviconStatusToUi(resp.Favicon);
            ShowStyleStatus(LocalizationService.T("StyleResetMsg"), isError: false);
        }
        catch (Exception ex)
        {
            ShowStyleStatus(LocalizationService.Format("KernelConnectionLostError", ex.Message), isError: true);
        }
        finally
        {
            StyleFaviconSelectButton.IsEnabled = true;
            StyleFaviconResetButton.IsEnabled = _hasCustomFavicon;
        }
    }

    private void EnsureThemeBindings()
    {
        if (_swatchToTextBox is not null && _textBoxToSwatch is not null)
        {
            return;
        }

        var pairs = new (Border Swatch, TextBox Input)[]
        {
            (ThemeAccentSwatch, ThemeAccentTextBox),
            (ThemeAccentHoverSwatch, ThemeAccentHoverTextBox),
            (ThemeOnAccentSwatch, ThemeOnAccentTextBox),
            (ThemeLightBgSwatch, ThemeLightBgTextBox),
            (ThemeLightTextSwatch, ThemeLightTextTextBox),
            (ThemeLightCardSwatch, ThemeLightCardTextBox),
            (ThemeLightBorderSwatch, ThemeLightBorderTextBox),
            (ThemeLightDropdownSwatch, ThemeLightDropdownTextBox),
            (ThemeLightInputSwatch, ThemeLightInputTextBox),
            (ThemeDarkBgSwatch, ThemeDarkBgTextBox),
            (ThemeDarkTextSwatch, ThemeDarkTextTextBox),
            (ThemeDarkCardSwatch, ThemeDarkCardTextBox),
            (ThemeDarkBorderSwatch, ThemeDarkBorderTextBox),
            (ThemeDarkDropdownSwatch, ThemeDarkDropdownTextBox),
            (ThemeDarkInputSwatch, ThemeDarkInputTextBox),
            (EmailOuterBgSwatch, EmailOuterBgTextBox),
            (EmailCardBgSwatch, EmailCardBgTextBox),
            (EmailBorderSwatch, EmailBorderTextBox),
            (EmailTextSwatch, EmailTextTextBox),
            (EmailSecondaryTextSwatch, EmailSecondaryTextTextBox),
            (EmailFooterTextSwatch, EmailFooterTextTextBox),
            (EmailAccentSwatch, EmailAccentTextBox),
            (EmailOnAccentSwatch, EmailOnAccentTextBox)
        };

        _swatchToTextBox = pairs.ToDictionary(p => p.Swatch, p => p.Input);
        _textBoxToSwatch = pairs.ToDictionary(p => p.Input, p => p.Swatch);
    }

    private void OnStyleTabLoaded(object sender, RoutedEventArgs e)
    {
        EnsureThemeBindings();
        if (_themeFormInitialized)
        {
            return;
        }

        LoadThemeIntoForm(_currentConfig.Theme, _currentConfig.BrandName);
        _themeFormInitialized = true;
    }

    private void LoadThemeIntoForm(ThemeConfig theme, string? brandName = null)
    {
        ThemeBrandNameTextBox.Text = string.IsNullOrWhiteSpace(brandName)
            ? _currentConfig.BrandName
            : brandName;
        ThemeRadiusTextBox.Text = theme.RadiusPx.ToString(CultureInfo.InvariantCulture);
        ThemeAccentTextBox.Text = theme.Accent;
        ThemeAccentHoverTextBox.Text = theme.AccentHover;
        ThemeOnAccentTextBox.Text = theme.OnAccent;

        ThemeLightBgTextBox.Text = theme.LightBgColor;
        ThemeLightTextTextBox.Text = theme.LightTextColor;
        ThemeLightCardTextBox.Text = theme.LightCardBg;
        ThemeLightBorderTextBox.Text = theme.LightBorderColor;
        ThemeLightDropdownTextBox.Text = theme.LightDropdownBg;
        ThemeLightInputTextBox.Text = theme.LightInputBg;

        ThemeDarkBgTextBox.Text = theme.DarkBgColor;
        ThemeDarkTextTextBox.Text = theme.DarkTextColor;
        ThemeDarkCardTextBox.Text = theme.DarkCardBg;
        ThemeDarkBorderTextBox.Text = theme.DarkBorderColor;
        ThemeDarkDropdownTextBox.Text = theme.DarkDropdownBg;
        ThemeDarkInputTextBox.Text = theme.DarkInputBg;
    }

    private void OnThemeColorTextChanged(object sender, TextChangedEventArgs e)
    {
        EnsureThemeBindings();
        if (sender is not TextBox textBox || _textBoxToSwatch is null || !_textBoxToSwatch.TryGetValue(textBox, out var swatch))
        {
            return;
        }

        swatch.Background = TryParseCssColor(textBox.Text, out var color, out _)
            ? new SolidColorBrush(color)
            : Brushes.Transparent;
    }

    private void OnThemeSwatchClick(object sender, MouseButtonEventArgs e)
    {
        EnsureThemeBindings();
        if (sender is not Border swatch || _swatchToTextBox is null || !_swatchToTextBox.TryGetValue(swatch, out var textBox))
        {
            return;
        }

        var initialColor = Colors.White;
        var trimmed = (textBox.Text ?? string.Empty).Trim();
        var preferHex = trimmed.StartsWith('#');
        byte? existingByteAlpha = null;
        double? existingFloatAlpha = null;
        if (TryParseCssColor(trimmed, out var parsed, out var hasAlpha))
        {
            initialColor = parsed;
            if (hasAlpha)
            {
                existingByteAlpha = parsed.A;
                existingFloatAlpha = Math.Round(parsed.A / 255.0, 3);
            }
        }

        using var dialog = new System.Windows.Forms.ColorDialog
        {
            FullOpen = true,
            Color = System.Drawing.Color.FromArgb(initialColor.R, initialColor.G, initialColor.B)
        };

        if (dialog.ShowDialog() != System.Windows.Forms.DialogResult.OK)
        {
            return;
        }

        var picked = dialog.Color;
        if (existingByteAlpha.HasValue && preferHex)
        {
            textBox.Text = $"#{picked.R:x2}{picked.G:x2}{picked.B:x2}{existingByteAlpha.Value:x2}";
        }
        else if (existingFloatAlpha.HasValue)
        {
            textBox.Text = $"rgba({picked.R}, {picked.G}, {picked.B}, {existingFloatAlpha.Value.ToString("0.###", CultureInfo.InvariantCulture)})";
        }
        else
        {
            textBox.Text = $"#{picked.R:x2}{picked.G:x2}{picked.B:x2}";
        }
    }

    private async void OnResetThemeClick(object sender, RoutedEventArgs e)
    {
        if (!ConfirmResetDefaults())
        {
            return;
        }

        var defaults = new ThemeConfig();
        LoadThemeIntoForm(defaults, ServerConfig.DefaultBrandName);
        await PersistThemeAsync(defaults, ServerConfig.DefaultBrandName, LocalizationService.T("StyleResetMsg"));
    }

    private async void OnSaveThemeClick(object sender, RoutedEventArgs e)
    {
        if (!ServerConfigValidator.TryValidateBrandName(
                ThemeBrandNameTextBox.Text,
                out var validatedBrandName,
                out var brandError))
        {
            ShowStyleStatus(brandError ?? LocalizationService.T("ValBrandNameEmpty"), isError: true);
            return;
        }

        if (!ServerConfigValidator.TryValidateTheme(
                ThemeRadiusTextBox.Text,
                ThemeAccentTextBox.Text,
                ThemeAccentHoverTextBox.Text,
                ThemeOnAccentTextBox.Text,
                ThemeLightBgTextBox.Text,
                ThemeLightTextTextBox.Text,
                ThemeLightCardTextBox.Text,
                ThemeLightBorderTextBox.Text,
                ThemeLightDropdownTextBox.Text,
                ThemeLightInputTextBox.Text,
                ThemeDarkBgTextBox.Text,
                ThemeDarkTextTextBox.Text,
                ThemeDarkCardTextBox.Text,
                ThemeDarkBorderTextBox.Text,
                ThemeDarkDropdownTextBox.Text,
                ThemeDarkInputTextBox.Text,
                out var validatedTheme,
                out var errorMessage) ||
            validatedTheme is null)
        {
            ShowStyleStatus(errorMessage ?? LocalizationService.T("StyleInvalidMsg"), isError: true);
            return;
        }

        LoadThemeIntoForm(validatedTheme, validatedBrandName);
        await PersistThemeAsync(validatedTheme, validatedBrandName, LocalizationService.T("StyleSavedMsg"));
    }

    private async Task PersistThemeAsync(ThemeConfig theme, string brandName, string successMessage)
    {
        SaveThemeButton.IsEnabled = false;
        ResetThemeButton.IsEnabled = false;
        try
        {
            var nextConfig = _currentConfig with
            {
                BrandName = brandName,
                Theme = theme
            };
            var (success, applyError) = await ApplyConfigViaPipeAsync(nextConfig);
            if (!success)
            {
                ShowStyleStatus(applyError ?? LocalizationService.T("StyleSaveFailMsg"), isError: true);
                return;
            }

            ShowStyleStatus(successMessage, isError: false);
        }
        finally
        {
            SaveThemeButton.IsEnabled = true;
            ResetThemeButton.IsEnabled = true;
        }
    }

    private void ShowStyleStatus(string message, bool isError)
    {
        StyleStatusText.Text = message;
        StyleStatusText.Foreground = (System.Windows.Media.Brush)FindResource(isError ? "DangerTextBrush" : "SuccessTextBrush");
        StyleStatusText.Visibility = Visibility.Visible;
    }

    private void OnEmailTabLoaded(object sender, RoutedEventArgs e)
    {
        EnsureThemeBindings();
        if (_emailThemeFormInitialized)
        {
            return;
        }

        LoadEmailThemeIntoForm(_currentConfig.EmailTheme);
        LoadEmailNotificationsIntoForm(_currentConfig.EmailNotifications);
        _emailThemeFormInitialized = true;
    }

    private void LoadEmailNotificationsIntoForm(EmailNotificationsConfig notifications)
    {
        _editingNotifications = ServerConfigValidator.NormalizeEmailNotificationsOrDefault(notifications);
        EmailGlobalBaseUrlTextBox.Text = _editingNotifications.GlobalBaseUrl;
        EmailNotifyRegisterCheckBox.IsChecked = _editingNotifications.RegisterEnabled;
        EmailNotifyLoginCheckBox.IsChecked = _editingNotifications.LoginEnabled;
        EmailNotifyLogoutCheckBox.IsChecked = _editingNotifications.LogoutEnabled;
        EmailNotifyOAuthCheckBox.IsChecked = _editingNotifications.OAuthAuthorizeEnabled;
        EmailNotifySecurityCheckBox.IsChecked = _editingNotifications.SecurityChangeEnabled;
        RefreshNotificationPathSummaries();
    }

    private void RefreshNotificationPathSummaries()
    {
        EmailNotifyRegisterPathText.Text = FormatNotificationPathDisplay(_editingNotifications.RegisterPath);
        EmailNotifyLoginPathText.Text = FormatNotificationPathDisplay(_editingNotifications.LoginPath);
        EmailNotifyLogoutPathText.Text = FormatNotificationPathDisplay(_editingNotifications.LogoutPath);
        EmailNotifyOAuthPathText.Text = FormatNotificationPathDisplay(_editingNotifications.OAuthAuthorizePath);
        EmailNotifySecurityPathText.Text = FormatNotificationPathDisplay(_editingNotifications.SecurityChangePath);
    }

    private static string FormatNotificationPathDisplay(string? path) =>
        string.IsNullOrWhiteSpace(path)
            ? LocalizationService.T("EmailRouteNoneText")
            : LocalizationService.Format("EmailRoutePathFormat", path);

    private EmailNotificationsConfig BuildEmailNotificationsFromForm() => new()
    {
        GlobalBaseUrl = (EmailGlobalBaseUrlTextBox.Text ?? string.Empty).Trim().TrimEnd('/'),
        RegisterEnabled = EmailNotifyRegisterCheckBox.IsChecked == true,
        RegisterPath = _editingNotifications.RegisterPath,
        LoginEnabled = EmailNotifyLoginCheckBox.IsChecked == true,
        LoginPath = _editingNotifications.LoginPath,
        LogoutEnabled = EmailNotifyLogoutCheckBox.IsChecked == true,
        LogoutPath = _editingNotifications.LogoutPath,
        OAuthAuthorizeEnabled = EmailNotifyOAuthCheckBox.IsChecked == true,
        OAuthAuthorizePath = _editingNotifications.OAuthAuthorizePath,
        SecurityChangeEnabled = EmailNotifySecurityCheckBox.IsChecked == true,
        SecurityChangePath = _editingNotifications.SecurityChangePath
    };

    private async void OnEditNotificationPathClick(object sender, RoutedEventArgs e)
    {
        if (sender is not System.Windows.Controls.Button button || button.Tag is not string key)
        {
            return;
        }

        var (typeName, currentPath) = key switch
        {
            "register" => (LocalizationService.T("EmailNotifyRegister"), _editingNotifications.RegisterPath),
            "login" => (LocalizationService.T("EmailNotifyLogin"), _editingNotifications.LoginPath),
            "logout" => (LocalizationService.T("EmailNotifyLogout"), _editingNotifications.LogoutPath),
            "oauth" => (LocalizationService.T("EmailNotifyOAuth"), _editingNotifications.OAuthAuthorizePath),
            "security" => (LocalizationService.T("EmailNotifySecurity"), _editingNotifications.SecurityChangePath),
            _ => (string.Empty, string.Empty)
        };

        if (string.IsNullOrEmpty(typeName))
        {
            return;
        }

        var dialog = new EmailRouteDialogWindow(typeName, currentPath)
        {
            Owner = this
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        _editingNotifications = key switch
        {
            "register" => _editingNotifications with { RegisterPath = dialog.EditedPath },
            "login" => _editingNotifications with { LoginPath = dialog.EditedPath },
            "logout" => _editingNotifications with { LogoutPath = dialog.EditedPath },
            "oauth" => _editingNotifications with { OAuthAuthorizePath = dialog.EditedPath },
            "security" => _editingNotifications with { SecurityChangePath = dialog.EditedPath },
            _ => _editingNotifications
        };
        RefreshNotificationPathSummaries();

        var nextNotifications = BuildEmailNotificationsFromForm();
        if (!ServerConfigValidator.TryValidateNotificationBaseUrl(nextNotifications.GlobalBaseUrl, out var validBase, out var baseErr))
        {
            ShowEmailStatus(baseErr ?? LocalizationService.T("EmailStyleInvalidMsg"), isError: true);
            return;
        }

        nextNotifications = nextNotifications with { GlobalBaseUrl = validBase };
        var nextConfig = _currentConfig with { EmailNotifications = nextNotifications };
        var (success, applyError) = await ApplyConfigViaPipeAsync(nextConfig);
        if (!success)
        {
            ShowEmailStatus(applyError ?? LocalizationService.T("EmailStyleSaveFailMsg"), isError: true);
            return;
        }

        LoadEmailNotificationsIntoForm(_currentConfig.EmailNotifications);
        ShowEmailStatus(LocalizationService.T("EmailStyleSavedMsg"), isError: false);
    }

    private void LoadEmailThemeIntoForm(EmailThemeConfig theme)
    {
        EmailOuterBgTextBox.Text = theme.OuterBgColor;
        EmailCardBgTextBox.Text = theme.CardBgColor;
        EmailBorderTextBox.Text = theme.BorderColor;
        EmailTextTextBox.Text = theme.TextColor;
        EmailSecondaryTextTextBox.Text = theme.SecondaryTextColor;
        EmailFooterTextTextBox.Text = theme.FooterTextColor;
        EmailAccentTextBox.Text = theme.AccentColor;
        EmailOnAccentTextBox.Text = theme.OnAccentColor;
    }

    private async void OnResetEmailThemeClick(object sender, RoutedEventArgs e)
    {
        if (!ConfirmResetDefaults())
        {
            return;
        }

        var defaultColors = new EmailThemeConfig();
        var defaultNotifications = new EmailNotificationsConfig();
        LoadEmailThemeIntoForm(defaultColors);
        LoadEmailNotificationsIntoForm(defaultNotifications);
        await PersistEmailSettingsAsync(defaultColors, defaultNotifications, LocalizationService.T("EmailStyleResetMsg"));
    }

    private async void OnSaveEmailThemeClick(object sender, RoutedEventArgs e)
    {
        var rawNotifications = BuildEmailNotificationsFromForm();
        if (!ServerConfigValidator.TryValidateNotificationBaseUrl(
                rawNotifications.GlobalBaseUrl,
                out var normalizedBaseUrl,
                out var baseError))
        {
            ShowEmailStatus(baseError ?? LocalizationService.T("EmailStyleInvalidMsg"), isError: true);
            return;
        }

        if (!ServerConfigValidator.TryValidateEmailTheme(
                EmailOuterBgTextBox.Text,
                EmailCardBgTextBox.Text,
                EmailBorderTextBox.Text,
                EmailTextTextBox.Text,
                EmailSecondaryTextTextBox.Text,
                EmailFooterTextTextBox.Text,
                EmailAccentTextBox.Text,
                EmailOnAccentTextBox.Text,
                out var validatedTheme,
                out var errorMessage) ||
            validatedTheme is null)
        {
            ShowEmailStatus(errorMessage ?? LocalizationService.T("EmailStyleInvalidMsg"), isError: true);
            return;
        }

        var normalizedNotifications = rawNotifications with { GlobalBaseUrl = normalizedBaseUrl };
        LoadEmailThemeIntoForm(validatedTheme);
        LoadEmailNotificationsIntoForm(normalizedNotifications);
        await PersistEmailSettingsAsync(validatedTheme, normalizedNotifications, LocalizationService.T("EmailStyleSavedMsg"));
    }

    private async Task PersistEmailSettingsAsync(
        EmailThemeConfig emailTheme,
        EmailNotificationsConfig emailNotifications,
        string successMessage)
    {
        SaveEmailThemeButton.IsEnabled = false;
        ResetEmailThemeButton.IsEnabled = false;
        try
        {
            var nextConfig = _currentConfig with
            {
                EmailTheme = emailTheme,
                EmailNotifications = emailNotifications
            };
            var (success, applyError) = await ApplyConfigViaPipeAsync(nextConfig);
            if (!success)
            {
                ShowEmailStatus(applyError ?? LocalizationService.T("EmailStyleSaveFailMsg"), isError: true);
                return;
            }

            LoadEmailNotificationsIntoForm(_currentConfig.EmailNotifications);
            ShowEmailStatus(successMessage, isError: false);
        }
        finally
        {
            SaveEmailThemeButton.IsEnabled = true;
            ResetEmailThemeButton.IsEnabled = true;
        }
    }

    private void ShowEmailStatus(string message, bool isError)
    {
        EmailStatusText.Text = message;
        EmailStatusText.Foreground = (System.Windows.Media.Brush)FindResource(isError ? "DangerTextBrush" : "SuccessTextBrush");
        EmailStatusText.Visibility = Visibility.Visible;
    }

    private static bool TryParseCssColor(string? rawValue, out Color color, out bool hasAlpha)
    {
        color = Colors.Transparent;
        hasAlpha = false;
        if (!ServerConfigValidator.TryNormalizeCssColor(rawValue, out var normalized))
        {
            return false;
        }

        if (normalized.StartsWith('#'))
        {
            var hex = normalized[1..];
            if (hex.Length is 3 or 4)
            {
                byte r = ParseHexNibble(hex[0]);
                byte g = ParseHexNibble(hex[1]);
                byte b = ParseHexNibble(hex[2]);
                byte a = hex.Length == 4 ? ParseHexNibble(hex[3]) : (byte)255;
                hasAlpha = hex.Length == 4;
                color = Color.FromArgb(a, r, g, b);
                return true;
            }

            if (hex.Length is 6 or 8)
            {
                byte r = byte.Parse(hex.AsSpan(0, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                byte g = byte.Parse(hex.AsSpan(2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                byte b = byte.Parse(hex.AsSpan(4, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                byte a = hex.Length == 8 ? byte.Parse(hex.AsSpan(6, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) : (byte)255;
                hasAlpha = hex.Length == 8;
                color = Color.FromArgb(a, r, g, b);
                return true;
            }

            return false;
        }

        var openParen = normalized.IndexOf('(');
        var closeParen = normalized.LastIndexOf(')');
        if (openParen < 0 || closeParen <= openParen)
        {
            return false;
        }

        var parts = normalized[(openParen + 1)..closeParen].Split(',');
        if (parts.Length is not (3 or 4))
        {
            return false;
        }

        byte red = byte.Parse(parts[0].Trim(), CultureInfo.InvariantCulture);
        byte green = byte.Parse(parts[1].Trim(), CultureInfo.InvariantCulture);
        byte blue = byte.Parse(parts[2].Trim(), CultureInfo.InvariantCulture);
        byte alpha = 255;
        if (parts.Length == 4)
        {
            hasAlpha = true;
            var aFloat = double.Parse(parts[3].Trim(), CultureInfo.InvariantCulture);
            alpha = (byte)Math.Clamp((int)Math.Round(aFloat * 255), 0, 255);
        }

        color = Color.FromArgb(alpha, red, green, blue);
        return true;
    }

    private static byte ParseHexNibble(char c)
    {
        var v = byte.Parse(stackalloc char[] { c, c }, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        return v;
    }
}
