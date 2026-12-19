// CoffeeLake (C) 2026-*
//
// FixedWorkspaceWindow - hosts the fixed XAML-described dock workspace and its
// modal dialog presenter.
//
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using System;
using Avalonia.Controls;
using Sunflower.Client.Service;
using Sunflower.Client.ViewModel;

namespace Sunflower.Client.View;

public partial class FixedWorkspaceWindow : Window
{
    public FixedWorkspaceWindow()
    {
        InitializeComponent();
        DialogService = new DialogService(this);
    }

    public DialogService DialogService { get; }

    private void DialogContainerOpened(object? sender, EventArgs e) => DialogLayer.IsVisible = true;

    private void DialogContainerClosed(object? sender, EventArgs e) => DialogLayer.IsVisible = false;

    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        // The session (workspace services) is owned by MainWindowViewModel and
        // disposed on application exit, so nothing to tear down here.
    }
}