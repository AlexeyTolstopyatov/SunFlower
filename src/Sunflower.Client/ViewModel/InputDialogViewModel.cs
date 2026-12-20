// CoffeeLake (C) 2026-*
//
// InputDialogViewModel - a minimal single-line text input dialog.
//
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sunflower.Client.Model;

namespace Sunflower.Client.ViewModel;

public partial class InputDialogViewModel : DialogViewModel
{
    [ObservableProperty] private string _title = "Enter value";
    [ObservableProperty] private string _prompt = string.Empty;
    [ObservableProperty] private string _input = string.Empty;
    [ObservableProperty] private string _errorMessage = string.Empty;

    public InputDialogViewModel(Font font, string title, string prompt, string initialValue = "") : base(font)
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