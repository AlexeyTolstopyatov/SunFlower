// CoffeeLake (C) 2026-*
// 
// The InformationDialogViewModel.cs represents a data context for 
// dialog window full of text. (e.g. kernel messages)
// 
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using Avalonia.Xaml.Interactions.FileSystem;
using CommunityToolkit.Mvvm.Input;
using Sunflower.Client.Model;

namespace Sunflower.Client.ViewModel;

public partial class InformationDialogViewModel(Font font, string title, string message) : DialogViewModel(font)
{
    public string Title => title;
    public string Message => message;

    [RelayCommand]
    private void CloseDialog() => DialogService?.CloseDialog();
}