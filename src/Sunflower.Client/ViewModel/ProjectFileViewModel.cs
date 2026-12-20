// CoffeeLake (C) 2026-*
//
// The ProjectFileViewModel.cs represents a single node in the Project Explorer tree.
//
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using System;
using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Sunflower.Client.ViewModel;

public partial class ProjectFileViewModel : ObservableObject
{
    [ObservableProperty] private string _fileName = string.Empty;
    [ObservableProperty] private string _fullPath = string.Empty;
    /// <summary>Path relative to the project working directory.</summary>
    [ObservableProperty] private string _relativePath = string.Empty;
    [ObservableProperty] private bool _isDirectory;
    [ObservableProperty] private bool _isExpanded;

    public ObservableCollection<ProjectFileViewModel> Children { get; } = [];
    
    public Uri IconPath => IsDirectory 
        ? new Uri("/Assets/dir48.png", UriKind.RelativeOrAbsolute) 
        : new Uri("/Assets/file48.png", UriKind.RelativeOrAbsolute);
}