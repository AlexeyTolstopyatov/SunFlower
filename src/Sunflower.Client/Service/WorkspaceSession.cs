//
// CoffeeLake (C) 2026-*
//
// WorkspaceSession bundles the per-workspace services (project + workspace + analysis)
// so every open workspace window/page gets its own isolated state. Only PluginService
// (the plugin registry) is shared across workspaces.
//

using System;

namespace Sunflower.Client.Service;

public sealed class WorkspaceSession : IDisposable
{
    public ProjectService ProjectService { get; } = new();
    public WorkspaceService WorkspaceService { get; }
    public PluginAnalysisService Analysis { get; }

    public WorkspaceSession(PluginService pluginService)
    {
        WorkspaceService = new WorkspaceService(pluginService, ProjectService);
        Analysis = new PluginAnalysisService(WorkspaceService, pluginService);
    }

    public void Dispose() => ProjectService.Dispose();
}