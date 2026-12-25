using System.Windows;
using AccountManager.Contracts;
using AccountManager.Desktop.Services;

namespace AccountManager.Desktop;

public partial class CreateAccountDialogWindow : Window
{
    private readonly AdminPipeClient _pipeClient;

    public UserViewDto? CreatedUser { get; private set; }

    public CreateAccountDialogWindow(AdminPipeClient pipeClient)
    {
        InitializeComponent();
        _pipeClient = pipeClient;
        Title = LocalizationService.T("CreateAccTitle");
        FirstNameLabel.Text = LocalizationService.T("FirstNameLabel");
        MiddleNameLabel.Text = LocalizationService.T("MiddleNameOptLabel");
        LastNameLabel.Text = LocalizationService.T("LastNameOptLabel");
        BirthDateLabel.Text = LocalizationService.T("BirthDateOptLabel");
        GenderLabel.Text = LocalizationService.T("GenderOptLabel");
        GenderUnsetItem.Content = LocalizationService.T("GenderUnset");
        GenderMaleItem.Content = LocalizationService.T("GenderMale");
        GenderFemaleItem.Content = LocalizationService.T("GenderFemale");
        GenderOtherItem.Content = LocalizationService.T("GenderOther");
        GenderPreferNotItem.Content = LocalizationService.T("GenderPreferNot");
        UsernameLabel.Text = LocalizationService.T("UsernameLabel");
        EmailLabel.Text = LocalizationService.T("EmailLabel");
        PasswordLabel.Text = LocalizationService.T("CreateAccPasswordLabel");
        CreateButton.Content = LocalizationService.T("CreateBtn");
        CancelButton.Content = LocalizationService.T("CancelBtn");
    }

    private async void OnCreateClick(object sender, RoutedEventArgs e)
    {
        ErrorText.Visibility = Visibility.Collapsed;
        CreateButton.IsEnabled = false;
        CancelButton.IsEnabled = false;

        try
        {
            var gender = GenderComboBox.SelectedValue as string;
            var response = await _pipeClient.CreateUserAsync(new CreateUserCommand(
                UsernameTextBox.Text,
                EmailTextBox.Text,
                PasswordBox.Password,
                FirstNameTextBox.Text,
                MiddleNameTextBox.Text,
                LastNameTextBox.Text,
                BirthDateTextBox.Text,
                string.IsNullOrWhiteSpace(gender) ? null : gender));

            if (!response.Success || response.User is null)
            {
                ErrorText.Text = LocalizationService.CurrentLanguage == "zh-CN"
                    ? (response.ErrorMessage ?? LocalizationService.T("CreateAccFail"))
                    : LocalizationService.T("CreateAccFail");
                ErrorText.Visibility = Visibility.Visible;
                return;
            }

            CreatedUser = response.User;
            DialogResult = true;
        }
        catch (Exception ex)
        {
            ErrorText.Text = LocalizationService.Format("KernelConnectionLostError", ex.Message);
            ErrorText.Visibility = Visibility.Visible;
        }
        finally
        {
            CreateButton.IsEnabled = true;
            CancelButton.IsEnabled = true;
        }
    }
}
