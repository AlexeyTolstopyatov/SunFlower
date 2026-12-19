// CoffeeLake (C) 2026-*
// 
// The SubGraphViewModel.cs represents a graph subgraph (group) view model.
// A subgraph is a container for nodes; it is rendered by AvaloniaGraphControl
// as an MSAGL Subgraph whose label is a TextSticker.

using System;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Sunflower.Client.ViewModel.Dock.Graph;

public partial class SubGraphViewModel : ObservableObject
{
    public string Id { get; init; }

    [ObservableProperty]
    private string _title;

    [ObservableProperty]
    private ulong? _fileOffset;

    public SubGraphViewModel(string id, string title, ulong? fileOffset)
    {
        Id = id;
        _title = title;
        _fileOffset = fileOffset;
    }

    public override string ToString() => Title;
}
