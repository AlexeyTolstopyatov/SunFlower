using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.FSharp.Core;
using Sunflower.Abstractions;

namespace Sunflower.Client.ViewModel.Dock.Graph;

public class NodeViewModel : ObservableObject
{
    public string Id { get; init; } = "";
    public string? GroupId { get; init; }
    public ulong? FileOffset { get; init; }
    public NodeKind Kind { get; init; }
    public string Title { get; init; } = "";
    public string? Subtitle { get; init; }
    public string? Header { get; init; }
    public IReadOnlyList<NodeRow> Rows { get; init; } = [];
    public IReadOnlyList<string> Badges { get; init; } = [];
    public IRelayCommand<ulong>? JumpCommand { get; init; }

    public override string ToString() => Title;

    public static NodeViewModel From(GraphNode n, Func<ulong, Task> jump)
    {
        string? groupId = FSharpOption<string>.get_IsNone(n.SubGraphId)
            ? null
            : n.SubGraphId.Value;
        ulong? fileOffset = FSharpOption<ulong>.get_IsNone(n.FileOffset)
            ? null
            : n.FileOffset.Value;
        Func<ulong, Task> jmp = offset => jump(offset);

        var ib = NodeContentReader.TryGetInstructionBlock(n.Content);
        if (!FSharpOption<Tuple<ulong, ulong, Tuple<ulong, string>[]>>.get_IsNone(ib))
        {
            var v = ib.Value;
            var lines = v.Item3
                .Select(l => new NodeRow($"0x{l.Item1:X8}", l.Item2)).ToList();

            return new InstructionBlockNodeViewModel()
            {
                Id = n.Id,
                GroupId = groupId,
                FileOffset = fileOffset,
                // Kind = NodeKind.InstructionBlock,
                Title = $"0x{ib.Value.Item1:X}..0x{ib.Value.Item2:X}",
                Rows = lines,
                Lines = lines,
                JumpCommand = new RelayCommand<ulong>(async o => await jmp(o)),
            };
        }

        var ml = NodeContentReader.TryGetMemoryLayout(n.Content);
        if (!FSharpOption<Tuple<ulong, string, Tuple<string, string, string>[]>>.get_IsNone(ml))
        {
            var v = ml.Value;
            var rows = new List<NodeRow>();
            foreach (var r in v.Item3) rows.Add(new NodeRow(r.Item1, $"{r.Item2} = {r.Item3}"));
            return new MemoryLayoutNodeViewModel()
            {
                Id = n.Id,
                GroupId = groupId,
                FileOffset = fileOffset,
                //Kind = NodeKind.MemoryLayout,
                Title = v.Item2,
                Subtitle = $"@ 0x{v.Item1:X}",
                Rows = rows,
                JumpCommand = new RelayCommand<ulong>(async o => await jmp(o)),
            };
        }

        var sf = NodeContentReader.TryGetStackFrame(n.Content);
        if (!FSharpOption<Tuple<string, int, Tuple<int, string>[]>>.get_IsNone(sf))
        {
            var v = sf.Value;
            var slots = new List<NodeRow>();
            foreach (var s in v.Item3) slots.Add(new NodeRow(s.Item1.ToString(), s.Item2));
            return new StackFrameNodeViewModel()
            {
                Id = n.Id,
                GroupId = groupId,
                FileOffset = fileOffset,
                //Kind = NodeKind.StackFrame,
                Title = v.Item1,
                Subtitle = $"SP delta: {v.Item2:+#;-#;0}",
                Rows = slots,
                JumpCommand = new RelayCommand<ulong>(x => jmp(0))
            };
        }

        var ibk = NodeContentReader.TryGetInformationBlock(n.Content);
        if (!FSharpOption<Tuple<string, string, string[]>>.get_IsNone(ibk))
        {
            var v = ibk.Value;
            return new InformationBlockNodeViewModel()
            {
                Id = n.Id,
                GroupId = groupId,
                FileOffset = fileOffset,
                //Kind = NodeKind.InformationBlock,
                Title = v.Item1,
                Subtitle = v.Item2,
                Badges = v.Item3,
                JumpCommand = new RelayCommand<ulong>(async o => await jmp(o)),
            };
        }

        return new NodeViewModel
        {
            Id = n.Id,
            Title = "Unknown",
            JumpCommand = new RelayCommand<ulong>(_ => { }),
        };
    }
}

public class InstructionBlockNodeViewModel : NodeViewModel
{
    public new NodeKind Kind => NodeKind.InstructionBlock;
    public IReadOnlyList<NodeRow> Lines { get; init; } = [];
    
}

public class MemoryLayoutNodeViewModel : NodeViewModel
{
    public new NodeKind Kind => NodeKind.MemoryLayout;
    public new string? Header { get; init; }
    public new IReadOnlyList<NodeRow> Rows { get; init; } = [];
}

public class StackFrameNodeViewModel : NodeViewModel
{
    public new NodeKind Kind => NodeKind.StackFrame;
    public IReadOnlyList<NodeRow> Slots { get; init; } = [];
}

public class InformationBlockNodeViewModel : NodeViewModel
{
    public new NodeKind Kind => NodeKind.InformationBlock;
    public new IReadOnlyList<string> Badges { get; init; } = [];
}
