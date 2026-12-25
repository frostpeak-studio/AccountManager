using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;
using AccountManager.Contracts;
using AccountManager.Desktop.Services;

namespace AccountManager.Desktop;

public partial class MainWindow : Window
{
    private const string AppTitle = KernelConstants.ProductDisplayName;

    private readonly AdminPipeClient _pipeClient;
    private readonly Action? _onLanguageApplied;
    private readonly DispatcherTimer _syncTimer;
    private ServerConfig _currentConfig;
    private int _kernelProcessId;
    private long _lastAccountsVersion;
    private long _lastOAuthAppsVersion;
    private bool _suppressAutoStartChange;
    private bool _allowClose;
    private bool _isPolling;

    public int KernelProcessId => _kernelProcessId;

    public MainWindow(
        AdminPipeClient pipeClient,
        KernelStatusDto initialStatus,
        Action? onLanguageApplied = null)
    {
        InitializeComponent();
        _pipeClient = pipeClient;
        _onLanguageApplied = onLanguageApplied;
        _kernelProcessId = initialStatus.ProcessId;
        _currentConfig = initialStatus.Config;
        _lastAccountsVersion = initialStatus.AccountsVersion;
        _lastOAuthAppsVersion = initialStatus.OAuthAppsVersion;

        LoadConfigIntoForm();
        LoadThemeIntoForm(_currentConfig.Theme, _currentConfig.BrandName);
        LoadEmailThemeIntoForm(_currentConfig.EmailTheme);
        LoadEmailNotificationsIntoForm(_currentConfig.EmailNotifications);
        InitializeLanguageSelector();
        InitializePolicyLanguageSelector();
        ApplyLocalization();

        _syncTimer = new DispatcherTimer(DispatcherPriority.Background, Dispatcher)
        {
            Interval = TimeSpan.FromMilliseconds(1500)
        };
        _syncTimer.Tick += OnSyncTimerTick;
        _syncTimer.Start();

        Closed += (_, _) => _syncTimer.Stop();

        _ = RefreshAccountsAsync();
        _ = RefreshOAuthAppsAsync();
        _ = RefreshFaviconStatusAsync();
        _ = RefreshPolicyDocsAsync();
        UpdateOAuthEndpointsBanner();
    }

    public void RestoreFromTray()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
    }

    public void ForceClose()
    {
        _allowClose = true;
        _syncTimer.Stop();
        Close();
    }

    public void ApplyRestartedKernelStatus(KernelStatusDto status)
    {
        _kernelProcessId = status.ProcessId;
        _currentConfig = status.Config;
        _lastAccountsVersion = status.AccountsVersion;
        _lastOAuthAppsVersion = status.OAuthAppsVersion;

        LoadConfigIntoForm();
        InitializeLanguageSelector();
        ApplyLocalization();
        LoadThemeIntoForm(_currentConfig.Theme, _currentConfig.BrandName);
        LoadEmailThemeIntoForm(_currentConfig.EmailTheme);
        LoadEmailNotificationsIntoForm(_currentConfig.EmailNotifications);
        _ = RefreshAccountsAsync();
        _ = RefreshOAuthAppsAsync();
        _ = RefreshFaviconStatusAsync();
        _ = RefreshPolicyDocsAsync();
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_allowClose)
        {
            e.Cancel = true;
            Hide();
            return;
        }

        base.OnClosing(e);
    }

    private async void OnSyncTimerTick(object? sender, EventArgs e)
    {
        if (_isPolling || _allowClose)
        {
            return;
        }

        _isPolling = true;
        try
        {
            var resp = await _pipeClient.GetVersionsAsync();
            if (!resp.Success || resp.Versions is null)
            {
                return;
            }

            if (resp.Versions.AccountsVersion != _lastAccountsVersion)
            {
                _lastAccountsVersion = resp.Versions.AccountsVersion;
                await RefreshAccountsAsync();
            }

            if (resp.Versions.OAuthAppsVersion != _lastOAuthAppsVersion)
            {
                _lastOAuthAppsVersion = resp.Versions.OAuthAppsVersion;
                await RefreshOAuthAppsAsync();
            }
        }
        catch
        {

        }
        finally
        {
            _isPolling = false;
        }
    }

    private async Task<(bool Success, string? ErrorMessage)> ApplyConfigViaPipeAsync(ServerConfig nextConfig)
    {
        try
        {
            var resp = await _pipeClient.SaveConfigAsync(nextConfig);
            if (!resp.Success)
            {
                return (false, resp.ErrorMessage ?? LocalizationService.T("CfgApplyFailMsg"));
            }

            if (resp.Status is not null)
            {
                _kernelProcessId = resp.Status.ProcessId;
                _currentConfig = resp.Status.Config;
                _lastAccountsVersion = resp.Status.AccountsVersion;
                _lastOAuthAppsVersion = resp.Status.OAuthAppsVersion;
            }
            else
            {
                _currentConfig = nextConfig;
            }

            return (true, null);
        }
        catch (Exception ex)
        {
            return (false, LocalizationService.Format("KernelConnectionLostError", ex.Message));
        }
    }

    private void OnTabSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!ReferenceEquals(e.OriginalSource, MainTabControl))
        {
            return;
        }

        if (Equals(MainTabControl.SelectedItem, AccountTab))
        {
            _ = RefreshAccountsAsync();
        }
        else if (Equals(MainTabControl.SelectedItem, OAuthAppsTab))
        {
            _ = RefreshOAuthAppsAsync();
            UpdateOAuthEndpointsBanner();
        }
        else if (Equals(MainTabControl.SelectedItem, ConfigTab))
        {
            LoadConfigIntoForm();
        }
        else if (Equals(MainTabControl.SelectedItem, EmailTab))
        {
            SmtpSummaryText.Text = _currentConfig.Smtp.SummaryText;
        }
        else if (Equals(MainTabControl.SelectedItem, StyleTab))
        {
            _ = RefreshFaviconStatusAsync();
        }
        else if (Equals(MainTabControl.SelectedItem, PolicyTab))
        {
            _ = RefreshPolicyDocsAsync();
        }
    }

    private void LoadConfigIntoForm()
    {
        _suppressAutoStartChange = true;
        var autoStartEnabled = AutoStartService.IsEnabled();
        AutoStartCheckBox.IsChecked = autoStartEnabled;
        AutoStartDesktopCheckBox.IsChecked = _currentConfig.AutoStartDesktop;
        AutoStartDesktopCheckBox.IsEnabled = autoStartEnabled;
        _suppressAutoStartChange = false;

        ListenIpTextBox.Text = _currentConfig.ListenIp;
        ListenPortTextBox.Text = _currentConfig.ListenPort.ToString();
        EnableAdminPanelCheckBox.IsChecked = _currentConfig.EnableAdminPanel;
        AllowAdminPanelPublicCheckBox.IsChecked = _currentConfig.AllowAdminPanelPublicAccess;
        AdminPanelPortTextBox.Text = _currentConfig.AdminPanelPort.ToString();
        UpdateAdminPanelControlsEnabled();
        PublicBaseUrlTextBox.Text = _currentConfig.PublicBaseUrl;
        SmtpSummaryText.Text = _currentConfig.Smtp.SummaryText;
        ConfigStatusText.Visibility = Visibility.Collapsed;
        ConfigStatusText.Text = string.Empty;
    }

    private void OnEnableAdminPanelChanged(object sender, RoutedEventArgs e)
    {
        UpdateAdminPanelControlsEnabled();
    }

    private void UpdateAdminPanelControlsEnabled()
    {
        var enabled = EnableAdminPanelCheckBox.IsChecked == true;
        AllowAdminPanelPublicCheckBox.IsEnabled = enabled;
    }

    private async void OnEditSmtpClick(object sender, RoutedEventArgs e)
    {
        var dialog = new SmtpConfigDialogWindow(_currentConfig.Smtp, _pipeClient)
        {
            Owner = this
        };

        if (dialog.ShowDialog() != true || dialog.SavedSmtp is null)
        {
            return;
        }

        var nextConfig = _currentConfig with { Smtp = dialog.SavedSmtp };
        var (success, applyError) = await ApplyConfigViaPipeAsync(nextConfig);
        if (!success)
        {
            ShowEmailStatus(applyError ?? LocalizationService.T("CfgSmtpSaveFailMsg"), isError: true);
            return;
        }

        SmtpSummaryText.Text = _currentConfig.Smtp.SummaryText;
        ShowEmailStatus(LocalizationService.T("CfgSmtpSavedMsg"), isError: false);
    }

    private void OnAutoStartChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressAutoStartChange)
        {
            return;
        }

        var enabled = AutoStartCheckBox.IsChecked == true;
        var (success, errorMessage) = AutoStartService.SetEnabled(enabled);
        if (!success)
        {
            _suppressAutoStartChange = true;
            AutoStartCheckBox.IsChecked = !enabled;
            AutoStartDesktopCheckBox.IsEnabled = !enabled;
            _suppressAutoStartChange = false;
            ShowConfigStatus(errorMessage ?? LocalizationService.T("CfgAutoStartFailMsg"), isError: true);
            return;
        }

        AutoStartDesktopCheckBox.IsEnabled = enabled;
        ShowConfigStatus(LocalizationService.T(enabled ? "CfgAutoStartOnMsg" : "CfgAutoStartOffMsg"), isError: false);
    }

    private async void OnAutoStartDesktopChanged(object sender, RoutedEventArgs e)
    {
        if (_suppressAutoStartChange)
        {
            return;
        }

        var launchDesktop = AutoStartDesktopCheckBox.IsChecked == true;
        var nextConfig = _currentConfig with { AutoStartDesktop = launchDesktop };
        var (success, applyError) = await ApplyConfigViaPipeAsync(nextConfig);
        if (!success)
        {
            _suppressAutoStartChange = true;
            AutoStartDesktopCheckBox.IsChecked = !launchDesktop;
            _suppressAutoStartChange = false;
            ShowConfigStatus(applyError ?? LocalizationService.T("CfgApplyFailMsg"), isError: true);
        }
    }

    private async void OnSaveConfigClick(object sender, RoutedEventArgs e)
    {
        if (!ServerConfigValidator.TryValidate(
                ListenIpTextBox.Text,
                ListenPortTextBox.Text,
                _currentConfig.Smtp,
                out var validated,
                out var errorMessage,
                PublicBaseUrlTextBox.Text,
                _currentConfig.Theme,
                _currentConfig.Language,
                AutoStartDesktopCheckBox.IsChecked == true,
                _currentConfig.EmailTheme,
                _currentConfig.EmailNotifications,
                _currentConfig.BrandName,
                EnableAdminPanelCheckBox.IsChecked == true,
                AllowAdminPanelPublicCheckBox.IsChecked == true,
                AdminPanelPortTextBox.Text) ||
            validated is null)
        {
            ShowConfigStatus(errorMessage ?? LocalizationService.T("CfgInvalidMsg"), isError: true);
            return;
        }

        SaveConfigButton.IsEnabled = false;
        try
        {
            var (success, applyError) = await ApplyConfigViaPipeAsync(validated);
            if (!success)
            {
                ShowConfigStatus(applyError ?? LocalizationService.T("CfgApplyFailMsg"), isError: true);
                return;
            }

            ListenIpTextBox.Text = _currentConfig.ListenIp;
            ListenPortTextBox.Text = _currentConfig.ListenPort.ToString();
            EnableAdminPanelCheckBox.IsChecked = _currentConfig.EnableAdminPanel;
            AllowAdminPanelPublicCheckBox.IsChecked = _currentConfig.AllowAdminPanelPublicAccess;
            AdminPanelPortTextBox.Text = _currentConfig.AdminPanelPort.ToString();
            UpdateAdminPanelControlsEnabled();
            PublicBaseUrlTextBox.Text = _currentConfig.PublicBaseUrl;
            UpdateOAuthEndpointsBanner();
            ShowConfigStatus(LocalizationService.Format("CfgSavedMsg", _currentConfig.ListenUrl), isError: false);
        }
        finally
        {
            SaveConfigButton.IsEnabled = true;
        }
    }

    private void ShowConfigStatus(string message, bool isError)
    {
        ConfigStatusText.Text = message;
        ConfigStatusText.Foreground = (System.Windows.Media.Brush)FindResource(isError ? "DangerTextBrush" : "SuccessTextBrush");
        ConfigStatusText.Visibility = Visibility.Visible;
    }

    private void OnAccountSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        _ = RefreshAccountsAsync();
    }

    private async void OnCreateAccountClick(object sender, RoutedEventArgs e)
    {
        var dialog = new CreateAccountDialogWindow(_pipeClient)
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true)
        {
            await RefreshAccountsAsync();
        }
    }

    private void OnDataGridPreviewMouseRightButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (sender is not System.Windows.Controls.DataGrid grid)
        {
            return;
        }

        var row = FindParent<DataGridRow>(e.OriginalSource as DependencyObject);
        if (row is not null)
        {
            row.IsSelected = true;
            grid.SelectedItem = row.Item;
        }
    }

    private void OnAccountsContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (AccountsGrid.SelectedItem is not UserViewDto user)
        {
            e.Handled = true;
            return;
        }

        AccDeleteMenuItem.IsEnabled = !user.IsAdmin;
    }

    private async void OnEditAccountClick(object sender, RoutedEventArgs e)
    {
        if (AccountsGrid.SelectedItem is not UserViewDto user)
        {
            return;
        }

        var dialog = new EditAccountDialogWindow(_pipeClient, user)
        {
            Owner = this
        };

        if (dialog.ShowDialog() == true)
        {
            await RefreshAccountsAsync();
        }
    }

    private async void OnDeleteAccountClick(object sender, RoutedEventArgs e)
    {
        if (AccountsGrid.SelectedItem is not UserViewDto user)
        {
            return;
        }

        var confirm = System.Windows.MessageBox.Show(
            LocalizationService.Format("AccDeleteConfirm", user.PrimaryAccount),
            AppTitle,
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        AdminPipeResponse response;
        try
        {
            response = await _pipeClient.DeleteUserAsync(user.Id);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                LocalizationService.Format("AccDeleteFail", ex.Message),
                AppTitle,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        if (!response.Success)
        {
            System.Windows.MessageBox.Show(
                LocalizationService.CurrentLanguage == "zh-CN"
                    ? (response.ErrorMessage ?? LocalizationService.T("AccDeleteFailDefault"))
                    : LocalizationService.T("AccDeleteFailDefault"),
                AppTitle,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        if (response.Versions is not null)
        {
            _lastAccountsVersion = response.Versions.AccountsVersion;
        }

        await RefreshAccountsAsync();
    }

    private async Task RefreshAccountsAsync()
    {
        try
        {
            var selectedId = (AccountsGrid.SelectedItem as UserViewDto)?.Id;
            var response = await _pipeClient.ListUsersAsync(AccountSearchBox.Text);
            if (!response.Success || response.Users is null)
            {
                return;
            }

            AccountsGrid.ItemsSource = response.Users;
            if (!string.IsNullOrEmpty(selectedId))
            {
                AccountsGrid.SelectedItem = response.Users.FirstOrDefault(x => x.Id == selectedId);
            }
        }
        catch
        {

        }
    }

    private void UpdateOAuthEndpointsBanner()
    {
        OAuthEndpointsTextBox.Text = LocalizationService.T("OAuthEndpointsSummary");
    }

    private void OnCopyOAuthEndpointsClick(object sender, RoutedEventArgs e)
    {
        const string text =
            "Discovery: /.well-known/openid-configuration\n" +
            "JWKS: /.well-known/jwks.json\n" +
            "Authorize: /oauth/authorize\n" +
            "Token: /api/v1/oauth/token\n" +
            "UserInfo: /api/v1/oauth/userinfo\n" +
            "Revoke: /api/v1/oauth/revoke";
        System.Windows.Clipboard.SetText(text);
    }

    private void OnOAuthAppSearchTextChanged(object sender, TextChangedEventArgs e)
    {
        _ = RefreshOAuthAppsAsync();
    }

    private async void OnCreateOAuthAppClick(object sender, RoutedEventArgs e)
    {
        var dialog = new OAuthAppDialogWindow(_pipeClient)
        {
            Owner = this
        };
        if (dialog.ShowDialog() == true)
        {
            await RefreshOAuthAppsAsync();
        }
    }

    private void OnOAuthAppsGridDoubleClick(object sender, MouseButtonEventArgs e)
    {
        if (OAuthAppsGrid.SelectedItem is OAuthAppViewDto)
        {
            OnEditOAuthAppClick(sender, e);
        }
    }

    private void OnOAuthAppsContextMenuOpening(object sender, ContextMenuEventArgs e)
    {
        if (OAuthAppsGrid.SelectedItem is not OAuthAppViewDto app)
        {
            e.Handled = true;
            return;
        }

        OAuthDeleteMenuItem.IsEnabled = !app.IsSystem;

        var isSearching = !string.IsNullOrWhiteSpace(OAuthAppSearchBox.Text);
        if (app.IsSystem || isSearching || OAuthAppsGrid.ItemsSource is not IList<OAuthAppViewDto> items)
        {
            OAuthMoveUpMenuItem.IsEnabled = false;
            OAuthMoveDownMenuItem.IsEnabled = false;
            return;
        }

        var regularItems = items.Where(x => !x.IsSystem).ToList();
        var idx = regularItems.FindIndex(x => string.Equals(x.Id, app.Id, StringComparison.Ordinal));
        OAuthMoveUpMenuItem.IsEnabled = idx > 0;
        OAuthMoveDownMenuItem.IsEnabled = idx >= 0 && idx < regularItems.Count - 1;
    }

    private async void OnMoveOAuthAppUpClick(object sender, RoutedEventArgs e) =>
        await MoveSelectedOAuthAppAsync(moveUp: true);

    private async void OnMoveOAuthAppDownClick(object sender, RoutedEventArgs e) =>
        await MoveSelectedOAuthAppAsync(moveUp: false);

    private async Task MoveSelectedOAuthAppAsync(bool moveUp)
    {
        if (OAuthAppsGrid.SelectedItem is not OAuthAppViewDto app || app.IsSystem)
        {
            return;
        }

        try
        {
            var response = await _pipeClient.MoveOAuthAppAsync(app.Id, moveUp);
            if (!response.Success)
            {
                return;
            }

            if (response.Versions is not null)
            {
                _lastOAuthAppsVersion = response.Versions.OAuthAppsVersion;
            }

            await RefreshOAuthAppsAsync();
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                LocalizationService.Format("KernelConnectionLostError", ex.Message),
                AppTitle,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
    }

    private async void OnEditOAuthAppClick(object sender, RoutedEventArgs e)
    {
        if (OAuthAppsGrid.SelectedItem is not OAuthAppViewDto app)
        {
            return;
        }

        var dialog = new OAuthAppDialogWindow(_pipeClient, app)
        {
            Owner = this
        };
        if (dialog.ShowDialog() == true)
        {
            await RefreshOAuthAppsAsync();
        }
    }

    private void OnCopyOAuthClientIdClick(object sender, RoutedEventArgs e)
    {
        if (OAuthAppsGrid.SelectedItem is OAuthAppViewDto app)
        {
            System.Windows.Clipboard.SetText(app.ClientId);
        }
    }

    private void OnCopyOAuthClientSecretClick(object sender, RoutedEventArgs e)
    {
        if (OAuthAppsGrid.SelectedItem is not OAuthAppViewDto app)
        {
            return;
        }

        if (string.IsNullOrWhiteSpace(app.ClientSecret))
        {
            System.Windows.MessageBox.Show(LocalizationService.T("OAuthNoSecretMsg"), AppTitle, MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        System.Windows.Clipboard.SetText(app.ClientSecret);
    }

    private async void OnDeleteOAuthAppClick(object sender, RoutedEventArgs e)
    {
        if (OAuthAppsGrid.SelectedItem is not OAuthAppViewDto app)
        {
            return;
        }

        var confirm = System.Windows.MessageBox.Show(
            LocalizationService.Format("OAuthDeleteConfirm", app.DisplayName),
            AppTitle,
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);
        if (confirm != MessageBoxResult.Yes)
        {
            return;
        }

        AdminPipeResponse response;
        try
        {
            response = await _pipeClient.DeleteOAuthAppAsync(app.Id);
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                LocalizationService.Format("KernelConnectionLostError", ex.Message),
                AppTitle,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            return;
        }

        if (!response.Success)
        {
            var msg = LocalizationService.CurrentLanguage == "zh-CN"
                ? (response.ErrorMessage ?? LocalizationService.T("OAuthDeleteFail"))
                : LocalizationService.T("OAuthDeleteFail");
            System.Windows.MessageBox.Show(msg, AppTitle, MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        if (response.Versions is not null)
        {
            _lastOAuthAppsVersion = response.Versions.OAuthAppsVersion;
        }

        await RefreshOAuthAppsAsync();
    }

    private async Task RefreshOAuthAppsAsync()
    {
        try
        {
            var selectedId = (OAuthAppsGrid.SelectedItem as OAuthAppViewDto)?.Id;
            var response = await _pipeClient.ListOAuthAppsAsync(OAuthAppSearchBox.Text);
            if (!response.Success || response.OAuthApps is null)
            {
                return;
            }

            OAuthAppsGrid.ItemsSource = response.OAuthApps;
            if (!string.IsNullOrEmpty(selectedId))
            {
                OAuthAppsGrid.SelectedItem = response.OAuthApps.FirstOrDefault(x => x.Id == selectedId);
            }
        }
        catch
        {

        }
    }

    private static T? FindParent<T>(DependencyObject? child) where T : DependencyObject
    {
        while (child is not null)
        {
            if (child is T match)
            {
                return match;
            }

            child = VisualTreeHelper.GetParent(child);
        }

        return null;
    }
}
