// CoffeeLake (C) 2026-*
//
// TextPromptDialogViewModel - a minimal single-line text input dialog.
//
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Sunflower.Client.ViewModel;

public partial class TextPromptDialogViewModel : DialogViewModel
{
    [ObservableProperty] private string _title = "Enter value";

    [ObservableProperty] private string _prompt = string.Empty;

    [ObservableProperty] private string _input = string.Empty;

    [ObservableProperty] private string _errorMessage = string.Empty;

    public TextPromptDialogViewModel(string title, string prompt, string initialValue = "")
    {
        Title = title;
        Prompt = prompt;
        Input = initialValue;
    }

    [RelayCommand]
    private void Accept()
    {
        if (string.IsNullOrWhiteSpace(Input))
        {
            ErrorMessage = "Value cannot be empty.";
            return;
        }

        DialogService?.CloseDialog(Input.Trim());
    }

    [RelayCommand]
    private void Cancel()
    {
        DialogService?.CloseDialog();
    }
}