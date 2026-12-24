// CoffeeLake (C) 2026-*
// 
// The IWorkspaceHost.cs represents a public API of workspace host
// 
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using System;
using System.Threading.Tasks;
using Sunflower.Kernel.Services;

namespace Sunflower.Client.Model;

public interface IWorkspaceHost
{
    /// <summary>
    ///     Opens file in the most matching view
    /// </summary>
    /// <param name="filePath">file path</param>
    /// <param name="isPermanent">Have tab missed close/drag rights</param>
    Task OpenAsync(string filePath, bool isPermanent = false);

    /// <summary>
    ///     Executes flower plugin for a target file
    /// </summary>
    Task<string?> ExecuteFlowerAsync(FlowerData flower, string filePath, object[]? values = null);

    /// <summary> that working set is changed </summary>
    event EventHandler? OpenedDocumentsChanged;

    Task JumpToOffsetAsync(ulong offset);
    Task SelectBytesAsync(ulong count);
    /// <summary>Writes the open tab's in-memory content to disk for the given file path.</summary>
    Task SaveDocumentAsync(string filePath);

    /// <summary>Repoints an open tab after its file was moved/renamed on disk.</summary>
    void UpdateDocumentPath(string oldFullPath, string newFullPath);
}