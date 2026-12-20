using System;
using Avalonia;

namespace Sunflower.Client;

internal class Program
{
    // Initialization code. Don't use any Avalonia, third-party APIs or any
    // SynchronizationContext-reliant code before AppMain is called: things aren't initialized
    // yet and stuff might break.
    [STAThread]
    public static void Main(string[] args)
    {
        BuildAvaloniaApp()
            .StartWithClassicDesktopLifetime(args);
    }

    // Avalonia configuration, don't remove; also used by visual designer.
    public static AppBuilder BuildAvaloniaApp()
    {
        var x11 = new X11PlatformOptions() 
        {
            OverlayPopups = true,
        };
        return AppBuilder.Configure<App>()
            .UsePlatformDetect()
            .With(x11)
            .WithInterFont()
            .LogToTrace();
    }
}