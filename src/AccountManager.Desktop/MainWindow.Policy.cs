using System.Windows;
using System.Windows.Controls;
using AccountManager.Contracts;

namespace AccountManager.Desktop;

public partial class MainWindow
{
    private Dictionary<string, string> _editingPolicyLanguages =
        new(PolicyDefaults.CreateDefault().Languages, StringComparer.OrdinalIgnoreCase);
    private string _activePolicyLang = "en-US";
    private bool _suppressPolicyLangChange;

    private void InitializePolicyLanguageSelector()
    {
        _suppressPolicyLangChange = true;
        PolicyLangComboBox.DisplayMemberPath = nameof(LanguageOption.NativeName);
        PolicyLangComboBox.SelectedValuePath = nameof(LanguageOption.Code);
        PolicyLangComboBox.ItemsSource = LocalizationService.SupportedLanguages;
        PolicyLangComboBox.SelectedValue = _activePolicyLang;
        _suppressPolicyLangChange = false;
    }

    private async Task RefreshPolicyDocsAsync()
    {
        try
        {
            var resp = await _pipeClient.GetPolicyDocsAsync();
            if (resp.Success && resp.PolicyDocs is not null)
            {
                _editingPolicyLanguages = new Dictionary<string, string>(
                    resp.PolicyDocs.Languages,
                    StringComparer.OrdinalIgnoreCase);
                LoadActivePolicyIntoEditor();
            }
        }
        catch
        {

        }
    }

    private void LoadActivePolicyIntoEditor()
    {
        _editingPolicyLanguages.TryGetValue(_activePolicyLang, out var content);
        PolicyMarkdownTextBox.Text = content ?? string.Empty;
    }

    private void FlushEditorIntoPolicyBuffer()
    {
        _editingPolicyLanguages[_activePolicyLang] = PolicyMarkdownTextBox.Text ?? string.Empty;
    }

    private void OnPolicyLangSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressPolicyLangChange || PolicyLangComboBox.SelectedValue is not string nextLang)
        {
            return;
        }

        FlushEditorIntoPolicyBuffer();
        _activePolicyLang = LocalizationService.NormalizeLanguage(nextLang);
        LoadActivePolicyIntoEditor();
    }

    private async void OnSavePolicyClick(object sender, RoutedEventArgs e)
    {
        FlushEditorIntoPolicyBuffer();
        var candidate = new PolicyDocsDto(
            new Dictionary<string, string>(_editingPolicyLanguages, StringComparer.OrdinalIgnoreCase));

        if (!PolicyDefaults.TryValidateAndNormalize(candidate, out _, out var err))
        {
            ShowPolicyStatus(err ?? LocalizationService.T("PolicyErrEnglishRequired"), isError: true);
            return;
        }

        SavePolicyButton.IsEnabled = false;
        ResetPolicyButton.IsEnabled = false;
        try
        {
            var resp = await _pipeClient.SavePolicyDocsAsync(candidate);
            if (!resp.Success || resp.PolicyDocs is null)
            {
                ShowPolicyStatus(resp.ErrorMessage ?? LocalizationService.T("PolicyErrEnglishRequired"), isError: true);
                return;
            }

            _editingPolicyLanguages = new Dictionary<string, string>(
                resp.PolicyDocs.Languages,
                StringComparer.OrdinalIgnoreCase);
            LoadActivePolicyIntoEditor();
            ShowPolicyStatus(LocalizationService.T("PolicySavedMsg"), isError: false);
        }
        catch (Exception ex)
        {
            ShowPolicyStatus(LocalizationService.Format("KernelConnectionLostError", ex.Message), isError: true);
        }
        finally
        {
            SavePolicyButton.IsEnabled = true;
            ResetPolicyButton.IsEnabled = true;
        }
    }

    private async void OnResetPolicyClick(object sender, RoutedEventArgs e)
    {
        if (!ConfirmResetDefaults())
        {
            return;
        }

        var defaults = PolicyDefaults.CreateDefault();
        SavePolicyButton.IsEnabled = false;
        ResetPolicyButton.IsEnabled = false;
        try
        {
            var resp = await _pipeClient.SavePolicyDocsAsync(defaults);
            if (!resp.Success || resp.PolicyDocs is null)
            {
                ShowPolicyStatus(resp.ErrorMessage ?? LocalizationService.T("CfgApplyFailMsg"), isError: true);
                return;
            }

            _editingPolicyLanguages = new Dictionary<string, string>(
                resp.PolicyDocs.Languages,
                StringComparer.OrdinalIgnoreCase);
            LoadActivePolicyIntoEditor();
            ShowPolicyStatus(LocalizationService.T("PolicyResetMsg"), isError: false);
        }
        catch (Exception ex)
        {
            ShowPolicyStatus(LocalizationService.Format("KernelConnectionLostError", ex.Message), isError: true);
        }
        finally
        {
            SavePolicyButton.IsEnabled = true;
            ResetPolicyButton.IsEnabled = true;
        }
    }

    private void ShowPolicyStatus(string message, bool isError)
    {
        PolicyStatusText.Text = message;
        PolicyStatusText.Foreground = (System.Windows.Media.Brush)FindResource(isError ? "DangerTextBrush" : "SuccessTextBrush");
        PolicyStatusText.Visibility = Visibility.Visible;
    }
}
