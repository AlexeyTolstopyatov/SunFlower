// CoffeeLake (C) 2026-*
// 
// The HexDocumentViewModel.cs represents <what?>
// 
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using System;
using System.Collections.ObjectModel;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Media;
using AvaloniaHex;
using AvaloniaHex.Document;
using AvaloniaHex.Rendering;
using CommunityToolkit.Mvvm.ComponentModel;
using Sunflower.Abstractions;

namespace Sunflower.Client.ViewModel.Dock;

public partial class HexDocumentViewModel : FileDocument
{
    [ObservableProperty] private IBinaryDocument? _binaryDocument;

    [ObservableProperty] private FontFamily? _hexFontFamily;

    [ObservableProperty] private double _hexFontSize;

    /// <summary>
    ///     Visibility of the individual hex editor columns. Bound from the view.
    /// </summary>
    [ObservableProperty] private bool _showOffsetColumn = true;

    [ObservableProperty] private bool _showHexColumn = true;

    [ObservableProperty] private bool _showBinaryColumn = true;

    [ObservableProperty] private bool _showAsciiColumn;

    /// <summary>
    ///     Fixed number of bytes per line, or null for dynamic/automatic layout.
    /// </summary>
    [ObservableProperty] private int? _bytesPerLine;

    public HexEditor? Editor { get; set; }

    /// <summary>
    ///     Highlight overlays applied to this document (from .fhl files).
    /// </summary>
    public ObservableCollection<HighlightLayer> Highlights { get; } = [];

    /// <summary>
    ///     Applies (or replaces) a highlight overlay by name.
    /// </summary>
    public void ApplyHighlight(FlowerHighlight highlight, string name)
    {
        var existing = Highlights.FirstOrDefault(h => h.Name == name);
        if (existing is not null)
            Highlights.Remove(existing);

        Highlights.Add(new HighlightLayer(name, highlight));
        Editor?.HexView.InvalidateVisualLines();
    }

    public void ClearHighlights()
    {
        Highlights.Clear();
        Editor?.HexView.InvalidateVisualLines();
    }

    public bool IsHighlighted(ulong offset) => Highlights.Any(h => h.Contains(offset));

    /// <summary>
    ///     Attaches the byte highlighter that paints highlight overlays. Call once the
    ///     editor is available (from the view's Loaded event).
    /// </summary>
    public void AttachHighlighter()
    {
        if (Editor is null)
            return;

        if (Editor.HexView.LineTransformers.OfType<HighlightHighlighter>().Any())
            return;

        Editor.HexView.LineTransformers.Add(new HighlightHighlighter(this));
    }

    partial void OnBytesPerLineChanged(int? value)
    {
        if (Editor is not null)
            Editor.HexView.BytesPerLine = value;
    }

    partial void OnBinaryDocumentChanged(IBinaryDocument? value)
    {
        if (value is not null)
            value.Changed += (_, _) => IsDirty = true;
    }

    /// <summary>
    ///     Jumps the caret to the given byte offset in the HexEditor and brings it into view.
    /// </summary>
    public void JumpToOffset(ulong offset, bool isRelative)
    {
        if (Editor is null || BinaryDocument is null)
            return;

        if (offset >= BinaryDocument.Length || offset > long.MaxValue)
            return;

        if (!isRelative)
            Editor.Caret.GoToStartOfDocument();

        Editor.Caret.GoForward(offset);
        Editor.BringIntoView();
    }

    /// <summary>
    ///     Returns the currently selected bytes in the HexEditor, or null when nothing is selected.
    /// </summary>
    public byte[]? GetSelectedBytes()
    {
        if (Editor is null || BinaryDocument is null)
            return null;

        if (Editor.Selection.Range.ByteLength == 0)
            return null;

        var start = Math.Min(
            Editor.Selection.Range.Start.ByteIndex,
            Editor.Selection.Range.End.ByteIndex
        );
        var end = Math.Max(Editor.Selection.Range.Start.ByteIndex, Editor.Selection.Range.End.ByteIndex);
        var length = (int)(end - start);

        if (length <= 0)
            return null;

        var buffer = new byte[length];

        BinaryDocument.ReadBytes(start, buffer);
        return buffer;
    }

    public override async Task SaveAsync()
    {
        if (BinaryDocument is null || BinaryDocument.Length == 0)
            return;

        var bytes = new byte[(int)BinaryDocument.Length];
        BinaryDocument.ReadBytes(0, bytes);
        await File.WriteAllBytesAsync(FilePath, bytes);
        IsDirty = false;
    }
}

/// <summary>
///     A single highlight overlay: a set of byte ranges with categories, produced by a
///     [FlowerTarget.Highlight] plugin and applied to this document.
/// </summary>
public class HighlightLayer
{
    public string Name { get; }

    public FlowerHighlight Highlight { get; }

    private readonly HighlightSegment[] _segments;

    public HighlightLayer(string name, FlowerHighlight highlight)
    {
        Name = name;
        Highlight = highlight;
        _segments = highlight.Segments.OrderBy(s => s.Start).ToArray();
    }

    public bool Contains(ulong offset)
    {
        foreach (var segment in _segments)
        {
            if (segment.Start > offset)
                break; // sorted; cannot contain

            if (offset < segment.End)
                return true;
        }

        return false;
    }
}

/// <summary>
///     Paints the bytes covered by the document's highlight overlays with a single
///     color. Single-category at the moment of Sunflower 5.0+,
///     the per-category legend is deferred to a newer AvaloniaHex that exposes custom syntax highlighting
/// </summary>
public class HighlightHighlighter : ByteHighlighter
{
    private readonly HexDocumentViewModel _owner;

    public HighlightHighlighter(HexDocumentViewModel owner)
    {
        _owner = owner;
        Background = new SolidColorBrush(Color.FromArgb(0x60, 0xFF, 0xB0, 0x00));
    }

    protected override bool IsHighlighted(HexView hexView, VisualBytesLine line, BitLocation location)
        => _owner.IsHighlighted(location.ByteIndex);
}