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
using SunFlower.Abstractions;
using SunFlower.Kernel.Services;

namespace Sunflower.Client.Service;

public class PluginContentView
{
    public string FilePath { get; set; } = string.Empty;
    public bool HasError { get; set; }
    public string? ErrorMessage { get; set; }
}

public class PluginAnalysisService(WorkspaceService workspaceService)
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
    public async Task<PluginContentView> AnalyzeAndSaveAsync(FlowerData flowerData, string? targetPath)
    {
        var project = workspaceService.CurrentProject;
        if (project == null)
            throw new InvalidOperationException("No project is open.");

        var workingDir = project.WorkingDirectory;
        var pluginName = flowerData.Instance.Name;
        
        var ext = string.IsNullOrEmpty(flowerData.Extension)
            ? ".bin"
            : $".{flowerData.Extension.TrimStart('.')}";

        var appliedPath = targetPath ?? project.OriginalBinaryPath ?? workspaceService.CurrentFilePath;
        if (string.IsNullOrEmpty(appliedPath))
            throw new InvalidOperationException("No target file is available to analyze.");
        
        Exception? exc = null;
        try
        {
            await flowerData.Instance.CreateAsync(appliedPath);
        }
        catch (Exception e)
        {
            exc = e;
        }

        if (flowerData.Kind == FlowerTarget.Graph)
        {
            // TODO: Graph render must handles in the render method 
            // Move into kernel!Services::FlowerData::render()
            byte[]? bytes = null;
            try
            {
                // give an original binary for what the graph binary is expected
                bytes = flowerData.RenderBinary(appliedPath);
                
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
        // If graph isn't handled correct, the next chain handle it safe
        string renderResult;
        try
        {
            renderResult = flowerData.render();
        }
        catch (Exception renderEx)
        {
            renderResult = $"# {pluginName}\n\n**Render Error:** {renderEx.Message}\n\n```\n{renderEx}\n```";
        }

        var content = exc is not null
            ? $"# {pluginName}\n\n**Error:** {exc.Message}\n\n```\n{exc}\n```"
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