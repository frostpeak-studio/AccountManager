using System.Reflection;
using System.Windows;
using AccountManager.Contracts;
using AccountManager.Desktop.Services;
using Microsoft.Win32;

namespace AccountManager.Desktop;

public partial class App : System.Windows.Application
{
    private readonly AdminPipeClient _pipeClient = new();
    private MainWindow? _mainWindow;
    private TrayIconService? _trayIcon;
    private bool _isExiting;
    private bool _isRestarting;

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        ForceStandardMenuAlignment();
        SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        LocalizationService.CurrentLanguage = AdminPipeClient.ReadLocalPreferredLanguageOrSystem();

        try
        {
            var bootstrap = await _pipeClient.EnsureLocalKernelAsync();
            if (!bootstrap.Success || bootstrap.Status is null)
            {
                System.Windows.MessageBox.Show(
                    bootstrap.ErrorMessage ?? LocalizationService.T("KernelStartTimeoutError"),
                    KernelConstants.ProductDisplayName,
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                Shutdown(1);
                return;
            }

            LocalizationService.CurrentLanguage = LocalizationService.NormalizeLanguage(bootstrap.Status.Config.Language);
            AutoStartService.SyncOnStartup();

            _mainWindow = new MainWindow(
                _pipeClient,
                bootstrap.Status,
                onLanguageApplied: () => _trayIcon?.RefreshLocalization());
            MainWindow = _mainWindow;

            _trayIcon = new TrayIconService(
                KernelConstants.ProductDisplayName,
                onActivateWindow: () => Dispatcher.BeginInvoke(() => _mainWindow?.RestoreFromTray()),
                onRestartKernel: () => Dispatcher.BeginInvoke(RestartKernelAsync),
                onExitWindow: () => Dispatcher.BeginInvoke(CloseDesktopOnly),
                onFullExit: () => Dispatcher.BeginInvoke(FullExitApplicationAsync));

            _mainWindow.Show();
            if (!string.IsNullOrWhiteSpace(bootstrap.Status.StartupWarning))
            {
                System.Windows.MessageBox.Show(
                    bootstrap.Status.StartupWarning,
                    KernelConstants.ProductDisplayName,
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            _trayIcon?.Dispose();
            _trayIcon = null;
            System.Windows.MessageBox.Show(
                LocalizationService.Format("AppStartFailMsg", ex.Message),
                KernelConstants.ProductDisplayName,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
            Shutdown(1);
        }
    }

    private async void RestartKernelAsync()
    {
        if (_isExiting || _isRestarting)
        {
            return;
        }

        _isRestarting = true;
        try
        {
            var result = await _pipeClient.RestartKernelAsync(_mainWindow?.KernelProcessId);
            if (!result.Success || result.Status is null)
            {
                System.Windows.MessageBox.Show(
                    result.ErrorMessage ?? LocalizationService.T("KernelStartTimeoutError"),
                    KernelConstants.ProductDisplayName,
                    MessageBoxButton.OK,
                    MessageBoxImage.Error);
                return;
            }

            LocalizationService.CurrentLanguage = LocalizationService.NormalizeLanguage(result.Status.Config.Language);
            _trayIcon?.RefreshLocalization();
            _mainWindow?.ApplyRestartedKernelStatus(result.Status);

            if (!string.IsNullOrWhiteSpace(result.Status.StartupWarning))
            {
                System.Windows.MessageBox.Show(
                    result.Status.StartupWarning,
                    KernelConstants.ProductDisplayName,
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
        catch (Exception ex)
        {
            System.Windows.MessageBox.Show(
                LocalizationService.Format("KernelConnectionLostError", ex.Message),
                KernelConstants.ProductDisplayName,
                MessageBoxButton.OK,
                MessageBoxImage.Error);
        }
        finally
        {
            _isRestarting = false;
        }
    }

    private void CloseDesktopOnly()
    {
        if (_isExiting)
        {
            return;
        }

        _isExiting = true;
        _trayIcon?.Dispose();
        _trayIcon = null;
        _mainWindow?.ForceClose();
        Shutdown(0);
    }

    private async void FullExitApplicationAsync()
    {
        if (_isExiting)
        {
            return;
        }

        _isExiting = true;
        _trayIcon?.Dispose();
        _trayIcon = null;
        _mainWindow?.Hide();

        try
        {
            await _pipeClient.ShutdownKernelAsync();
        }
        catch
        {

        }

        _mainWindow?.ForceClose();
        Shutdown(0);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        _isExiting = true;
        _trayIcon?.Dispose();
        _trayIcon = null;
        base.OnExit(e);
    }

    private static void OnUserPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.Menu or UserPreferenceCategory.General)
        {
            ForceStandardMenuAlignment();
        }
    }

    private static void ForceStandardMenuAlignment()
    {
        try
        {
            var field = typeof(SystemParameters).GetField("_menuDropAlignment", BindingFlags.NonPublic | BindingFlags.Static);
            if (field is not null)
            {
                field.SetValue(null, false);
            }
        }
        catch
        {

        }
    }
}
