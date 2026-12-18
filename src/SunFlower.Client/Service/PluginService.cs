//
// CoffeeLake (C) 2026-*
//
// PluginService is a singleton service that initializes all flowers
// once at application startup.
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using Sunflower.Abstractions;
using Sunflower.Kernel.Services;

namespace Sunflower.Client.Service;

public class PluginService
{
    private readonly FlowerManager _manager;

    /// <summary>
    ///     FlowerCollection that were loaded at initialization (metadata + interfaces).
    /// </summary>
    private List<FlowerData>? _loaded;

    public PluginService()
    {
        _manager = FlowerManager.CreateInstance();
        _loaded = null;
        IsInitialized = false;
    }

    /// <summary>
    ///     Get all loaded flowers metadata.
    /// </summary>
    public IReadOnlyList<FlowerData> FlowerCollection =>
        _loaded ?? throw new InvalidOperationException(
            "PluginService not initialized. Call ActivateAsync() first.");

    /// <summary>
    ///     Whether all plugins have been loaded. Until this is <c>true</c>,
    ///     <see cref="FlowerCollection" /> is not available and throws.
    ///     Use this to guard access during startup (see RecentFilesViewModel).
    /// </summary>
    public bool IsInitialized { get; private set; }

    public string[] KernelMessages => _manager.Messages.ToArray();

    /// <summary>
    ///     ActivateAsync all plugins. Call once at application startup.
    ///     Plugin activation (Text.LoadFrom, reflection, Activator.CreateInstance) is CPU-bound
    ///     and F#'s <c>task {}</c> builder runs its synchronous body on the calling thread,
    ///     so the whole pipeline must be offloaded to the thread pool to keep the UI responsive.
    /// </summary>
    public async Task ActivateAsync()
    {
        if (IsInitialized)
            return;

        var pluginsDirectory = Path.Combine(AppContext.BaseDirectory, "Plugins");

        if (!Directory.Exists(pluginsDirectory))
        {
            _loaded = [];
            IsInitialized = true;
            return;
        }

        await _manager.ActivateAllAsync();

        _loaded = _manager.LoadedFlowers.ToList();

        IsInitialized = true;
    }

    /// <summary>
    ///     Clears all kernel messages (e.g. when opening a new project/file).
    /// </summary>
    public void ClearKernelMessages()
    {
        _manager.Messages.Clear();
    }

    /// <summary>
    ///     Runs all plugins (or a single named one) against a single-file context.
    ///     Does NOT reinitialize plugins — uses cached instances.
    /// </summary>
    public async Task AnalyzeAsync(string filePath, [Optional] string? flowerName)
    {
        if (!IsInitialized)
            throw new InvalidOperationException("PluginService not initialized.");

        if (!File.Exists(filePath))
            throw new FileNotFoundException("Target file not found.", filePath);

        var context = BuildSingleFileContext(filePath);

        if (flowerName is null)
            await _manager.InitializeAllWithContextAsync(context);
        else
            await _manager.CallWithContextAsync(flowerName, context);
    }

    /// <summary>
    ///     Runs a single flower against an explicit context. The kernel resolves the
    ///     flower's declared parameters against the context and invokes its entry point.
    /// </summary>
    public async Task RunAsync(FlowerData flower, FlowerContext context)
    {
        await _manager.CallWithContextAsync(flower.Instance.Name, context);
    }

    /// <summary>
    ///     Runs a single flower with explicit positional argument values against a context.
    ///     This is the seam the client input dialog binds to.
    /// </summary>
    public async Task RunAsync(FlowerData flower, FlowerContext context, object[] values)
    {
        await _manager.CallWithArgsAsync(flower.Instance.Name, context, values);
    }

    /// <summary>
    ///     Runs every loaded flower against an explicit context.
    /// </summary>
    public async Task RunAllAsync(FlowerContext context)
    {
        await _manager.InitializeAllWithContextAsync(context);
    }

    private static FlowerContext BuildSingleFileContext(string path)
    {
        var source = new FlowerSource("image", path, FlowerSourceKind.File, path, typeof(string));
        return FlowerContext.Create(new[] { source }, "image");
    }

    /// <summary>
    ///     Get compatibility info for all installed plugins.
    /// </summary>
    public IReadOnlyList<FlowerVersionInfo> GetVersionInfo()
    {
        return FlowerCompatibility
            .GetForAllList()
            .AsReadOnly();
    }
}