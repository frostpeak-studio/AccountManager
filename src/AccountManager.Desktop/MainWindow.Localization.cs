using System.Windows.Controls;
using AccountManager.Contracts;

namespace AccountManager.Desktop;

public partial class MainWindow
{
    private bool _suppressLanguageChange;

    private void InitializeLanguageSelector()
    {
        _suppressLanguageChange = true;
        HomeLanguageComboBox.DisplayMemberPath = nameof(LanguageOption.NativeName);
        HomeLanguageComboBox.SelectedValuePath = nameof(LanguageOption.Code);
        HomeLanguageComboBox.ItemsSource = LocalizationService.SupportedLanguages;
        HomeLanguageComboBox.SelectedValue = LocalizationService.CurrentLanguage;
        _suppressLanguageChange = false;
    }

    private async void OnHomeLanguageSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressLanguageChange || HomeLanguageComboBox.SelectedValue is not string nextLang)
        {
            return;
        }

        var normalized = LocalizationService.NormalizeLanguage(nextLang);
        if (string.Equals(normalized, LocalizationService.CurrentLanguage, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        LocalizationService.CurrentLanguage = normalized;
        var nextConfig = _currentConfig with { Language = normalized };
        await ApplyConfigViaPipeAsync(nextConfig);

        ApplyLocalization();
        _onLanguageApplied?.Invoke();
    }

    private void ApplyLocalization()
    {
        var option = LocalizationService.GetCurrentOption();
        HomeLanguageLabel.Text = option.PickerLabel;

        HomeTab.Header = LocalizationService.T("TabHome");
        HomeAppTitleText.Text = KernelConstants.ProductName;
        HomeAppVersionText.Text = KernelConstants.CurrentAppVersion;
        StyleTab.Header = LocalizationService.T("TabStyle");
        StyleBrandCardTitleText.Text = LocalizationService.T("StyleBrandCardTitle");
        StyleBrandHintText.Text = LocalizationService.T("StyleBrandHint");
        StyleFaviconCardTitleText.Text = LocalizationService.T("StyleFaviconCardTitle");
        StyleFaviconStatusText.Text = LocalizationService.T(_hasCustomFavicon ? "StyleFaviconCustom" : "StyleFaviconDefault");
        StyleFaviconSelectButton.Content = LocalizationService.T("StyleFaviconSelectBtn");
        StyleFaviconResetButton.Content = LocalizationService.T("StyleFaviconResetBtn");
        EmailTab.Header = LocalizationService.T("TabEmail");
        PolicyTab.Header = LocalizationService.T("TabPolicy");
        PolicyTitleText.Text = LocalizationService.T("PolicyTitle");
        PolicySubtitleText.Text = LocalizationService.T("PolicySubtitle");
        PolicyLangLabelText.Text = LocalizationService.T("PolicyLangLabel");
        SavePolicyButton.Content = LocalizationService.T("PolicySaveBtn");
        ResetPolicyButton.Content = LocalizationService.T("PolicyResetBtn");
        OAuthAppsTab.Header = LocalizationService.T("TabOAuth");
        AccountTab.Header = LocalizationService.T("TabAccounts");
        ConfigTab.Header = LocalizationService.T("TabConfig");

        StyleTitleText.Text = LocalizationService.T("StyleTitle");
        StyleSubtitleText.Text = LocalizationService.T("StyleSubtitle");
        StyleGlobalCardTitleText.Text = LocalizationService.T("StyleGlobalCardTitle");
        StyleRadiusLabelText.Text = LocalizationService.T("StyleRadiusLabel");
        StyleAccentLabelText.Text = LocalizationService.T("StyleAccentLabel");
        StyleAccentHoverLabelText.Text = LocalizationService.T("StyleAccentHoverLabel");
        StyleOnAccentLabelText.Text = LocalizationService.T("StyleOnAccentLabel");
        StyleLightCardTitleText.Text = LocalizationService.T("StyleLightCardTitle");
        StyleDarkCardTitleText.Text = LocalizationService.T("StyleDarkCardTitle");

        var bgLabel = LocalizationService.T("StyleBgLabel");
        var textLabel = LocalizationService.T("StyleTextLabel");
        var cardLabel = LocalizationService.T("StyleCardLabel");
        var borderLabel = LocalizationService.T("StyleBorderLabel");
        var dropdownLabel = LocalizationService.T("StyleDropdownLabel");
        var inputLabel = LocalizationService.T("StyleInputLabel");

        StyleLightBgLabelText.Text = bgLabel;
        StyleLightTextLabelText.Text = textLabel;
        StyleLightCardLabelText.Text = cardLabel;
        StyleLightBorderLabelText.Text = borderLabel;
        StyleLightDropdownLabelText.Text = dropdownLabel;
        StyleLightInputLabelText.Text = inputLabel;

        StyleDarkBgLabelText.Text = bgLabel;
        StyleDarkTextLabelText.Text = textLabel;
        StyleDarkCardLabelText.Text = cardLabel;
        StyleDarkBorderLabelText.Text = borderLabel;
        StyleDarkDropdownLabelText.Text = dropdownLabel;
        StyleDarkInputLabelText.Text = inputLabel;

        var swatchTooltip = LocalizationService.T("StyleSwatchTooltip");
        EnsureThemeBindings();
        if (_swatchToTextBox is not null)
        {
            foreach (var swatch in _swatchToTextBox.Keys)
            {
                swatch.ToolTip = swatchTooltip;
            }
        }

        SaveThemeButton.Content = LocalizationService.T("StyleSaveBtn");
        ResetThemeButton.Content = LocalizationService.T("StyleResetBtn");

        SaveEmailThemeButton.Content = LocalizationService.T("SaveBtn");
        ResetEmailThemeButton.Content = LocalizationService.T("StyleResetBtn");
        EmailNotifyCardTitleText.Text = LocalizationService.T("EmailNotifyCardTitle");
        EmailGlobalBaseUrlLabelText.Text = LocalizationService.T("EmailGlobalBaseUrlLabel");
        EmailGlobalBaseUrlHintText.Text = LocalizationService.T("EmailGlobalBaseUrlHint");
        EmailNotifyRegisterCheckBox.Content = LocalizationService.T("EmailNotifyRegister");
        EmailNotifyLoginCheckBox.Content = LocalizationService.T("EmailNotifyLogin");
        EmailNotifyLogoutCheckBox.Content = LocalizationService.T("EmailNotifyLogout");
        EmailNotifyOAuthCheckBox.Content = LocalizationService.T("EmailNotifyOAuth");
        EmailNotifySecurityCheckBox.Content = LocalizationService.T("EmailNotifySecurity");
        var editLabel = LocalizationService.T("CfgEditBtn");
        EmailNotifyRegisterEditBtn.Content = editLabel;
        EmailNotifyLoginEditBtn.Content = editLabel;
        EmailNotifyLogoutEditBtn.Content = editLabel;
        EmailNotifyOAuthEditBtn.Content = editLabel;
        EmailNotifySecurityEditBtn.Content = editLabel;
        RefreshNotificationPathSummaries();
        EmailThemeTitleText.Text = LocalizationService.T("EmailThemeTitle");
        EmailThemeSubtitleText.Text = LocalizationService.T("EmailThemeSubtitle");
        EmailThemeCardTitleText.Text = LocalizationService.T("EmailThemeCardTitle");
        EmailOuterBgLabelText.Text = LocalizationService.T("EmailOuterBgLabel");
        EmailCardBgLabelText.Text = LocalizationService.T("EmailCardBgLabel");
        EmailBorderLabelText.Text = LocalizationService.T("EmailBorderLabel");
        EmailTextLabelText.Text = LocalizationService.T("EmailTextLabel");
        EmailSecondaryTextLabelText.Text = LocalizationService.T("EmailSecondaryTextLabel");
        EmailFooterTextLabelText.Text = LocalizationService.T("EmailFooterTextLabel");
        EmailAccentLabelText.Text = LocalizationService.T("EmailAccentLabel");
        EmailOnAccentLabelText.Text = LocalizationService.T("EmailOnAccentLabel");

        OAuthBannerTitleText.Text = LocalizationService.T("OAuthBannerTitle");
        CopyOAuthEndpointsButton.Content = LocalizationService.T("OAuthCopyEndpointsBtn");
        OAuthAppSearchWatermark.Text = LocalizationService.T("OAuthSearchHint");
        CreateOAuthAppButton.Content = LocalizationService.T("OAuthAddBtn");
        OAuthEditMenuItem.Header = LocalizationService.T("OAuthMenuEdit");
        OAuthMoveUpMenuItem.Header = LocalizationService.T("OAuthMenuMoveUp");
        OAuthMoveDownMenuItem.Header = LocalizationService.T("OAuthMenuMoveDown");
        OAuthCopyIdMenuItem.Header = LocalizationService.T("OAuthMenuCopyId");
        OAuthCopySecretMenuItem.Header = LocalizationService.T("OAuthMenuCopySecret");
        OAuthDeleteMenuItem.Header = LocalizationService.T("OAuthMenuDelete");
        OAuthColName.Header = LocalizationService.T("OAuthColName");
        OAuthColClientId.Header = LocalizationService.T("OAuthColClientId");
        OAuthColSecret.Header = LocalizationService.T("OAuthColSecret");
        OAuthColRedirectUris.Header = LocalizationService.T("OAuthColRedirectUris");
        OAuthColCreatedAt.Header = LocalizationService.T("OAuthColCreatedAt");

        AccountSearchWatermark.Text = LocalizationService.T("AccSearchHint");
        CreateAccountButton.Content = LocalizationService.T("AccCreateBtn");
        AccEditMenuItem.Header = LocalizationService.T("AccMenuEdit");
        AccDeleteMenuItem.Header = LocalizationService.T("AccMenuDelete");
        AccColFullName.Header = LocalizationService.T("AccColFullName");
        AccColUsername.Header = LocalizationService.T("AccColUsername");
        AccColEmail.Header = LocalizationService.T("AccColEmail");
        AccColBirthDate.Header = LocalizationService.T("AccColBirthDate");
        AccColGender.Header = LocalizationService.T("AccColGender");
        AccColCreatedAt.Header = LocalizationService.T("AccColCreatedAt");
        AccColId.Header = LocalizationService.T("AccColId");

        AutoStartCheckBox.Content = LocalizationService.T("CfgAutoStart");
        AutoStartDesktopCheckBox.Content = LocalizationService.T("CfgAutoStartDesktop");
        CfgListenIpLabelText.Text = LocalizationService.T("CfgListenIp");
        CfgListenPortLabelText.Text = LocalizationService.T("CfgListenPort");
        EnableAdminPanelCheckBox.Content = LocalizationService.T("CfgEnableAdminPanel");
        AllowAdminPanelPublicCheckBox.Content = LocalizationService.T("CfgAllowAdminPublic");
        CfgAdminPortLabelText.Text = LocalizationService.T("CfgAdminPort");
        CfgPublicUrlLabelText.Text = LocalizationService.T("CfgPublicUrl");
        CfgPublicUrlHintText.Text = LocalizationService.T("CfgPublicUrlHint");
        CfgSmtpSectionLabelText.Text = LocalizationService.T("CfgSmtpSection");
        EditSmtpButton.Content = LocalizationService.T("CfgEditBtn");
        SaveConfigButton.Content = LocalizationService.T("CfgSaveBtn");

        SmtpSummaryText.Text = _currentConfig.Smtp.SummaryText;
        UpdateOAuthEndpointsBanner();
        _ = RefreshAccountsAsync();
    }
}
