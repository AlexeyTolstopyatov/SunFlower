// CoffeeLake (C) 2026-*
// 
// The NodeRow.cs represents a single row inside a graph node view.

namespace Sunflower.Client.ViewModel.Dock.Graph;

public class NodeRow(string address, string content)
{
    public string Address { get; init; } = address;
    public string Content { get; init; } = content;
}