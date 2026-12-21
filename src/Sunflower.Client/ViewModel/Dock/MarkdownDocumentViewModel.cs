// CoffeeLake (C) 2026-*
// 
// The MarkdownDocumentViewModel.cs represents <what?>
// 
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using System.IO;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Sunflower.Client.ViewModel.Dock;

public partial class MarkdownDocumentViewModel : FileDocument
{
    [ObservableProperty] private string? _content;

    public override async Task SaveAsync()
    {
        if (Content is null)
            return;

        await File.WriteAllTextAsync(FilePath, Content);
        IsDirty = false;
    }
}