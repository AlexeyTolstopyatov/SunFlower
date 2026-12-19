// CoffeeLake (C) 2026-*
// 
// The FlowerExecutable.cs represents extension of workspace host
// 
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using System.Threading.Tasks;
using Sunflower.Client.Service;
using Sunflower.Kernel.Services;

namespace Sunflower.Client.Model;

public sealed class FlowerExecutable(PluginAnalysisService analysis) : IFlowerExecutable
{
    public Task<PluginContentView> ExecuteFlowerAsync(FlowerData flower, string filePath, object[]? values = null)
    {
        return analysis.AnalyzeAndSaveAsync(flower, filePath, values);
    }
}