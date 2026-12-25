using System.Windows;
using AccountManager.Contracts;

namespace AccountManager.Desktop;

public partial class EmailRouteDialogWindow : Window
{
    public string EditedPath { get; private set; } = string.Empty;

    public EmailRouteDialogWindow(string notificationTypeName, string? currentPath)
    {
        InitializeComponent();
        Title = LocalizationService.Format("EmailRouteEditTitle", notificationTypeName);
        PathLabel.Text = LocalizationService.T("EmailRoutePathLabel");
        SaveButton.Content = LocalizationService.T("SaveBtn");
        CancelButton.Content = LocalizationService.T("CancelBtn");
        PathTextBox.Text = currentPath ?? string.Empty;

        Loaded += (_, _) =>
        {
            PathTextBox.Focus();
            PathTextBox.CaretIndex = PathTextBox.Text.Length;
        };
    }

    private void OnSaveClick(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;

        if (!ServerConfigValidator.TryValidateNotificationPath(PathTextBox.Text, out var normalized, out var errorMessage))
        {
            ErrorText.Text = errorMessage ?? LocalizationService.T("EmailRouteInvalidMsg");
            ErrorText.Visibility = Visibility.Visible;
            return;
        }

        EditedPath = normalized;
        DialogResult = true;
    }
}
