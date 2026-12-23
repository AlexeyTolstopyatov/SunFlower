// CoffeeLake (C) 2026-*
//
// ConvertPointerDialogViewModel - lets the user pick a plugin converter and
// run it on the values it declares via [FlowerInput]. The converter is invoked
// off the UI thread (Task.Run) and the strictly-typed result is shown in hex
// for integer types.
//
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sunflower.Client.Model;
using Sunflower.Kernel.Services;

namespace Sunflower.Client.ViewModel;

public partial class ConvertPointerDialogViewModel : DialogViewModel
{
    private readonly Window? _owner;

    [ObservableProperty] private ConverterEntry? _selectedConverter;
    [ObservableProperty] private string _result = string.Empty;
    [ObservableProperty] private string _errorMessage = string.Empty;
    [ObservableProperty] private bool _isConverting;

    public ObservableCollection<ConverterEntry> Converters { get; } = [];
    public ObservableCollection<PluginInputRowViewModel> Rows { get; } = [];

    public ConvertPointerDialogViewModel(
        IEnumerable<ConverterEntry> converters, Window? owner, Font font) : base(font)
    {
        _owner = owner;
        foreach (var c in converters)
            Converters.Add(c);
    }

    partial void OnSelectedConverterChanged(ConverterEntry? value)
    {
        Rows.Clear();
        Result = string.Empty;
        ErrorMessage = string.Empty;

        if (value is null)
            return;

        foreach (var p in value.Converter.Inputs)
            Rows.Add(new PluginInputRowViewModel(p, _owner));
    }

    [RelayCommand]
    private async Task ConvertAsync()
    {
        if (SelectedConverter is not { } entry)
            return;

        ErrorMessage = string.Empty;
        var args = Rows.Select(r => r.GetValue()).ToArray();

        IsConverting = true;
        try
        {
            var raw = await entry.Converter.InvokeAsync(args);
            Result = FormatResult(raw, entry.Converter.ReturnType);
        }
        catch (Exception ex)
        {
            ErrorMessage = ex.Message;
        }
        finally
        {
            IsConverting = false;
        }
    }

    [RelayCommand]
    private void Close() => DialogService?.CloseDialog(null);

    /// <summary>Integer results are shown as hex; everything else via ToString.</summary>
    private static string FormatResult(object? result, Type returnType)
    {
        if (result is null)
            return "(empty)";

        return result switch
        {
            byte b => $"0x{b:X2}",
            sbyte sb => $"0x{(byte)sb:X2}",
            ushort w => $"0x{w:X4}",
            short sw => $"0x{(ushort)sw:X4}",
            uint dw => $"0x{dw:X8}",
            int idw => $"0x{(uint)idw:X8}",
            ulong qw => $"0x{qw:X16}",
            long lqw => $"0x{(ulong)lqw:X16}",
            _ => result.ToString() ?? string.Empty
        };
    }
}

/// <summary>A converter paired with its owning plugin name, for the dialog list.</summary>
public sealed class ConverterEntry(string pluginName, ConverterDescriptor converter)
{
    public string PluginName { get; } = pluginName;
    public ConverterDescriptor Converter { get; } = converter;
    public string DisplayName => $"{PluginName}: {Converter.Name}";
    public override string ToString() => DisplayName;
}