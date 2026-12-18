// CoffeeLake (C) 2026-*
//
// FixedDockWorkspaceViewModel - a workspace whose dock layout is described strictly
// in XAML (FixedDockWorkspaceView) instead of being built by WorkspaceLayoutFactory.
//
// Layout: [DocumentDock left] | [DocumentDock center] | [ToolDock right]
//
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using CommunityToolkit.Mvvm.ComponentModel;
using Dock.Model.Controls;
using Dock.Model.Mvvm;
using Sunflower.Client.Model;
using Sunflower.Client.Service;
using Sunflower.Client.ViewModel.Dock;

namespace Sunflower.Client.ViewModel;

public partial class FixedDockWorkspaceViewModel : ObservableObject
{
    private readonly WorkspaceService? _workspaceService;
    private readonly PluginService? _pluginService;
    private readonly PluginAnalysisService? _analysisService;
    private readonly SettingsService? _settingsService;

    [ObservableProperty] private string _busyText = "Sun is rising for you";
    [ObservableProperty] private bool _isBusy;

    public FixedDockWorkspaceViewModel(
        WorkspaceService workspaceService,
        PluginService pluginService,
        PluginAnalysisService analysisService,
        SettingsService settingsService)
    {
        _workspaceService = workspaceService;
        _pluginService = pluginService;
        _analysisService = analysisService;
        _settingsService = settingsService;
    }

    /// <summary>Injected by the hosting window so dialogs can be shown.</summary>
    public DialogService? DialogService { get; set; }

    /// <summary>The Project Explorer shown in the left DocumentDock.</summary>
    public ExplorerDocumentViewModel? Explorer { get; private set; }

    /// <summary>
    ///     Called once by the view after the XAML layout is available. Wires the
    ///     document host into the center dock and the explorer into the left dock.
    /// </summary>
    public void Initialize(IDocumentDock documentsDock, IDocumentDock leftDock)
    {
        // A plain Dock.Model factory provides CreateDocument() and the dockable
        // lifecycle events; it does NOT build the layout (that lives in XAML).
        var host = new WorkspaceHost(
            new Factory(),
            documentsDock,
            new FlowerExecutable(_analysisService),
            _settingsService);

        var explorer = new ExplorerDocumentViewModel(host, _workspaceService.ProjectService, _pluginService)
        {
            DialogService = DialogService
        };

        Explorer = explorer;
        leftDock.AddDocument(explorer);
    }
}