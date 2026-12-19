// CoffeeLake (C) 2026-*
// 
// The EdgeViewModel.cs represents <what?>
// 
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

namespace Sunflower.Client.ViewModel.Dock.Graph;

public class EdgeViewModel
{
    public string Source { get; init; } = "";
    public string Target { get; init; } = "";
    public string? Label { get; init; }
    public string StyleHint { get; init; } = "";

    public double[] DashArray => StyleHint switch
    {
        "data_ref" => [4, 2],
        "inherit"  => [1, 3],
        _           => []
    };
}