// CoffeeLake (C) 2026-*
// 
// The FileDocument.cs represents <what?>
// 
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using System.Threading.Tasks;
using CommunityToolkit.Mvvm.ComponentModel;
using Dock.Model.Controls;
using Document = Dock.Model.Mvvm.Controls.Document;

namespace Sunflower.Client.ViewModel.Dock;

public abstract partial class FileDocument : Document, IDocument
{
    public string FilePath { get; set; } = "";

    /// <summary>Suffix shown in the tab title, e.g. "Hex" or "Text".</summary>
    public string TitleSuffix { get; set; } = "";

    [ObservableProperty] private bool _isDirty;

    private string _baseTitle = "";

    /// <summary>Writes the in-memory document content back to <see cref="FilePath"/>.</summary>
    public virtual Task SaveAsync() => Task.CompletedTask;

    /// <summary>Rebuilds the tab title from a file name, preserving the dirty marker.</summary>
    public void RefreshTitle(string fileName)
    {
        _baseTitle = string.IsNullOrEmpty(TitleSuffix)
            ? fileName
            : $"{fileName} [{TitleSuffix}]";
        Title = IsDirty ? _baseTitle + " *" : _baseTitle;
    }

    partial void OnIsDirtyChanged(bool value)
    {
        Title = value ? _baseTitle + " *" : _baseTitle;
    }
}