using System.Drawing;
using AccountManager.Contracts;
using WpfApp = System.Windows.Application;
using WinForms = System.Windows.Forms;

namespace AccountManager.Desktop.Services;

public sealed class TrayIconService : IDisposable
{
    private readonly WinForms.NotifyIcon _notifyIcon;
    private readonly WinForms.ContextMenuStrip _menu;
    private readonly WinForms.ToolStripMenuItem _restartKernelItem;
    private readonly WinForms.ToolStripMenuItem _exitWindowItem;
    private readonly WinForms.ToolStripMenuItem _fullExitItem;
    private readonly Icon? _ownedIcon;
    private bool _disposed;

    public TrayIconService(
        string tooltip,
        Action onActivateWindow,
        Action onRestartKernel,
        Action onExitWindow,
        Action onFullExit)
    {
        _ownedIcon = TryLoadAppIcon();

        _menu = new WinForms.ContextMenuStrip();
        var titleItem = new WinForms.ToolStripMenuItem("AccountManager")
        {
            Enabled = false
        };
        _restartKernelItem = new WinForms.ToolStripMenuItem(LocalizationService.T("TrayRestartKernel"));
        _restartKernelItem.Click += (_, _) => onRestartKernel();

        _exitWindowItem = new WinForms.ToolStripMenuItem(LocalizationService.T("TrayExitWindow"));
        _exitWindowItem.Click += (_, _) => onExitWindow();

        _fullExitItem = new WinForms.ToolStripMenuItem(LocalizationService.T("TrayFullExit"));
        _fullExitItem.Click += (_, _) => onFullExit();

        _menu.Items.Add(titleItem);
        _menu.Items.Add(new WinForms.ToolStripSeparator());
        _menu.Items.Add(_restartKernelItem);
        _menu.Items.Add(_exitWindowItem);
        _menu.Items.Add(_fullExitItem);

        _notifyIcon = new WinForms.NotifyIcon
        {
            Icon = _ownedIcon ?? SystemIcons.Application,
            Text = tooltip,
            ContextMenuStrip = _menu,
            Visible = true
        };

        _notifyIcon.MouseClick += (_, e) =>
        {
            if (e.Button == WinForms.MouseButtons.Left)
            {
                onActivateWindow();
            }
        };

        _notifyIcon.DoubleClick += (_, _) => onActivateWindow();
    }

    public void RefreshLocalization()
    {
        if (_disposed)
        {
            return;
        }

        _restartKernelItem.Text = LocalizationService.T("TrayRestartKernel");
        _exitWindowItem.Text = LocalizationService.T("TrayExitWindow");
        _fullExitItem.Text = LocalizationService.T("TrayFullExit");
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _notifyIcon.Visible = false;
        _notifyIcon.Dispose();
        _menu.Dispose();
        _ownedIcon?.Dispose();
    }

    private static Icon? TryLoadAppIcon()
    {
        try
        {
            var streamInfo = WpfApp.GetResourceStream(new Uri("pack://application:,,,/accountmanager.ico", UriKind.Absolute));
            if (streamInfo?.Stream is not null)
            {
                using (streamInfo.Stream)
                {
                    return new Icon(streamInfo.Stream);
                }
            }
        }
        catch
        {

        }

        var exePath = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(exePath))
        {
            return null;
        }

        try
        {
            return Icon.ExtractAssociatedIcon(exePath);
        }
        catch
        {
            return null;
        }
    }
}
