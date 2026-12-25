using System.Net.Mail;
using System.Windows;
using AccountManager.Contracts;
using AccountManager.Desktop.Services;

namespace AccountManager.Desktop;

public partial class SmtpConfigDialogWindow : Window
{
    private readonly SmtpConfig _initialSmtp;
    private readonly AdminPipeClient _pipeClient;

    public SmtpConfig? SavedSmtp { get; private set; }

    public SmtpConfigDialogWindow(SmtpConfig initialSmtp, AdminPipeClient pipeClient)
    {
        InitializeComponent();
        _initialSmtp = initialSmtp;
        _pipeClient = pipeClient;

        Title = LocalizationService.T("SmtpDialogTitle");
        HostLabel.Text = LocalizationService.T("SmtpHostLabel");
        PortLabel.Text = LocalizationService.T("SmtpPortLabel");
        SecurityModeLabel.Text = LocalizationService.T("SmtpSecurityLabel");
        SecAutoItem.Content = LocalizationService.T("SmtpSecAuto");
        SecSslItem.Content = LocalizationService.T("SmtpSecSsl");
        SecStartTlsItem.Content = LocalizationService.T("SmtpSecStartTls");
        SecNoneItem.Content = LocalizationService.T("SmtpSecNone");
        FromEmailLabel.Text = LocalizationService.T("SmtpFromEmailLabel");
        FromNameLabel.Text = LocalizationService.T("SmtpFromNameLabel");
        UsernameLabel.Text = LocalizationService.T("SmtpUsernameLabel");
        TestRecipientLabel.Text = LocalizationService.T("SmtpTestRecipientLabel");
        SendTestButton.Content = LocalizationService.T("SmtpSendTestBtn");
        SaveButton.Content = LocalizationService.T("SaveBtn");
        CancelButton.Content = LocalizationService.T("CancelBtn");

        HostTextBox.Text = initialSmtp.Host;
        PortTextBox.Text = initialSmtp.Port.ToString();
        SecurityModeComboBox.SelectedValue = string.IsNullOrWhiteSpace(initialSmtp.SecurityMode)
            ? SmtpConfig.DefaultSecurityMode
            : initialSmtp.SecurityMode;
        if (SecurityModeComboBox.SelectedItem is null)
        {
            SecurityModeComboBox.SelectedIndex = 0;
        }

        FromEmailTextBox.Text = initialSmtp.FromEmail;
        FromNameTextBox.Text = string.IsNullOrWhiteSpace(initialSmtp.FromName)
            ? SmtpConfig.DefaultFromName
            : initialSmtp.FromName;
        UsernameTextBox.Text = initialSmtp.Username;
        PasswordLabel.Text = string.IsNullOrEmpty(initialSmtp.Password)
            ? LocalizationService.T("SmtpPasswordEmptyLabel")
            : LocalizationService.T("SmtpPasswordSavedLabel");
    }

    private bool TryBuildValidatedSmtp(out SmtpConfig? smtp, out string? errorMessage) =>
        ServerConfigValidator.TryValidateSmtp(
            HostTextBox.Text,
            PortTextBox.Text,
            SecurityModeComboBox.SelectedValue as string,
            FromEmailTextBox.Text,
            FromNameTextBox.Text,
            UsernameTextBox.Text,
            PasswordBox.Password,
            _initialSmtp.Password,
            out smtp,
            out errorMessage);

    private async void OnSendTestClick(object sender, RoutedEventArgs e)
    {
        if (!TryBuildValidatedSmtp(out var smtp, out var errorMessage) || smtp is null)
        {
            ShowStatus(errorMessage ?? LocalizationService.T("SmtpInvalidConfigMsg"), isError: true);
            return;
        }

        var recipient = TestRecipientTextBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(recipient) ||
            !MailAddress.TryCreate(recipient, out var parsed) ||
            !string.Equals(parsed.Address, recipient, StringComparison.OrdinalIgnoreCase))
        {
            ShowStatus(LocalizationService.T("SmtpInvalidTestEmailMsg"), isError: true);
            return;
        }

        SendTestButton.IsEnabled = false;
        SaveButton.IsEnabled = false;
        ShowStatus(LocalizationService.T("SmtpSendingTestMsg"), isError: false);
        try
        {
            var resp = await _pipeClient.SendTestEmailAsync(smtp, parsed.Address);
            if (!resp.Success)
            {
                ShowStatus(LocalizationService.Format("SmtpTestFailMsg", resp.ErrorMessage ?? "Unknown error"), isError: true);
                return;
            }

            ShowStatus(LocalizationService.Format("SmtpTestSentMsg", parsed.Address), isError: false);
        }
        catch (Exception ex)
        {
            ShowStatus(LocalizationService.Format("SmtpTestFailMsg", ex.Message), isError: true);
        }
        finally
        {
            SendTestButton.IsEnabled = true;
            SaveButton.IsEnabled = true;
        }
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        if (!TryBuildValidatedSmtp(out var smtp, out var errorMessage) || smtp is null)
        {
            ShowStatus(errorMessage ?? LocalizationService.T("SmtpInvalidConfigMsg"), isError: true);
            return;
        }

        SavedSmtp = smtp;
        DialogResult = true;
    }

    private void ShowStatus(string message, bool isError)
    {
        StatusText.Text = message;
        StatusText.Foreground = (System.Windows.Media.Brush)FindResource(isError ? "DangerTextBrush" : "SuccessTextBrush");
        StatusText.Visibility = Visibility.Visible;
    }
}
