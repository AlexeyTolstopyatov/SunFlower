// CoffeeLake (C) 2026-*
// 
// YesNoDialogViewModel - confirmation dialog with Yes/No buttons
// 
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com
// 

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sunflower.Client.Model;

namespace Sunflower.Client.ViewModel;

public partial class YesNoDialogViewModel : DialogViewModel
{
    [ObservableProperty] private string _cancelButtonText = "No";
    [ObservableProperty] private string _confirmButtonText = "Yes";
    [ObservableProperty] private string _message = "Are you sure?";
    [ObservableProperty] private string _title = "Confirmation";

    public YesNoDialogViewModel(Font font, string title, string text) : base(font)
    {
        Title = title;
        Message = text;
        ConfirmButtonText = "Yes";
        CancelButtonText = "No";
    }

    [RelayCommand]
    private void Confirm()
    {
        DialogService?.CloseDialog(true);
    }

    [RelayCommand]
    private void Cancel()
    {
        DialogService?.CloseDialog(false);
    }
}