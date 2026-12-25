using System.Windows;
using AccountManager.Contracts;
using AccountManager.Desktop.Services;

namespace AccountManager.Desktop;

public partial class EditAccountDialogWindow : Window
{
    private readonly AdminPipeClient _pipeClient;
    private readonly UserViewDto _user;

    public UserViewDto? UpdatedUser { get; private set; }

    public EditAccountDialogWindow(AdminPipeClient pipeClient, UserViewDto user)
    {
        InitializeComponent();
        _pipeClient = pipeClient;
        _user = user;
        Title = LocalizationService.T("EditAccTitle");
        IdLabel.Text = LocalizationService.T("AccIdLabel");
        IsAdminCheckBox.Content = LocalizationService.T("EditAccIsAdminLabel");
        FirstNameLabel.Text = LocalizationService.T("FirstNameLabel");
        MiddleNameLabel.Text = LocalizationService.T("MiddleNameLabel");
        LastNameLabel.Text = LocalizationService.T("LastNameLabel");
        BirthDateLabel.Text = LocalizationService.T("BirthDateLabel");
        GenderLabel.Text = LocalizationService.T("GenderLabel");
        GenderUnsetItem.Content = LocalizationService.T("GenderUnset");
        GenderMaleItem.Content = LocalizationService.T("GenderMale");
        GenderFemaleItem.Content = LocalizationService.T("GenderFemale");
        GenderOtherItem.Content = LocalizationService.T("GenderOther");
        GenderPreferNotItem.Content = LocalizationService.T("GenderPreferNot");
        UsernameLabel.Text = LocalizationService.T("UsernameLabel");
        EmailLabel.Text = LocalizationService.T("EmailLabel");
        NewPasswordLabel.Text = LocalizationService.T("EditAccPasswordLabel");
        SaveButton.Content = LocalizationService.T("SaveBtn");
        CancelButton.Content = LocalizationService.T("CancelBtn");

        IdTextBox.Text = user.Id;
        IsAdminCheckBox.IsChecked = user.IsAdmin;
        FirstNameTextBox.Text = user.FirstName ?? string.Empty;
        MiddleNameTextBox.Text = user.MiddleName ?? string.Empty;
        LastNameTextBox.Text = user.LastName ?? string.Empty;
        BirthDateTextBox.Text = user.BirthDate ?? string.Empty;
        GenderComboBox.SelectedValue = user.Gender ?? string.Empty;
        EmailTextBox.Text = user.Email ?? string.Empty;
        UsernameTextBox.Text = user.Username ?? string.Empty;
    }

    private async void OnSaveClick(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;
        SaveButton.IsEnabled = false;
        CancelButton.IsEnabled = false;

        try
        {
            var gender = GenderComboBox.SelectedValue as string;
            var response = await _pipeClient.UpdateUserAsync(new UpdateUserCommand(
                _user.Id,
                EmailTextBox.Text,
                UsernameTextBox.Text,
                NewPasswordBox.Password,
                FirstNameTextBox.Text,
                MiddleNameTextBox.Text,
                LastNameTextBox.Text,
                BirthDateTextBox.Text,
                string.IsNullOrWhiteSpace(gender) ? null : gender,
                IsAdminCheckBox.IsChecked == true));

            if (!response.Success || response.User is null)
            {
                ErrorText.Text = LocalizationService.CurrentLanguage == "zh-CN"
                    ? (response.ErrorMessage ?? LocalizationService.T("SaveFail"))
                    : LocalizationService.T("SaveFail");
                ErrorText.Visibility = Visibility.Visible;
                return;
            }

            UpdatedUser = response.User;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            ErrorText.Text = LocalizationService.Format("KernelConnectionLostError", ex.Message);
            ErrorText.Visibility = Visibility.Visible;
        }
        finally
        {
            SaveButton.IsEnabled = true;
            CancelButton.IsEnabled = true;
        }
    }
}
