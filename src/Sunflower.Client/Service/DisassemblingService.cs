//
// CoffeeLake (C) 2026-*
//
// DisassemblingService provides a direct integration of Sunflower.Dasm
// into the client UI, independent of the plugin system.
//

using System;
using System.IO;
using System.Linq;
using System.Text;
using Sunflower.Dasm;
using Sunflower.Dasm.Intel.Core;
using Sunflower.Dasm.Managed;

namespace Sunflower.Client.Service;

public class DisassemblingService(WorkspaceService workspaceService)
{
    private readonly WorkspaceService _workspaceService = workspaceService;

    /// <summary>
    ///     Disassemble a byte range, starting at the given offset.
    /// </summary>
    public string DisassembleRange(byte[] bytes, int startOffset,
        IsaType arch = IsaType.I286)
    {
        if (bytes.Length == 0)
            return "; (empty range)";

        var entryPoints = new[] { startOffset };
        var interruptsPath = ResolveInterruptsPath();

        try
        {
            var descriptors = FlowerDasmFactory.RunRecursive(interruptsPath, arch, entryPoints, bytes);
            return FormatDescriptors(descriptors, arch);
        }
        catch (Exception ex)
        {
            return $"; Disassembly failed: {ex.Message}";
        }
    }

    private static string FormatDescriptors(ManagedInstructionDescriptor[] descriptors, IsaType arch)
    {
        if (descriptors is null || descriptors.Length == 0)
            return "; (no instructions decoded)";

        var sb = new StringBuilder();
        foreach (var instr in descriptors)
        {
            if (instr is null)
                continue;

            var operands = instr.Operands is null || instr.Operands.Length == 0
                ? string.Empty
                : string.Join(", ", instr.Operands.Select(op => OperandFormatting.FormatOperand(arch, instr.Offset, op)));

            var mnemonic = string.IsNullOrWhiteSpace(instr.Mnemonic)
                ? instr.RawMnemonic
                : instr.Mnemonic;

            var bytesHex = instr.Bytes is null || instr.Bytes.Length == 0
                ? string.Empty
                : string.Join(" ", instr.Bytes.Select(b => b.ToString("X2")));

            var line = $"{instr.Offset:X4}: {mnemonic} {operands}".TrimEnd();
            if (bytesHex.Length > 0)
                line += $"  ; {bytesHex}";

            sb.AppendLine(line);
        }

        return sb.ToString();
    }

    /// <summary>
    ///     Resolve path to the DOS interrupt table descriptor.
    /// </summary>
    private static string ResolveInterruptsPath()
    {
        var baseDir = AppDomain.CurrentDomain.BaseDirectory;
        var relative = Path.Combine("Interrupt", "dos.json");
        var fromBase = Path.Combine(baseDir, relative);

        if (File.Exists(fromBase))
            return fromBase;

        var fromDasm = Path.Combine(baseDir, relative);
        return File.Exists(fromDasm)
            ? fromDasm
            : string.Empty;
    }
}