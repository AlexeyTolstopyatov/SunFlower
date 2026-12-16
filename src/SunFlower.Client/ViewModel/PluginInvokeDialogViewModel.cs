//
// CoffeeLake (C) 2026-*
//
// PluginInvokeDialogViewModel - generic parameter collector shown when a flower's
// declared inputs cannot be fully resolved from the workspace context.
//

using System;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using SunFlower.Kernel.Services;

namespace Sunflower.Client.ViewModel;

public partial class PluginInvokeDialogViewModel : DialogViewModel
{
    private readonly FlowerData _flower;

    public string Title { get; }

    public ObservableCollection<PluginInputRowViewModel> Rows { get; } = [];

    [ObservableProperty] private string _errorMessage = string.Empty;

    public PluginInvokeDialogViewModel(FlowerData flower, FlowerParameter[] unresolved, Window? owner)
    {
        _flower = flower;
        Title = $"{flower.Instance.Name} — inputs";

        foreach (var parameter in unresolved)
            Rows.Add(new PluginInputRowViewModel(parameter, owner));
    }

    [RelayCommand]
    private void Accept()
    {
        // Required parameters must be filled; optional ones may stay blank (null).
        var missing = Rows.FirstOrDefault(r => !r.IsOptional && string.IsNullOrWhiteSpace(r.Value));
        if (missing is not null)
        {
            ErrorMessage = $"'{missing.Label}' is required.";
            return;
        }

        // Positional overrides aligned with the full parameter list; null means
        // "resolve from context". Only the unresolved slots are filled here.
        var values = new object?[_flower.Parameters.Length];

        foreach (var row in Rows)
        {
            var index = Array.IndexOf(_flower.Parameters, row.Parameter);
            if (index >= 0)
                values[index] = row.GetValue();
        }

        DialogService?.CloseDialog(values);
    }

    [RelayCommand]
    private void Cancel()
    {
        DialogService?.CloseDialog(null);
    }
}

public partial class PluginInputRowViewModel : ObservableObject
{
    private readonly Window? _owner;

    public FlowerParameter Parameter { get; }

    public string Label { get; }

    public string Description { get; }

    /// <summary>True when the value is picked from a file (byte[]).</summary>
    public bool CanBrowse { get; }

    /// <summary>True when the parameter may be left blank (null).</summary>
    public bool IsOptional => Parameter.IsOptional;

    [ObservableProperty] private string _value = string.Empty;

    public PluginInputRowViewModel(FlowerParameter parameter, Window? owner)
    {
        Parameter = parameter;
        _owner = owner;

        Label = string.IsNullOrWhiteSpace(parameter.Name)
            ? (string.IsNullOrWhiteSpace(parameter.Description) ? parameter.ValueType.Name : parameter.Description)
            : parameter.Name;

        Description = parameter.Description ?? string.Empty;

        CanBrowse = parameter.ValueType == typeof(byte[]);
    }

    /// <summary>
    ///     Converts the entered text into the parameter's declared type.
    /// </summary>
    public object? GetValue()
    {
        if (string.IsNullOrWhiteSpace(Value))
            return null;

        var type = Parameter.ValueType;
        var text = Value.Trim();

        if (type == typeof(byte[]))
            return File.ReadAllBytes(Value);

        if (type == typeof(string))
            return Value;

        if (type == typeof(bool))
            return bool.TryParse(text, out var b) ? b : null;

        if (IsIntegerType(type))
            return ParseInteger(text, type);

        try
        {
            return Convert.ChangeType(text, type);
        }
        catch
        {
            // Last resort: hand the raw string to the kernel/plugin.
            return text;
        }
    }

    private static bool IsIntegerType(Type type) =>
        type == typeof(byte) || type == typeof(sbyte) || type == typeof(short) || type == typeof(ushort)
        || type == typeof(int) || type == typeof(uint) || type == typeof(long) || type == typeof(ulong);

    private static object? ParseInteger(string text, Type type)
    {
        var s = text;
        var style = NumberStyles.Integer;
        if (s.StartsWith("0x", StringComparison.OrdinalIgnoreCase) || s.StartsWith("&H", StringComparison.OrdinalIgnoreCase))
        {
            s = s[2..];
            style = NumberStyles.HexNumber;
        }

        try
        {
            return type == typeof(byte) ? byte.Parse(s, style)
                : type == typeof(sbyte) ? sbyte.Parse(s, style)
                : type == typeof(short) ? short.Parse(s, style)
                : type == typeof(ushort) ? ushort.Parse(s, style)
                : type == typeof(int) ? int.Parse(s, style)
                : type == typeof(uint) ? uint.Parse(s, style)
                : type == typeof(long) ? long.Parse(s, style)
                : ulong.Parse(s, style);
        }
        catch
        {
            return null;
        }
    }

    [RelayCommand]
    private async Task BrowseAsync()
    {
        var top = _owner is null ? null : TopLevel.GetTopLevel(_owner);
        var storage = top?.StorageProvider;
        if (storage is null)
            return;

        var files = await storage.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = Label,
            AllowMultiple = false
        });

        if (files.Count == 0)
            return;

        var path = files[0].TryGetLocalPath();
        if (!string.IsNullOrEmpty(path))
            Value = path;
    }
}