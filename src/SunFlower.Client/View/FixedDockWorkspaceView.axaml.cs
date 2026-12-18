// CoffeeLake (C) 2026-*
//
// Code-behind for the fixed XAML-described dock workspace. On load it locates
// the named docks and hands them to the view model for wiring.
//
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using System;
using System.Linq;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Dock.Model.Controls;
using Dock.Model.Core;
using Sunflower.Client.ViewModel;

namespace Sunflower.Client.View;

public partial class FixedDockWorkspaceView : UserControl
{
    private bool _initialized;

    public FixedDockWorkspaceView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (_initialized)
            return;

        if (DataContext is not FixedDockWorkspaceViewModel vm)
            return;
        //
        // var documentsDock = FindDock<IDocumentDock>(Dock.Layout, "Documents");
        // var leftDock = FindDock<IDocumentDock>(Dock.Layout, "LeftTool");
        //
        // if (documentsDock is null || leftDock is null)
        //     return;
        //
        // _initialized = true;
        // vm.Initialize(documentsDock, leftDock);
    }

    private static T? FindDock<T>(IDock? dock, string id) where T : class, IDockable
    {
        if (dock is T match && string.Equals(dock.Id, id, StringComparison.Ordinal))
            return match;

        return dock?.VisibleDockables?
            .OfType<IDock>()
            .Select(child => FindDock<T>(child, id))
            .FirstOrDefault(x => x is not null);
    }
}