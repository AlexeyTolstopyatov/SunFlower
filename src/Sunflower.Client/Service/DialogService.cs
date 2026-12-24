// CoffeeLake (C) 2026-*
// 
// DialogService - manages dialog windows within WorkspaceWindow using FlyoutPresenter
// 
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com
// 

using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Sunflower.Client.Model;
using Sunflower.Client.View;
using Sunflower.Client.ViewModel;

namespace Sunflower.Client.Service;

public class DialogService(Window mainWindow)
{
    private TaskCompletionSource<object?>? _tcs;

    public async Task<TResult?> ShowDialogAsync<TViewModel, TResult>(TViewModel viewModel)
        where TViewModel : class
    {
        _tcs = new TaskCompletionSource<object?>();

        var view = new ViewLocator().Build(viewModel);

        if (view is not {})
            return default;

        view.DataContext = viewModel;
        
        // Inject DialogService into the ViewModel if it has the property
        if (viewModel is DialogViewModel { DialogService: null } dialogVm) dialogVm.DialogService = this;

        var popup = mainWindow.FindControl<Popup>("DialogContainer");
        var dialogLayer = mainWindow.FindControl<Border>("DialogLayer");
        var flyoutPresenter = mainWindow.FindControl<FlyoutPresenter>("DialogPresenter");

        if (popup == null || dialogLayer == null || flyoutPresenter == null)
            return default;

        // Set content to the FlyoutPresenter
        flyoutPresenter.Content = view;

        // Show the dialog
        // the window itself decides whether to animate (see
        // WorkspaceWindow.DialogContainerOpened / DialogContainerClosed).
        dialogLayer.IsVisible = true;
        popup.IsOpen = true;

        var result = await _tcs.Task;
        
        // Clean up
        flyoutPresenter.Content = null;
        dialogLayer.IsVisible = false;
        popup.IsOpen = false;

        // Clear the reference to avoid memory leaks
        if (viewModel is DialogViewModel dialog) dialog.DialogService = null;

        return result is TResult typedResult
            ? typedResult
            : default;
    }

    public async Task ShowMessageDialogAsync(string title, string text)
    {
        var messageVm = new InformationDialogViewModel(Font.SystemFont(), title, text);
        _ = await ShowDialogAsync<InformationDialogViewModel, object?>(messageVm);
    }

    public async Task<T?> ShowInputDialogAsync<T>(string title, string text, string defaultVault = "")
    {
        var inputVm = new InputDialogViewModel(Font.SystemFont(), title, text, defaultVault);
        return await ShowDialogAsync<InputDialogViewModel, T?>(inputVm);
    }

    /// <summary>
    ///     Called by the ViewModel to close the dialog with a result.
    /// </summary>
    public void CloseDialog(object? result = null)
    {
        var popup = mainWindow.FindControl<Popup>("DialogContainer");
        var dialogLayer = mainWindow.FindControl<Border>("DialogLayer");

        if (popup == null || dialogLayer == null)
            return;

        popup.IsOpen = false;
        dialogLayer.IsVisible = false;

        _tcs?.SetResult(result);
    }
}