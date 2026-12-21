// CoffeeLake (C) 2026-*
//
// The ExplorerDocumentViewModel.cs drives the Project Explorer: it renders the
// working directory as a tree and supports creating, renaming, moving and deleting
// both folders and files.
//
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sunflower.Client.Model;
using Sunflower.Client.Service;

namespace Sunflower.Client.ViewModel.Dock;

public partial class ExplorerDocumentViewModel : FileDocument
{
    private readonly IWorkspaceHost? _host;
    private readonly ProjectService? _projectService;

    private bool _initialOpenPending = true;
    private string _workingDirectory = string.Empty;

    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private ProjectFileViewModel? _selectedFile;

    public ExplorerDocumentViewModel(
        IWorkspaceHost? host,
        ProjectService? projectService,
        PluginService? pluginService)
    {
        _host = host;
        _projectService = projectService;

        Id = "__projectExplorer__";
        Title = "Project Explorer";
        CanClose = false;
        CanFloat = false;

        _ = InitializeAsync();
    }

    /// <summary>Injected by the workspace when its window is created.</summary>
    public DialogService? DialogService { get; set; }

    public ObservableCollection<ProjectFileViewModel> ProjectFiles { get; } = [];

    private async Task InitializeAsync()
    {
        try
        {
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            await Console.Error.WriteLineAsync($"[Explorer] init failed: {ex}");
        }
    }

    [RelayCommand]
    public async Task RefreshAsync()
    {
        var project = _projectService?.CurrentProject;
        if (project is null)
        {
            ProjectFiles.Clear();
            SelectedFile = null;
            return;
        }

        _workingDirectory = Path.GetFullPath(project.WorkingDirectory);
        var previousRelativePath = SelectedFile?.RelativePath;

        ProjectFiles.Clear();

        foreach (var dir in Directory.EnumerateDirectories(_workingDirectory).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            var node = new ProjectFileViewModel
            {
                FileName = Path.GetFileName(dir),
                FullPath = dir,
                RelativePath = Path.GetRelativePath(_workingDirectory, dir),
                IsDirectory = true,
                IsExpanded = true,
            };
            PopulateChildren(node);
            ProjectFiles.Add(node);
        }

        foreach (var file in Directory.EnumerateFiles(_workingDirectory).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            ProjectFiles.Add(new ProjectFileViewModel
            {
                FileName = Path.GetFileName(file),
                FullPath = file,
                RelativePath = Path.GetRelativePath(_workingDirectory, file),
                IsDirectory = false,
            });
        }

        SelectedFile = previousRelativePath is null ? null : FindNode(ProjectFiles, previousRelativePath);

        // Init: open the first file of the freshly opened project.
        if (_initialOpenPending && SelectedFile is null)
        {
            var firstFile = FindFirstFile(ProjectFiles);
            if (firstFile is not null)
            {
                SelectedFile = firstFile;
                await OpenSelectedFilePermanentAsync();
            }
        }

        _initialOpenPending = false;
    }

    private void PopulateChildren(ProjectFileViewModel node)
    {
        foreach (var dir in Directory.EnumerateDirectories(node.FullPath).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            var child = new ProjectFileViewModel
            {
                FileName = Path.GetFileName(dir),
                FullPath = dir,
                RelativePath = Path.GetRelativePath(_workingDirectory, dir),
                IsDirectory = true,
                IsExpanded = true,
            };
            node.Children.Add(child);
            PopulateChildren(child);
        }

        foreach (var file in Directory.EnumerateFiles(node.FullPath).OrderBy(p => p, StringComparer.OrdinalIgnoreCase))
        {
            node.Children.Add(new ProjectFileViewModel
            {
                FileName = Path.GetFileName(file),
                FullPath = file,
                RelativePath = Path.GetRelativePath(_workingDirectory, file),
                IsDirectory = false,
            });
        }
    }

    [RelayCommand]
    private async Task OpenSelectedFileAsync()
    {
        await OpenSelectedFilePermanentAsync();
    }

    private async Task OpenSelectedFilePermanentAsync(bool permanent = false)
    {
        if (SelectedFile is null || SelectedFile.IsDirectory)
            return;

        try
        {
            await _host!.OpenAsync(SelectedFile.FullPath, permanent);
        }
        catch (Exception ex)
        {
            await Console.Error.WriteLineAsync($"[Explorer] open \"{SelectedFile}\" failed: {ex}");
        }
    }

    [RelayCommand]
    private async Task CreateFileAsync(object? parameter)
    {
        var parent = GetTargetFolder(parameter);
        var name = await PromptAsync("New File", "File name:");
        if (string.IsNullOrEmpty(name))
            return;

        await RunOperationAsync(() => _projectService!.CreateProjectFile(Path.Combine(parent, name)));
    }

    [RelayCommand]
    private async Task CreateFolderAsync(object? parameter)
    {
        var parent = GetTargetFolder(parameter);
        var name = await PromptAsync("New Folder", "Folder name:");
        if (string.IsNullOrEmpty(name))
            return;

        await RunOperationAsync(() => _projectService!.CreateProjectDirectory(Path.Combine(parent, name)));
    }

    [RelayCommand]
    private async Task RenameAsync(object? parameter)
    {
        var target = parameter as ProjectFileViewModel ?? SelectedFile;
        if (target is null)
            return;

        var name = await PromptAsync("Rename", "New name:", target.FileName);
        if (string.IsNullOrEmpty(name) || string.Equals(name, target.FileName, StringComparison.Ordinal))
            return;

        var parent = Path.GetDirectoryName(target.RelativePath) ?? string.Empty;
        var newRelativePath = Path.Combine(parent, name);

        if (!target.IsDirectory)
            await _host!.SaveDocumentAsync(target.FullPath);

        await RunOperationAsync(() => _projectService!.MoveProjectEntry(target.RelativePath, newRelativePath));

        if (!target.IsDirectory)
            _host!.UpdateDocumentPath(target.FullPath, Path.Combine(_workingDirectory, newRelativePath));
    }

    [RelayCommand]
    private async Task DeleteAsync(object? parameter)
    {
        var target = parameter as ProjectFileViewModel ?? SelectedFile;
        if (target is null)
            return;

        var confirmed = await ConfirmAsync("Delete", $"Delete \"{target.FileName}\"?");
        if (!confirmed)
            return;

        await RunOperationAsync(() => _projectService!.DeleteProjectEntry(target.RelativePath));
    }

    /// <summary>Moves a node (drag &amp; drop) into a target folder.</summary>
    public async Task MoveIntoAsync(ProjectFileViewModel source, ProjectFileViewModel targetFolder)
    {
        if (source.IsDirectory && IsSameOrDescendant(targetFolder, source))
            return; // cannot drop a folder into itself or one of its descendants

        var destination = Path.Combine(targetFolder.RelativePath, source.FileName);

        if (!source.IsDirectory)
            await _host!.SaveDocumentAsync(source.FullPath);

        await RunOperationAsync(() => _projectService!.MoveProjectEntry(source.RelativePath, destination));

        if (!source.IsDirectory)
            _host!.UpdateDocumentPath(source.FullPath, Path.Combine(_workingDirectory, destination));
    }

    /// <summary>Resolves source/target nodes by relative path and moves the source into the target folder.</summary>
    public async Task MoveIntoByPathAsync(string sourceRelativePath, string targetFolderRelativePath)
    {
        var source = FindNode(ProjectFiles, sourceRelativePath);
        var target = FindNode(ProjectFiles, targetFolderRelativePath);
        if (source is null || target is null || !target.IsDirectory)
            return;

        await MoveIntoAsync(source, target);
    }

    private async Task RunOperationAsync(Action operation)
    {
        try
        {
            operation();
            await RefreshAsync();
        }
        catch (Exception ex)
        {
            await ReportErrorAsync(ex);
        }
    }

    private string GetTargetFolder(object? parameter)
    {
        if (parameter is ProjectFileViewModel node)
            return node.IsDirectory ? node.RelativePath : Path.GetDirectoryName(node.RelativePath) ?? string.Empty;

        return SelectedFile is { IsDirectory: true } dir ? dir.RelativePath : string.Empty;
    }

    private static bool IsSameOrDescendant(ProjectFileViewModel folder, ProjectFileViewModel node)
    {
        return string.Equals(folder.RelativePath, node.RelativePath, StringComparison.OrdinalIgnoreCase)
               || node.RelativePath.StartsWith(folder.RelativePath + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static ProjectFileViewModel? FindNode(IEnumerable<ProjectFileViewModel> nodes, string relativePath)
    {
        foreach (var node in nodes)
        {
            if (string.Equals(node.RelativePath, relativePath, StringComparison.OrdinalIgnoreCase))
                return node;

            var found = FindNode(node.Children, relativePath);
            if (found is not null)
                return found;
        }

        return null;
    }

    private static ProjectFileViewModel? FindFirstFile(IEnumerable<ProjectFileViewModel> nodes)
    {
        foreach (var node in nodes)
        {
            if (!node.IsDirectory)
                return node;

            var found = FindFirstFile(node.Children);
            if (found is not null)
                return found;
        }

        return null;
    }

    private async Task<string?> PromptAsync(string title, string prompt, string initial = "")
    {
        if (DialogService is null)
            return null;

        return await DialogService.ShowDialogAsync<InputDialogViewModel, string?>(
            new InputDialogViewModel(Font.SomeOrDefault(Font.SystemFont()), title, prompt, initial));
    }

    private async Task<bool> ConfirmAsync(string title, string message)
    {
        if (DialogService is null)
            return false;

        return await DialogService.ShowDialogAsync<YesNoDialogViewModel, bool?>(
            new YesNoDialogViewModel(Font.SystemFont(), title, message)) ?? false;
    }

    private async Task ReportErrorAsync(Exception ex)
    {
        await Console.Error.WriteLineAsync($"[Explorer] {ex.Message}");
        if (DialogService is not null)
        {
            var vm = new YesNoDialogViewModel(Font.SystemFont(), "Project Explorer", ex.Message)
            {
                ConfirmButtonText = "OK",
                CancelButtonText = "OK",
            };
            await DialogService.ShowDialogAsync<YesNoDialogViewModel, bool?>(vm);
        }
    }
}