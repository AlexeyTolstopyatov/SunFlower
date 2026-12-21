using System;
using System.Collections.Generic;
using System.Linq;
using Avalonia;

namespace Sunflower.Client;

internal class Program
{
    private const string X11RenderingMode = "sf_x11render_type";

    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Length > 0 && args.First() == "help")
        {
            Console.WriteLine($@"
[{X11RenderingMode}] environment variable
    0 -> Use software rendering mode
    1 -> Use GLX only
    2 -> Use EGL only
    3 -> Use Vulkan
    _ -> Use GLX priority (GLX, EGL, Vulkan)

");
            return;
        }
        
        BuildAvaloniaApp()
            .StartWithClassicDesktopLifetime(args);
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
    {
        var isExists = nuint.TryParse(Environment.GetEnvironmentVariable(X11RenderingMode), out var ordinal);
        List<X11RenderingMode> renderingMode;
        
        if (!isExists)
            renderingMode = [Avalonia.X11RenderingMode.Glx, Avalonia.X11RenderingMode.Egl, Avalonia.X11RenderingMode.Vulkan];
        else
            renderingMode = ordinal switch
            {
                0 => [ Avalonia.X11RenderingMode.Software ],
                1 => [ Avalonia.X11RenderingMode.Glx ],
                2 => [ Avalonia.X11RenderingMode.Egl ],
                3 => [ Avalonia.X11RenderingMode.Vulkan ],
                _ => [ Avalonia.X11RenderingMode.Glx, Avalonia.X11RenderingMode.Egl, Avalonia.X11RenderingMode.Vulkan ]
            };
        
        var x11 = new X11PlatformOptions() 
        {
            OverlayPopups = true,
            RenderingMode = renderingMode 
        };
        return AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(x11)
            .WithInterFont()
            .LogToTrace();
    }
}