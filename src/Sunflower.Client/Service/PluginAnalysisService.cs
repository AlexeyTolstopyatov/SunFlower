//
// CoffeeLake (C) 2026-*
//
// PluginAnalysisService runs a specific plugin on the opened file,
// writes the result to the project working directory as a file,
// and returns metadata about what view was created.
//

using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using Sunflower.Abstractions;
using Sunflower.Kernel.Services;

namespace Sunflower.Client.Service;

public class PluginContentView
{
    public string FilePath { get; set; } = string.Empty;
    public bool HasError { get; set; }
    public string? ErrorMessage { get; set; }
}

public class PluginAnalysisService(WorkspaceService workspaceService, PluginService pluginService)
{
    /// <summary>
    ///     Run a specific plugin on a given project file, write the result to the project dir.
    ///     The result file is named after the file it was applied to,
    ///     following the convention: <c>&lt;targetFileName&gt;_&lt;pluginName&gt;</c>
    ///     (e.g. applying the plugin to "explorer.exe" gives "explorer_Sunflower.Pe.md").
    ///     Fix: clears stale results before Main() so Text-plugins don't
    ///     accumulate output from previous file runs.
    /// </summary>
    /// <param name="flowerData">The plugin to run</param>
    /// <param name="targetPath">
    ///     Path of the project file the plugin is applied to. When null, falls back
    ///     to the original binary of the current project (or the opened file).
    /// </param>
    public async Task<PluginContentView> AnalyzeAndSaveAsync(FlowerData flowerData, string? targetPath, object[]? values = null)
    {
        var project = workspaceService.CurrentProject;
        if (project == null)
            throw new InvalidOperationException("No project is open.");

        var workingDir = project.WorkingDirectory;
        var pluginName = flowerData.Instance.Name;
        
        var ext = string.IsNullOrEmpty(flowerData.Extension)
            ? (flowerData.Kind == FlowerTarget.Highlight ? ".fhl" : ".bin")
            : $".{flowerData.Extension.TrimStart('.')}";

        var appliedPath = targetPath ?? project.OriginalBinaryPath ?? workspaceService.CurrentFilePath;
        if (string.IsNullOrEmpty(appliedPath))
            throw new InvalidOperationException("No target file is available to analyze.");

        var context = workspaceService.BuildContext(appliedPath);

        Exception? exc = null;
        try
        {
            if (values is null)
                await pluginService.RunAsync(flowerData, context);
            else
                await pluginService.RunAsync(flowerData, context, values);
        }
        catch (Exception e)
        {
            exc = e;
        }

        // The kernel routes per-flower invocation errors into its message log rather
        // than throwing, so surface the most recent failure for this flower here.
        if (exc is null)
        {
            var failure = pluginService.KernelMessages
                .FirstOrDefault(m => m.StartsWith($"Flower Error: {pluginName}", StringComparison.Ordinal));
            if (failure is not null)
                exc = new InvalidOperationException(failure);
        }

        if (flowerData.Kind == FlowerTarget.Graph)
        {
            // Move into kernel!Services::FlowerData::render()
            byte[]? bytes = null;
            try
            {
                // give an original binary for what the graph binary is expected
                bytes = await Task.Run(() => flowerData.RenderFlowerGraphBinary(appliedPath));
                
                var targetName = Path.GetFileNameWithoutExtension(appliedPath);
                var safeName = $"{EraseInvalidCharacters(targetName)}_{EraseInvalidCharacters(pluginName)}{ext}";
                var emitPath = Path.Combine(workingDir, safeName);
                
                await File.WriteAllBytesAsync(emitPath, bytes);
                project.IsDirty = true;

                return new PluginContentView
                {
                    FilePath = emitPath,
                    HasError = exc is not null,
                    ErrorMessage = exc?.Message
                };
            }
            catch
            {
                Console.WriteLine($"[{nameof(AnalyzeAndSaveAsync)}]: Transitioning to the next handler...");
            }
        }
        if (flowerData.Kind == FlowerTarget.Highlight)
        {
            byte[]? bytes = null;
            try
            {
                bytes = await Task.Run(() => flowerData.RenderHighlightBinary(appliedPath));

                var targetName = Path.GetFileNameWithoutExtension(appliedPath);
                var safeName = $"{EraseInvalidCharacters(targetName)}_{EraseInvalidCharacters(pluginName)}{ext}";
                var emitPath = Path.Combine(workingDir, safeName);

                await File.WriteAllBytesAsync(emitPath, bytes);
                project.IsDirty = true;

                return new PluginContentView
                {
                    FilePath = emitPath,
                    HasError = exc is not null,
                    ErrorMessage = exc?.Message
                };
            }
            catch
            {
                Console.WriteLine($"[{nameof(AnalyzeAndSaveAsync)}]: Highlight render failed, falling back...");
            }
        }
        // A converter-only plugin (no [Seed] output) produces no report; skip the file.
        if (exc is null && !flowerData.EnumerateFlowerSeeds().Any())
        {
            return new PluginContentView
            {
                FilePath = string.Empty,
                HasError = false,
                ErrorMessage = null
            };
        }

        // If graph isn't handled correct, the next chain handle it safe
        string renderResult;
        try
        {
            renderResult = await Task.Run(() => flowerData.render());
        }
        catch (Exception renderEx)
        {
            renderResult = $"# {pluginName}\anyNumber\anyNumber**Render Error:** {renderEx.Message}\anyNumber\anyNumber```\anyNumber{renderEx}\anyNumber```";
        }

        var content = exc is not null
            ? $"# {pluginName}\anyNumber\anyNumber**Error:** {exc.Message}\anyNumber\anyNumber```\anyNumber{exc}\anyNumber```"
            : renderResult;

        // Write content to a file named after the analyzed target,
        // so results never collide when a plugin is applied to several files.
        var targetBaseName = Path.GetFileNameWithoutExtension(appliedPath);
        var safeFileName = $"{EraseInvalidCharacters(targetBaseName)}_{EraseInvalidCharacters(pluginName)}{ext}";
        var filePath = Path.Combine(workingDir, safeFileName);
        await File.WriteAllTextAsync(filePath, content);

        project.IsDirty = true;

        return new PluginContentView
        {
            FilePath = filePath,
            HasError = exc is not null,
            ErrorMessage = exc?.Message, // null reference?
        };
    }

    private static string EraseInvalidCharacters(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        return invalid.Aggregate(name, (current, c) => current.Replace(c, '_'));
    }
}