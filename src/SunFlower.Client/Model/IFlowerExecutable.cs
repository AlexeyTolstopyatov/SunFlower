// CoffeeLake (C) 2026-*
// 
// The IFlowerExecutable.cs represents possible extension for workspaces
// 
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using System.Threading.Tasks;
using Sunflower.Client.Service;
using SunFlower.Kernel.Services;

namespace Sunflower.Client.Model;

public interface IFlowerExecutable
{
    Task<PluginContentView> ExecuteFlowerAsync(FlowerData flower, string filePath, object[]? values = null);
}