//
// CoffeeLake (C) 2026-*
//
// MainWindowViewModel - root view model for the application shell.
// Manages navigation between "pages" (Recent, Workspace).
// Injects all services that live for the lifetime of the app.
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sunflower.Client.Service;
using TextMateSharp.Grammars;

namespace Sunflower.Client.ViewModel;

public partial class MainWindowViewModel : ObservableObject
{
    /// <summary>
    ///     Caption shown below the loading indicator.
    /// </summary>
    [ObservableProperty] private string _busyText = "Waiting for a sun";

    [ObservableProperty] private ObservableObject? _currentPage;

    /// <summary>
    ///     True while background initialization (plugins, recent files) is running.
    ///     Drives the loading overlay in the application shell.
    /// </summary>
    [ObservableProperty] private bool _isBusy;

    public MainWindowViewModel(PluginService pluginService,
        RecentFilesService recentFilesService,
        WindowService windowService,
        SettingsService settingsService,
        ThemeService themeService)
    {
        PluginService = pluginService;
        RecentFilesService = recentFilesService;
        WindowService = windowService;
        SettingsService = settingsService;
        ThemeService = themeService;

        Version = UiConverters.KernelApiVersion ??
                  throw new NullReferenceException("Kernel API metadata is missing");

        CurrentPage = new RecentFilesViewModel(recentFilesService, this);
    }

    public PluginService PluginService { get; }
    private RecentFilesService RecentFilesService { get; }
    private WindowService WindowService { get; }
    public Version Version { get; init; }
    public SettingsService SettingsService { get; init; }
    public ThemeService ThemeService { get; init; }

    private readonly List<WorkspaceSession> _sessions = [];
    private WorkspaceSession? _activeSession;

    private WorkspaceSession CreateSession()
    {
        var session = new WorkspaceSession(PluginService);
        _sessions.Add(session);
        _activeSession = session;
        return session;
    }

    /// <summary>
    ///     Reference to the main window for dialogs. Set by View.
    /// </summary>
    public Window? MainWindow { get; set; }

    /// <summary>
    ///     Called once after the constructor. Initializes plugins and loads recent files.
    /// </summary>
    public async Task InitializeAsync()
    {
        IsBusy = true;
        try
        {
            await PluginService.ActivateAsync();

            BusyText = "Loading recent files…";
            await RecentFilesService.LoadAsync();

            if (CurrentPage is RecentFilesViewModel recent)
            {
                recent.RefreshList();
                recent.RefreshPluginStatus();
            }
        }
        finally
        {
            IsBusy = false;
        }
    }

    [RelayCommand]
    private void NavigateHome()
    {
        CurrentPage = new RecentFilesViewModel(RecentFilesService, this);
    }

    [RelayCommand]
    private void NavigateDiagnostics()
    {
        CurrentPage = new PluginViewModel(PluginService);
    }

    [RelayCommand]
    private void NavigateSettings()
    {
        CurrentPage = new SettingsViewModel(SettingsService, ThemeService);
    }

    [RelayCommand]
    private void NavigateDockingWorkspace()
    {
        var session = CreateSession();
        CurrentPage = new DockWorkspaceViewModel(
            session.WorkspaceService,
            PluginService,
            session.Analysis,
            SettingsService);
    }

    [RelayCommand]
    private void NavigateFixedWorkspace()
    {
        var session = CreateSession();
        var vm = new FixedDockWorkspaceViewModel(
            session.WorkspaceService,
            PluginService,
            session.Analysis,
            SettingsService);

        WindowService.OpenFixedWorkspaceWindow(vm);
    }

    [RelayCommand]
    private async Task ImportFileAsync()
    {
        if (MainWindow == null)
            return;

        var storage = TopLevel.GetTopLevel(MainWindow)?.StorageProvider;
        if (storage == null)
            return;

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import Binary File",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("All Files")
                {
                    Patterns = ["*.*"]
                },
                new FilePickerFileType("Windows-DOS-OS/2 Modules")
                {
                    Patterns =
                    [
                        "*.exe",
                        "*.dll",
                        "*.sys",
                        "*.bin",
                        "*.rom",
                        "*.com",
                        "*.drv",
                        "*.scr",
                        "*.386",
                        "*.vxd",
                        "*.ocx",
                        "*.vst",
                        "*.lib"
                    ]
                },
                new FilePickerFileType("Project Files")
                {
                    Patterns = ["*.flowerproj"]
                }
            ]
        });

        if (files.Count == 0)
            return;

        var path = files[0].TryGetLocalPath();
        if (!string.IsNullOrEmpty(path)) await OpenFileAsync(path);

        if (CurrentPage is RecentFilesViewModel recent) recent.RefreshList();
    }

    [RelayCommand]
    private async Task RestoreProjectAsync()
    {
        if (MainWindow == null)
            return;

        var storage = TopLevel.GetTopLevel(MainWindow)?.StorageProvider;
        if (storage == null)
            return;

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Open Sunflower Project",
            AllowMultiple = false,
            FileTypeFilter =
            [
                new FilePickerFileType("Sunflower Project")
                {
                    Patterns = ["*.flowerproj"]
                }
            ]
        });

        if (files.Count == 0)
            return;

        var path = files[0].TryGetLocalPath();

        if (!string.IsNullOrEmpty(path))
            await OpenFileAsync(path);
    }

    [RelayCommand]
    private async Task SaveProjectAsync()
    {
        var ws = _activeSession?.WorkspaceService;
        if (ws?.CurrentProject == null)
            return;

        if (ws.IsProject)
            await ws.SaveProjectAsync();
        else
            await SaveProjectAsAsync();
    }

    [RelayCommand]
    private async Task SaveProjectAsAsync()
    {
        var ws = _activeSession?.WorkspaceService;
        if (MainWindow is null || ws?.CurrentProject is null)
            return;

        var storage = TopLevel.GetTopLevel(MainWindow)?.StorageProvider;
        if (storage is null)
            return;

        var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Save Sunflower Project",
            DefaultExtension = ".flowerproj",
            FileTypeChoices =
            [
                new FilePickerFileType("Sunflower Project")
                {
                    Patterns = ["*.flowerproj"]
                }
            ]
        });

        if (file == null)
            return;

        var path = file.TryGetLocalPath();
        if (!string.IsNullOrEmpty(path)) await ws.SaveProjectAsync(path);
    }

    [RelayCommand]
    private void DetachWorkspace()
    {
        if (CurrentPage is not DockWorkspaceViewModel workspaceVm) return;

        WindowService.OpenWorkspaceWindow(workspaceVm);
        NavigateHome();
    }

    [RelayCommand]
    private async Task OpenExternalFile(string path)
    {
        IsBusy = true;
        BusyText = $"Opening {Path.GetFileName(path)}";

        try
        {
            // Clear kernel messages from previous project/file session
            PluginService.ClearKernelMessages();

            var session = CreateSession();
            await session.WorkspaceService.OpenFile(path);

            var fileInfo = session.WorkspaceService.CurrentFileInfo;
            if (fileInfo != null) await RecentFilesService.AddAsync(fileInfo);

            App.ThemeService.SetEditor((ThemeName)SettingsService.Current.TextControlTheme);

            var workspaceVm = new DockWorkspaceViewModel(
                session.WorkspaceService, PluginService, session.Analysis, SettingsService);

            WindowService.OpenWorkspaceWindow(workspaceVm);
        }
        catch (Exception ex)
        {
            await Console.Error.WriteLineAsync($"Failed to open file: {ex}");
        }
        finally
        {
            IsBusy = false;
        }
    }

    /// <summary>
    ///     Public method for opening a file path from other ViewModels.
    /// </summary>
    public async Task OpenFileAsync(string path)
    {
        await OpenExternalFile(path);
    }

    public async Task OnApplicationExitAsync()
    {
        foreach (var session in _sessions)
        {
            // Auto-save already-saved projects on exit; raw temp projects are discarded.
            if (session.WorkspaceService.IsProject
                && session.ProjectService.CurrentProject?.IsDirty == true)
                try
                {
                    await session.WorkspaceService.SaveProjectAsync();
                }
                catch
                {
                    // Ignore save errors on exit
                }

            session.Dispose();
        }
    }
}