using System.Windows;
using AccountManager.Contracts;
using AccountManager.Desktop.Services;

namespace AccountManager.Desktop;

public partial class OAuthAppDialogWindow : Window
{
    private readonly AdminPipeClient _pipeClient;
    private readonly OAuthAppViewDto? _existingApp;

    public OAuthAppDialogWindow(AdminPipeClient pipeClient, OAuthAppViewDto? existingApp = null)
    {
        InitializeComponent();
        _pipeClient = pipeClient;
        _existingApp = existingApp;

        DisplayNameLabel.Text = LocalizationService.T("OAuthDlgDisplayNameLabel");
        IconUrlLabel.Text = LocalizationService.T("OAuthDlgIconUrlLabel");
        ClientIdLabel.Text = LocalizationService.T("OAuthDlgClientIdLabel");
        CopyClientIdButton.Content = LocalizationService.T("OAuthDlgCopyBtn");
        ClientSecretLabel.Text = LocalizationService.T("OAuthDlgClientSecretLabel");
        RegenerateSecretButton.Content = LocalizationService.T("OAuthDlgRegenerateBtn");
        CopySecretButton.Content = LocalizationService.T("OAuthDlgCopyBtn");
        RedirectUrisLabel.Text = LocalizationService.T("OAuthDlgRedirectUrisLabel");
        CancelButton.Content = LocalizationService.T("CancelBtn");

        if (_existingApp is null)
        {
            Title = LocalizationService.T("OAuthDlgAddTitle");
            SaveButton.Content = LocalizationService.T("OAuthDlgAddBtn");
            ClientIdTextBox.Text = OAuthCredentialHelper.GenerateOAuthClientId();
            ClientSecretTextBox.Text = OAuthCredentialHelper.GenerateOAuthClientSecret();
        }
        else
        {
            Title = LocalizationService.T("OAuthDlgEditTitle");
            SaveButton.Content = LocalizationService.T("SaveBtn");
            DisplayNameTextBox.Text = _existingApp.DisplayName;
            IconUrlTextBox.Text = _existingApp.IconUrl ?? string.Empty;
            ClientIdTextBox.Text = _existingApp.ClientId;
            if (_existingApp.IsSystem)
            {
                ClientIdTextBox.IsReadOnly = true;
            }
            ClientSecretTextBox.Text = _existingApp.ClientSecret ?? string.Empty;
            RedirectUrisTextBox.Text = string.Join(Environment.NewLine, _existingApp.RedirectUriList);
        }

        Loaded += (_, _) => DisplayNameTextBox.Focus();
    }

    private void OnRegenerateSecretClick(object sender, RoutedEventArgs e)
    {
        ClientSecretTextBox.Text = OAuthCredentialHelper.GenerateOAuthClientSecret();
    }

    private void OnCopyClientIdClick(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(ClientIdTextBox.Text))
        {
            System.Windows.Clipboard.SetText(ClientIdTextBox.Text.Trim());
        }
    }

    private void OnCopySecretClick(object sender, RoutedEventArgs e)
    {
        if (!string.IsNullOrWhiteSpace(ClientSecretTextBox.Text))
        {
            System.Windows.Clipboard.SetText(ClientSecretTextBox.Text.Trim());
        }
    }

    private async void OnSaveClick(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;
        SaveButton.IsEnabled = false;
        CancelButton.IsEnabled = false;

        try
        {
            var command = new UpsertOAuthAppCommand(
                _existingApp?.Id,
                DisplayNameTextBox.Text,
                IconUrlTextBox.Text,
                ClientIdTextBox.Text,
                ClientSecretTextBox.Text,
                RedirectUrisTextBox.Text);

            var response = _existingApp is null
                ? await _pipeClient.CreateOAuthAppAsync(command)
                : await _pipeClient.UpdateOAuthAppAsync(command);

            if (!response.Success)
            {
                ShowError(LocalizationService.CurrentLanguage == "zh-CN"
                    ? (response.ErrorMessage ?? LocalizationService.T("OAuthDlgSaveFail"))
                    : LocalizationService.T("OAuthDlgSaveFail"));
                return;
            }

            DialogResult = true;
        }
        catch (Exception ex)
        {
            ShowError(LocalizationService.Format("SaveFailEx", ex.Message));
        }
        finally
        {
            SaveButton.IsEnabled = true;
            CancelButton.IsEnabled = true;
        }
    }

    private void ShowError(string message)
    {
        ErrorText.Text = message;
        ErrorText.Visibility = Visibility.Visible;
    }
}
