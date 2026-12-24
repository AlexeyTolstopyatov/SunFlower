// CoffeeLake (C) 2026-*
//
// Native menu commands — mirror the command palette actions as bindable
// RelayCommands so the WorkspaceWindow native menu and hotkeys can invoke them.
//
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.Input;
using Dock.Model.Controls;
using Microsoft.VisualBasic;
using Sunflower.Client.Model;
using Sunflower.Client.ViewModel.Dock;
using Sunflower.Kernel.Services;

namespace Sunflower.Client.ViewModel;

public partial class DockWorkspaceViewModel
{
    /// <summary>Available plugins, used to populate the "Flowers" native submenu.</summary>
    public IReadOnlyList<FlowerData> Flowers => _pluginService.FlowerCollection;

    // [Workspace] menu command bindings

    [RelayCommand]
    private async Task SaveProjectAsync() => await PaletteSaveProjectAsync();

    [RelayCommand]
    private async Task SaveProjectAsAsync() => await SaveProjectWithDialogAsync();

    /// <summary>
    ///     Saves the active editor tab (hex/text/markdown) back to its file.
    ///     Falls back to saving the project when no file tab is active.
    /// </summary>
    [RelayCommand]
    private async Task SaveActiveDocumentAsync()
    {
        var doc = GetActiveFileDocument();
        if (doc is not null)
        {
            try
            {
                await doc.SaveAsync();
            }
            catch (Exception e)
            {
                await _dialogService.ShowMessageDialogAsync($"Unable to save {doc.Title}", e.Message);
            }

            _workspaceService.ProjectService.MarkDirty();
            return;
        }

        await PaletteSaveProjectAsync();
    }

    [RelayCommand]
    private async Task ImportFileAsync() => await PaletteImportFileAsync();

    [RelayCommand]
    private async Task AttachSourceAsync() => await PaletteAttachSourceAsync();

    [RelayCommand]
    private async Task OpenWorkingDirectory()
    {
        var dir = _workspaceService.CurrentProject?.WorkingDirectory;
        if (string.IsNullOrEmpty(dir))
            return;

        try
        {
            Process.Start(new ProcessStartInfo { FileName = dir, UseShellExecute = true });
        }
        catch (Exception ex)
        {
            #if DEBUG
            await _dialogService.ShowMessageDialogAsync("Menu Fail", ex.ToString());
            _ = Console.Error.WriteLineAsync($"[Menu] open working directory failed: {ex}");
            #else
            await _dialogService.ShowMessageDialogAsync("Menu Fail", ex.Message);

            #endif
        }
    }

    // [File] menu command bindings

    [RelayCommand]
    private async Task ExportSelectedFileAsync()
    {
        if (Explorer.SelectedFile is not { } file)
            return;

        await PaletteExportFileAsync(file);
    }

    [RelayCommand]
    private async Task RenameSelectedFileAsync() => await PaletteRenameAsync();

    [RelayCommand]
    private async Task ShowFileInformationAsync() => await PaletteShowFileInformationAsync();

    // ---- Element (Hex) ----

    [RelayCommand]
    private async Task ConvertPointerAsync()
    {
        var converters = _pluginService.FlowerCollection
            .SelectMany(f => f.Converters.Select(c => new ConverterEntry(f.Instance.Name, c)))
            .ToList();

        if (converters.Count == 0)
        {
            await _dialogService.ShowMessageDialogAsync("Invalid Request", "Sunflower can't find any converter callback.");
            return;
        }

        var vm = new ConvertPointerDialogViewModel(
            converters, ThisWindow, Font.SomeOrDefault(_settingsService.Current.TextControl));
        await _dialogService.ShowDialogAsync<ConvertPointerDialogViewModel, object?>(vm);
    }

    [RelayCommand]
    private async Task JumpAtAsync()
    {
        if (GetActiveHexDocument() is not { } hex)
            return;

        await PaletteJumpAtASync(hex);
    }

    [RelayCommand]
    private async Task SaveSelectionAsync()
    {
        if (GetActiveHexSelection() is not { } s)
            return;

        await PaletteSaveSelectionAsync(s.Hex, s.Bytes);
    }

    [RelayCommand]
    private async Task StructLayoutAsync()
    {
        if (GetActiveHexSelection() is not { } s)
            return;

        await PaletteStructLayoutAsync(s.Hex, s.Bytes);
    }

    [RelayCommand]
    private async Task DisassembleSelectionAsync()
    {
        if (GetActiveHexSelection() is not { } s)
            return;

        await PaletteDisassembleSelectionAsync(s.Hex, s.Bytes);
    }

    [RelayCommand]
    private async Task BytesConverterAsync()
    {
        if (GetActiveHexSelection() is not { } s)
            return;

        await PaletteBytesConverterAsync(s.Hex, s.Bytes);
    }

    // connected plugins/extensions

    [RelayCommand]
    private async Task ExecuteFlowerAsync(FlowerData? flower)
    {
        if (flower is null || Explorer.SelectedFile is null)
            return;

        await RunFlowerAsync(flower, Explorer.SelectedFile.FullPath);
        await Explorer.RefreshAsync();
    }

    // [Element] menu and other hands

    private (HexDocumentViewModel Hex, byte[] Bytes)? GetActiveHexSelection()
    {
        var hex = GetActiveHexDocument();
        if (hex is null)
            return null;

        var bytes = hex.GetSelectedBytes();
        if (bytes is null || bytes.Length == 0)
            return null;

        return (hex, bytes);
    }

    private FileDocument? GetActiveFileDocument()
    {
        var contentDock = FindDock<IDocumentDock>(Layout, WorkspaceLayoutFactory.DocumentsId);
        return contentDock?.VisibleDockables?
            .OfType<FileDocument>()
            .FirstOrDefault(d => d is { IsActive: true } || contentDock.ActiveDockable == d);
    }

    private async Task SaveProjectWithDialogAsync()
    {
        if (_workspaceService.CurrentProject is null || ThisWindow is null)
            return;

        var storage = TopLevel.GetTopLevel(ThisWindow)?.StorageProvider;
        if (storage is null)
            return;

        try
        {
            var file = await storage.SaveFilePickerAsync(new FilePickerSaveOptions
            {
                Title = "Save Sunflower Project As",
                DefaultExtension = ".flowerproj",
                FileTypeChoices =
                [
                    new FilePickerFileType("Sunflower Project") { Patterns = ["*.flowerproj"] }
                ]
            });

            if (file is not null)
            {
                var path = file.TryGetLocalPath();
                if (!string.IsNullOrEmpty(path))
                    await _workspaceService.SaveProjectAsync(path);
            }
        }
        catch (Exception ex)
        {
            #if DEBUG 
            await Console.Error.WriteLineAsync($"[SaveProjectAs] : {ex}");
            await _dialogService.ShowMessageDialogAsync("Workspace Fail", ex.ToString());
            #else
            await _dialogService.ShowMessageDialogAsync("Workspace Fail", ex.Message);
            #endif
        }
    }
}