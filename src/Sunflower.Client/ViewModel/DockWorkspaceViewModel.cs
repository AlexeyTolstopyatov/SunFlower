//
// CoffeeLake (C) 2026-*
//
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Dock.Model.Controls;
using Dock.Model.Core;
using Dock.Model.Mvvm.Controls;
using Sunflower.Client.Model;
using Sunflower.Client.Service;
using Sunflower.Kernel.Services;
using Sunflower.Client.ViewModel.Dock;

namespace Sunflower.Client.ViewModel;

public partial class DockWorkspaceViewModel : ObservableObject
{
    private const string NoFileSelectedMessage = "NO FILE SELECTED";
    private readonly WorkspaceLayoutFactory _factory = new();
    private readonly PluginService _pluginService;
    private readonly SettingsService _settingsService;
    private readonly WorkspaceService _workspaceService;
    private DialogService _dialogService;
    
    [ObservableProperty] private string _busyText = "Sun is rising for you";
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private IRootDock _layout;
    [ObservableProperty] private Window? _thisWindow;

    public DockWorkspaceViewModel(
        WorkspaceService workspaceService,
        PluginService pluginService,
        PluginAnalysisService analysisService,
        SettingsService settingsService)
    {
        _workspaceService = workspaceService;
        _pluginService = pluginService;
        _settingsService = settingsService;

        _dialogService = new DialogService(_thisWindow!);
        Layout = _factory.CreateLayout();
        _factory.InitLayout(Layout);

        var contentDock = FindDock<DocumentDock>(Layout, WorkspaceLayoutFactory.DocumentsId) ??
                          throw new InvalidOperationException("ContentDock missing from layout");

        var fe = new FlowerExecutable(analysisService);
        Host = new WorkspaceHost(_factory, contentDock, fe, settingsService);
        
        Explorer = new ExplorerDocumentViewModel(
            Host,
            workspaceService.ProjectService,
            _pluginService
        );

        var leftTool = 
            FindDock<DocumentDock>(Layout, WorkspaceLayoutFactory.LeftToolId) ??
            throw new InvalidOperationException("LeftTool missing from layout");
        
        leftTool.VisibleDockables!.Clear();
        
        leftTool.AddDocument(Explorer);
        leftTool.ActiveDockable = Explorer;

        Explorer.OpenSelectedFileCommand.NotifyCanExecuteChanged();
    }

    private IWorkspaceHost Host { get; }
    private ExplorerDocumentViewModel Explorer { get; }

    public void SetDialogService(DialogService d)
    {
        _dialogService = d;
        Explorer.DialogService = d;
    }

    /// <summary>
    ///     Returns the currently active HexDocumentViewModel (if a hex tab is open), otherwise null.
    /// </summary>
    private HexDocumentViewModel? GetActiveHexDocument()
    {
        var contentDock = FindDock<IDocumentDock>(Layout, WorkspaceLayoutFactory.DocumentsId);
        return contentDock?.VisibleDockables?
            .OfType<HexDocumentViewModel>()
            .FirstOrDefault(d => d is { IsActive: true } || contentDock.ActiveDockable == d);
    }

    /// <summary>
    ///     Builds the full command palette: global commands, context-sensitive commands,
    ///     and plugin commands for the selected file.
    /// </summary>
    [RelayCommand]
    private async Task BuildCommandPaletteAsync()
    {
        var items = new List<CommandPaletteItem>();

        var hasProject = _workspaceService.CurrentProject is not null;
        if (hasProject)
        {
            items.Add(new CommandPaletteItem
            {
                Parameter = "Project",
                Name = "Save Project As...",
                Description = "Save the current project",
                Action = PaletteSaveProjectAsync
            });

            items.Add(new CommandPaletteItem
            {
                Parameter = "Project",
                Name = "Import",
                Description = "Import an external file into the current project",
                Action = PaletteImportFileAsync
            });

            items.Add(new CommandPaletteItem
            {
                Parameter = "Project",
                Name = "Attach Source...",
                Description = "Attach an external file as a context source (e.g. a debug database)",
                Action = PaletteAttachSourceAsync
            });

            if (Explorer.SelectedFile is { } selectedFile)
            {
                items.Add(new CommandPaletteItem
                {
                    Parameter = "File",
                    Name = $"Export \"{selectedFile.FileName}\"",
                    Description = "Export the selected file from the project to an external location",
                    Action = async () => await PaletteExportFileAsync(selectedFile)
                });
                items.Add(new CommandPaletteItem
                {
                    Parameter = "File",
                    Name = $"Rename \"{selectedFile.FileName}\"",
                    Description = "Call save dialog and move current file back with new name",
                    Action = PaletteRenameAsync
                });
            }

            items.Add(new CommandPaletteItem
            {
                Parameter = "Project",
                Name = "File Information",
                Description = Explorer.SelectedFile is { } sf
                    ? $"Show details for '{sf.FileName}'"
                    : NoFileSelectedMessage,
                Action = PaletteShowFileInformationAsync
            });
        }

        var hexDoc = GetActiveHexDocument();
        if (hexDoc is not null)
        {
            items.Add(new CommandPaletteItem
            {
                Parameter = "Hex",
                Name = "Jump At",
                Description = "Jump to a specific byte offset in the Hex editor",
                Action = async () => await PaletteJumpAtASync(hexDoc)
            });

            var selectedBytes = hexDoc.GetSelectedBytes();
            if (selectedBytes is { Length: > 0 })
            {
                items.Add(new CommandPaletteItem
                {
                    Parameter = "$Hex",
                    Name = "Save Selection",
                    Description = $"Save [{selectedBytes.Length} selected bytes] as a new project file",
                    Action = async () => await PaletteSaveSelectionAsync(hexDoc, selectedBytes)
                });

                items.Add(new CommandPaletteItem
                {
                    Parameter = "$Hex",
                    Name = "Struct Layout",
                    Description = $"Reinterpret [{selectedBytes.Length} bytes] as a packed struct",
                    Action = async () => await PaletteStructLayoutAsync(hexDoc, selectedBytes)
                });

                items.Add(new CommandPaletteItem
                {
                    Parameter = "$Hex",
                    Name = "Inline Disassemble Selection",
                    Description = $"Disassemble [{selectedBytes.Length} selected bytes]",
                    Action = async () => await PaletteDisassembleSelectionAsync(hexDoc, selectedBytes)
                });

                items.Add(new CommandPaletteItem
                {
                    Parameter = "$Hex",
                    Name = "Convert Byte Selection",
                    Description = $"Convert [{selectedBytes.Length} selected bytes] to text/integers",
                    Action = async () => await PaletteBytesConverterAsync(hexDoc, selectedBytes)
                });
                
                items.Add(new CommandPaletteItem
                {
                    Parameter = "FlowerConvert",
                    Name = "Convert Pointer",
                    Description = "Convert addresses through loaded Sunflower plugins using FlowerConvert method callback",
                    Action = ConvertPointerAsync
                });
                
                items.Add(new CommandPaletteItem
                {
                    Parameter = "$Hex",
                    Name = "Select Fixed",
                    Description = "Set bytes count to capture",
                    Hotkey = "Shift+/",
                    Action = SetByteSelectionCount
                });
            }
        }

        var file = Explorer.SelectedFile;
        if (file is not null)
            items.AddRange(_pluginService.FlowerCollection
                .Select(f => new CommandPaletteItem
                {
                    Parameter = "File",
                    Name = $"{f.Instance.Name}",
                    Description = $"Run {f.Instance.Name} for {file.FileName}",
                    Action = async () =>
                    {
                        await RunFlowerAsync(f, file.FullPath);
                        await Explorer.RefreshAsync();
                    }
                }));

        if (items.Count == 0)
            return;

        var vm = new CommandPaletteDialogViewModel(Font.SomeOrDefault(_settingsService.Current.TextControl), items);
        vm.Prepare();
        await _dialogService.ShowDialogAsync<CommandPaletteDialogViewModel, object?>(vm);
    }

    [RelayCommand]
    private async Task SetByteSelectionCount()
    {
        var result = await _dialogService.ShowInputDialogAsync<string>("Set Slice Length", "How many BYTEs will be captured");
        Console.WriteLine(result);
        await Host.SelectBytesAsync(ulong.Parse(result ?? "0"));
    }

    private async Task RunFlowerAsync(FlowerData flower, string path)
    {
        var context = _workspaceService.BuildContext(path);
        var unresolved = flower.GetUnresolvedParameters(context);

        object[]? values = null;
        
        if (unresolved.Length > 0)
        {
            var known = BuildKnownPaths(path);
            var vm = new PluginInvokeDialogViewModel(
                flower, unresolved, ThisWindow,
                Font.SomeOrDefault(_settingsService.Current.TextControl), known);
            values = await _dialogService.ShowDialogAsync<PluginInvokeDialogViewModel, object[]?>(vm);
            if (values is null)
                return; // cancelled
        }

        IsBusy = true;
        BusyText = $"Sun is rising for {flower.Instance.Name}";
        
        var err = await Host.ExecuteFlowerAsync(flower, path, values);
        if (err is {})
        {
            IsBusy = false;
            await _dialogService.ShowMessageDialogAsync("Flower didn't rise", err);
        }
        IsBusy = false;
    }

    /// <summary>
    ///     Builds a map of already-known workspace paths (the active image and any
    ///     attached sources) used to pre-fill the plugin input dialog.
    /// </summary>
    private Dictionary<string, string> BuildKnownPaths(string imagePath)
    {
        var known = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["image"] = imagePath,
            ["file"] = imagePath,
            ["filepath"] = imagePath,
            ["path"] = imagePath,
            ["input"] = imagePath,
            ["source"] = imagePath,
            ["target"] = imagePath,
            ["binary"] = imagePath,
            ["data"] = imagePath,
            ["buffer"] = imagePath,
        };

        if (_workspaceService.CurrentProject is not {} project) 
            return known;
        
        foreach (var (role, fileName) in project.Sources)
            known[role] = Path.Combine(project.WorkingDirectory, fileName);

        return known;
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