// CoffeeLake (C) 2026-*
// 
// The TextDocumentViewModel.cs represents <what?>
// 
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using System.IO;
using System.Threading.Tasks;
using Avalonia.Media;
using AvaloniaEdit.Document;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Sunflower.Client.ViewModel.Dock;

public partial class TextDocumentViewModel : FileDocument
{
    [ObservableProperty] private TextDocument? _textDocument;

    [ObservableProperty] private FontFamily? _textFontFamily;

    [ObservableProperty] private double _textFontSize;

    [ObservableProperty] private bool _textShowLineNumbers;

    partial void OnTextDocumentChanged(TextDocument? value)
    {
        if (value is not null)
            value.Changed += (_, _) => IsDirty = true;
    }

    public override async Task SaveAsync()
    {
        if (TextDocument is null)
            return;

        await File.WriteAllTextAsync(FilePath, TextDocument.Text);
        IsDirty = false;
    }
}