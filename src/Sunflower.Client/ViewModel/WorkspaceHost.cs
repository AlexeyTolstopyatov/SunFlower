// CoffeeLake (C) 2026-*
// 
// The WorkspaceHost.cs represents <what?>
// 
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Avalonia.Media;
using AvaloniaEdit.Document;
using AvaloniaHex.Document;
using Dock.Model.Controls;
using Dock.Model.Mvvm;
using Sunflower.Client.Model;
using Sunflower.Client.Service;
using Sunflower.Client.ViewModel.Dock;
using Sunflower.Abstractions;
using Sunflower.Kernel.Services;

namespace Sunflower.Client.ViewModel;

public sealed class WorkspaceHost : IWorkspaceHost
{
    private readonly IDocumentDock _contentDock;
    private readonly Factory _factory;
    private readonly IFlowerExecutable _fe;
    private readonly SettingsService _settings;

    public WorkspaceHost(
        Factory factory,
        IDocumentDock contentDock,
        IFlowerExecutable runner,
        SettingsService settings)
    {
        _factory = factory ?? throw new ArgumentNullException(nameof(factory));
        _contentDock = contentDock ?? throw new ArgumentNullException(nameof(contentDock));
        _fe = runner ?? throw new ArgumentNullException(nameof(runner));
        _settings = settings ?? throw new ArgumentNullException(nameof(settings));

        _factory.DockableAdded += (_, _) => OpenedDocumentsChanged?.Invoke(this, EventArgs.Empty);
        _factory.DockableClosed += (_, _) => OpenedDocumentsChanged?.Invoke(this, EventArgs.Empty);

        // Re-apply fonts, column visibility and bytes-per-line to all open editors
        // whenever settings change live (font/size, columns, bytes-per-line).
        _settings.SettingsChanged += OnSettingsChanged;
    }

    public event EventHandler? OpenedDocumentsChanged;
    
    public Task JumpToOffsetAsync(ulong offset)
    {
        var hexDoc = _contentDock.VisibleDockables?
            .OfType<HexDocumentViewModel>()
            .FirstOrDefault(d => d is { IsActive: true });

        hexDoc?.JumpToOffset(offset, isRelative: false);

        return Task.CompletedTask;
    }

    public Task SelectBytesAsync(ulong count)
    {
        var doc = _contentDock
            .VisibleDockables?
            .OfType<HexDocumentViewModel>()
            .FirstOrDefault(vm => vm is { IsActive: true });

        var start = doc.Editor.Caret.Location.ByteIndex;
        var end = start + count;
        
        // [SelectBytesAsync] 81 -> 81

        doc.Editor.Selection.Range = new BitRange(start, end);
        //doc?.Editor?.Selection.Range.ExtendTo(new BitLocation(doc.Editor.Caret.Location.ByteIndex + count));
        
        return Task.CompletedTask;
    }

    public async Task SaveDocumentAsync(string filePath)
    {
        var doc = FindDocument(filePath);
        if (doc is not null)
            await doc.SaveAsync();
    }

    public void UpdateDocumentPath(string oldFullPath, string newFullPath)
    {
        var doc = FindDocument(oldFullPath);
        if (doc is null)
            return;

        doc.FilePath = newFullPath;
        doc.RefreshTitle(Path.GetFileName(newFullPath));
    }

    private FileDocument? FindDocument(string filePath) =>
        _contentDock.VisibleDockables?
            .OfType<FileDocument>()
            .FirstOrDefault(d => string.Equals(d.FilePath, filePath, StringComparison.Ordinal));

    public Task OpenAsync(string filePath, bool isPermanent)
    {
        var detection = ContentTypeDetector.Detect(filePath);
        return detection.SubType switch
        {
            ContentSubType.Markdown => OpenMarkdownAsync(filePath, isPermanent),
            ContentSubType.Text or ContentSubType.PlainText => OpenTextAsync(filePath, isPermanent),
            ContentSubType.Graph => OpenGraphAsync(filePath, isPermanent),
            ContentSubType.Highlight => OpenHighlightAsync(filePath),
            _ => OpenHexAsync(filePath, isPermanent)
        };
    }

    public async Task<string?> ExecuteFlowerAsync(FlowerData flower, string filePath, object[]? values = null)
    {
        PluginContentView result;
        try
        {
            result = await _fe.ExecuteFlowerAsync(flower, filePath, values);
        }
        catch (Exception ex)
        {
            await Console.Error.WriteLineAsync(
                $"[{nameof(ExecuteFlowerAsync)}] {flower.Instance.Name} failed: {ex}");

            return ex.ToString();
        }

        if (result.HasError)
            await Console.Error.WriteLineAsync(
                $"[{nameof(ExecuteFlowerAsync)}] {flower.Instance.Name}: {result.ErrorMessage}");
        
        // Open the produced result file (e.g. <target>_<plugin>.asm),
        // not the original target that was analyzed.
        // The view is chosen automatically by file extension/content type,
        // exactly like opening a file from Explorer.

        var resultPath = result.FilePath;
        
        if (!result.HasError)
            await OpenAsync(resultPath, isPermanent: false);
        
        return result.ErrorMessage;
    }

    /// <summary> Opens a TextEditor tab in the document dock </summary>
    /// <param name="filePath">opens for a given file </param>
    /// <param name="isPermanent"></param>
    /// <returns></returns>
    private Task OpenTextAsync(string filePath, bool isPermanent = false) =>
        GetOrCreateAsync<TextDocumentViewModel>(filePath, "Text", async doc =>
        {
            var blk = Font.SomeOrDefault(_settings.Current.TextControl);
            doc.TextFontFamily = new FontFamily(blk.Name!);
            doc.TextFontSize = blk.Size;
            
            doc.TextShowLineNumbers = _settings.Current.ShowLineNumbers;
            
            doc.CanDrag = !isPermanent;
            doc.CanClose = !isPermanent;
            
            doc.TextDocument = new TextDocument(
                await File.ReadAllTextAsync(filePath));
        });

    /// <summary> Opens hex tab </summary>
    /// <param name="filePath"></param>
    /// <param name="isPermanent">Can tab miss a move and close permissions</param>
    /// <returns></returns>
    private Task OpenHexAsync(string filePath, bool isPermanent = false) =>
        GetOrCreateAsync<HexDocumentViewModel>(filePath, "Hex", async doc =>
        {
            var blk = Font.SomeOrDefault(_settings.Current.HexControl);
            
            doc.HexFontFamily = new FontFamily(blk.Name!);
            doc.HexFontSize = blk.Size;

            doc.ShowOffsetColumn = _settings.Current.HexShowOffsetColumn;
            doc.ShowHexColumn = _settings.Current.HexShowHexColumn;
            doc.ShowBinaryColumn = _settings.Current.HexShowBinaryColumn;
            doc.ShowAsciiColumn = _settings.Current.HexShowAsciiColumn;
            doc.BytesPerLine = _settings.Current.HexBytesPerLine; // null => dynamic

            doc.CanClose = !isPermanent;
            doc.CanDrag = !isPermanent;

            var bytes = await File.ReadAllBytesAsync(filePath);
            doc.BinaryDocument = new DynamicBinaryDocument(bytes);
        });

    private Task OpenMarkdownAsync(string filePath, bool isPermanent = false) =>
        GetOrCreateAsync<MarkdownDocumentViewModel>(filePath, "Page",
            async doc =>
            {
                doc.CanDrag = !isPermanent;
                doc.CanClose = !isPermanent;

                doc.Content = await File.ReadAllTextAsync(filePath);
            });

    /// <summary>
    /// Opens a GraphDocumentViewModel tab in the document dock
    /// </summary>
    private Task OpenGraphAsync(string filePath, bool isPermanent = false)
    {
        var existing = _contentDock.VisibleDockables?
            .OfType<GraphDocumentViewModel>()
            .FirstOrDefault(d => string.Equals(d.FilePath, filePath, StringComparison.Ordinal));

        if (existing is not null)
        {
            _contentDock.ActiveDockable = existing;
            return Task.CompletedTask;
        }

        var doc = new GraphDocumentViewModel(filePath, this)
        {
            Id = Guid.NewGuid().ToString(),
            FilePath = filePath,
            CanFloat = false,
            Title = Path.GetFileName(filePath),
            CanClose = !isPermanent,
            CanDrag = !isPermanent,
        };

        _contentDock.AddDocument(doc);
        return Task.CompletedTask;
    }

    /// <summary>
    /// Applies a .fhl highlight overlay to the already-open hex tab of its source file,
    /// instead of opening a new tab. Falls back to opening the source if no tab is open.
    /// </summary>
    private Task OpenHighlightAsync(string filePath)
    {
        try
        {
            var bytes = File.ReadAllBytes(filePath);
            var container = FlowerHighlightSerializer.Deserialize(bytes);

            var target = _contentDock.VisibleDockables?
                .OfType<HexDocumentViewModel>()
                .FirstOrDefault(d => string.Equals(d.FilePath, container.source, StringComparison.OrdinalIgnoreCase));

            if (target is null)
            {
                if (File.Exists(container.source))
                    return OpenHexAsync(container.source, isPermanent: false);

                return Task.CompletedTask;
            }

            target.ApplyHighlight(container.highlight, Path.GetFileNameWithoutExtension(filePath));
            _contentDock.ActiveDockable = target;
        }
        catch (Exception ex)
        {
            _ = Console.Error.WriteLineAsync($"[OpenHighlightAsync] {ex.Message}");
        }

        return Task.CompletedTask;
    }

    private async Task<T> GetOrCreateAsync<T>(
        string filePath, string suffix, Func<T, Task> populate)
        where T : FileDocument, new()
    {
        var existing = _contentDock.VisibleDockables?
            .OfType<T>()
            .FirstOrDefault(d => string.Equals(d.FilePath, filePath, StringComparison.Ordinal));

        if (existing is not null)
            return existing;

        _factory.CreateDocument();
        // Exactly the same with decompiled IFactory::CreateDocument()
        // Returns the new Document() instance adopted for workspace host 
        var doc = new T
        {
            Id = Guid.NewGuid().ToString(),
            FilePath = filePath,
            CanFloat = false,
            TitleSuffix = suffix,
        };

        doc.RefreshTitle(Path.GetFileName(filePath));
        doc.FilePath = filePath;
        //doc.Context = doc;
        doc.CanFloat = false;

        await populate(doc);

        _contentDock.AddDocument(doc);
        return doc;
    }

    private void OnSettingsChanged()
    {
        var docs = _contentDock.VisibleDockables;
        if (docs is null)
            return;

        var current = _settings.Current;

        foreach (var doc in docs.OfType<HexDocumentViewModel>())
        {
            var hex = Font.SomeOrDefault(_settings.Current.HexControl);
            
            doc.HexFontFamily = new FontFamily(hex.Name!);
            doc.HexFontSize = hex.Size;

            doc.ShowOffsetColumn = current.HexShowOffsetColumn;
            doc.ShowHexColumn = current.HexShowHexColumn;
            doc.ShowBinaryColumn = current.HexShowBinaryColumn;
            doc.ShowAsciiColumn = current.HexShowAsciiColumn;
            doc.BytesPerLine = current.HexBytesPerLine; // null => dynamic
        }

        foreach (var doc in docs.OfType<TextDocumentViewModel>())
        {
            var text = current.TextControl;
            doc.TextFontFamily = new FontFamily(text?.Name ?? "Droid Sans Mono");
            doc.TextFontSize = text?.Size > 0 ? text.Size : 13;
            doc.TextShowLineNumbers = current.ShowLineNumbers;
        }
    }
}