//
// CoffeeLake (C) 2026-*
//
// PluginInvokeDialogViewModel - generic parameter collector shown when a flower's
// declared inputs cannot be fully resolved from the workspace context.
//

using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Sunflower.Client.Model;
using Sunflower.Kernel.Services;

namespace Sunflower.Client.ViewModel;

public partial class PluginInvokeDialogViewModel : DialogViewModel
{
    private readonly FlowerData _flower;
    public string Title { get; }
    public ObservableCollection<PluginInputRowViewModel> Rows { get; } = [];

    [ObservableProperty] private string _errorMessage = string.Empty;

    public PluginInvokeDialogViewModel(
        FlowerData flower,
        FlowerParameter[] unresolved,
        Window? owner,
        Font font,
        IReadOnlyDictionary<string, string>? knownValues = null) : base(font)
    {
        _flower = flower;
        Title = flower.Instance.Name;

        foreach (var parameter in unresolved)
        {
            var row = new PluginInputRowViewModel(parameter, owner);
            row.Value = TryPrefill(parameter, knownValues);
            Rows.Add(row);
        }
    }

    /// <summary>
    ///     Pre-fills an input row with an already-known value from the workspace
    ///     (e.g. the selected file path for a "filePath" parameter), so the user
    ///     only has to fill in the genuinely missing arguments.
    /// </summary>
    private static string TryPrefill(FlowerParameter parameter, IReadOnlyDictionary<string, string>? known)
    {
        if (known is null || known.Count == 0)
            return string.Empty;

        var name = parameter.Name ?? string.Empty;
        if (known.TryGetValue(name, out var exact))
            return exact;

        var lower = name.ToLowerInvariant();

        if (lower.Contains("debug") || lower.Contains("pdb") || lower.Contains("symbol") || lower.Contains("database"))
            return known.TryGetValue("debug", out var dbg) ? dbg : string.Empty;

        if (lower.Contains("file") || lower.Contains("path") || lower.Contains("image")
            || lower.Contains("input") || lower.Contains("source") || lower.Contains("target")
            || lower.Contains("binary") || lower.Contains("data") || lower.Contains("buffer"))
            return known.TryGetValue("image", out var img) ? img : string.Empty;

        return string.Empty;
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

public partial class PluginInputRowViewModel(FlowerParameter parameter, Window? owner) : ObservableObject
{
    public FlowerParameter Parameter { get; } = parameter;

    public string Label { get; } = string.IsNullOrWhiteSpace(parameter.Name)
        ? (string.IsNullOrWhiteSpace(parameter.Description) ? parameter.ValueType.Name : parameter.Description)
        : parameter.Name;

    public string Description { get; } = parameter.Description ?? string.Empty;

    /// <summary>True when the value is picked from a file (byte[]).</summary>
    public bool CanBrowse { get; } = parameter.ValueType == typeof(byte[]);

    /// <summary>True when the parameter may be left blank (null).</summary>
    public bool IsOptional => Parameter.IsOptional;

    [ObservableProperty] private string _value = string.Empty;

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
        var top = owner is null ? null : TopLevel.GetTopLevel(owner);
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