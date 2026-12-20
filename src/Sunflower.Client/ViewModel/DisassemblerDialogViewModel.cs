// CoffeeLake (C) 2026-*
// 
// DisassemblerDialogViewModel - ViewModel for disassembly dialog window.
// Handles disassembly of bytes with different architectures.
// 
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com
using System;
using System.Threading.Tasks;
using AvaloniaEdit.Document;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sunflower.Client.Model;
using Sunflower.Client.Service;
using Sunflower.Dasm;

namespace Sunflower.Client.ViewModel;

public partial class DisassemblerDialogViewModel : DialogViewModel
{
    private readonly DisassemblingService _disassemblingService;
    [ObservableProperty] private string _disassemblyResult = string.Empty;
    [ObservableProperty] private bool _isAllBytesMode;
    [ObservableProperty] private bool _isDisassemblyInProgress;
    [ObservableProperty] private IsaType _selectedArchitecture;

    public DisassemblerDialogViewModel(
        Font fontBlk, 
        byte[]? bytes, 
        int? startOffset, 
        DisassemblingService disassemblingService,
        IsaType? initialArchitecture = null
    ) : base(fontBlk)
    {
        _disassemblingService = disassemblingService;

        // ActivateAsync properties
        AvailableArchitectures = Enum.GetValues(typeof(IsaType));
        SelectedArchitecture = initialArchitecture ?? IsaType.Amd64;

        // Store input bytes
        InputBytes = bytes;
        StartOffset = startOffset ?? 0;

        IsAllBytesMode = startOffset == null;
    }

    public Array AvailableArchitectures { get; }

    public byte[]? InputBytes { get; }

    public int StartOffset { get; }

    public string SourceInfo => IsAllBytesMode ? "All bytes" : $"Selected bytes (offset: {StartOffset})";

    [RelayCommand]
    private async Task DisassembleAsync()
    {
        if (InputBytes == null || InputBytes.Length == 0)
        {
            DisassemblyResult = "; (no opcode bytes)";
            return;
        }

        IsDisassemblyInProgress = true;

        try
        {
            var result = await Task.Run(string () =>
                _disassemblingService.DisassembleRange(InputBytes, StartOffset, SelectedArchitecture));

            DisassemblyResult = result;
        }
        catch (Exception ex)
        {
            DisassemblyResult = $"; {ex.Message}";
        }
        finally
        {
            IsDisassemblyInProgress = false;
        }
    }

    [RelayCommand]
    private void Cancel()
    {
        DialogService?.CloseDialog(string.Empty);
    }

    [RelayCommand]
    private void Accept()
    {
        DialogService?.CloseDialog(DisassemblyResult);
    }
}