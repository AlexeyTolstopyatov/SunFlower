//
// CoffeeLake (C) 2026-*
// 
// The GraphDocumentViewModel.cs represents graph view model
// 
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com
// 

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using AGC = AvaloniaGraphControl;
using Microsoft.FSharp.Core;
using Sunflower.Abstractions;
using Sunflower.Client.Model;
using Sunflower.Client.ViewModel.Dock.Graph;

namespace Sunflower.Client.ViewModel.Dock;

public partial class GraphDocumentViewModel : FileDocument
{
    private readonly IWorkspaceHost _host;

    public AGC.Graph Graph { get; private set; } = new();

    public ObservableCollection<SubGraphViewModel> Groups { get; } = [];

    public FlowerGraphContainer? Container { get; private set; }

    public GraphDocumentViewModel(string path, IWorkspaceHost host)
    {
        _host = host;
        Id = path;
        Title = Path.GetFileName(path);
        CanClose = true;
        _ = LoadAsync(path);
    }

    private async Task LoadAsync(string path)
    {
        try
        {
            var bytes = await File.ReadAllBytesAsync(path);
            Container = FlowerGraphSerializer.Deserialize(bytes);
            BuildGraph();
        }
        catch (Exception ex)
        {
            await Console.Error.WriteLineAsync($"[GraphDocument] {ex}");
        }
    }

    private void BuildGraph()
    {
        if (Container is null) return;

        var domain = Container.graph;
        var graph = new AGC.Graph();
        var nodeVms = new List<NodeViewModel>();
        var nodeMap = new Dictionary<string, NodeViewModel>();
        
        foreach (var node in domain.Nodes)
        {
            var nvm = NodeViewModel.From(node, offset => _host.JumpToOffsetAsync(offset));
            
            nodeVms.Add(nvm);
            nodeMap[nvm.Id] = nvm;
        }
        
        // Subgraph view models  
        var groupVms = new Dictionary<string, SubGraphViewModel>();
        foreach (var g in domain.Groups)
        {
            var gvm = new SubGraphViewModel(g.Id, g.Title, ToULongNullable(g.FileOffset));
            groupVms[g.Id] = gvm;
            Groups.Add(gvm);
        
            // Cyclic edge to subgraph became an edge too 
            graph.Edges.Add(new AGC.Edge(gvm, gvm));
        }
        
        // Parent-Child relations setup
        foreach (var node in domain.Nodes)
        {
            if (node.SubGraphId is not null &&
                groupVms.TryGetValue(node.SubGraphId.Value, out var gvm) &&
                nodeMap.TryGetValue(node.Id, out var nvm))
            {
                graph.Parent[nvm] = gvm;
            }
        }
        
        foreach (var edge in domain.Edges)
        {
            if (nodeMap.TryGetValue(edge.SourceId, out var src) &&
                nodeMap.TryGetValue(edge.TargetId, out var tgt))
            {
                graph.Edges.Add(new AGC.Edge(src, tgt, edge.Label ?? string.Empty));
            }
        }
        
        var touched = new HashSet<object>();
        foreach (var edge in graph.Edges)
        {
            touched.Add(edge.Head);
            touched.Add(edge.Tail);
        }
        
        foreach (var nvm in nodeVms.Where(nvm => !touched.Contains(nvm)))
        {
            graph.Edges.Add(new AGC.Edge(nvm, nvm));
        }
        
        Graph = graph;
        OnPropertyChanged(nameof(Graph));
    }

    private static ulong? ToULongNullable(FSharpOption<ulong> opt) =>
        FSharpOption<ulong>.get_IsNone(opt) ? null : opt.Value;
}