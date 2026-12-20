using System;
using System.IO;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using Sunflower.Client.Model;
using Sunflower.Client.Service;
using Sunflower.Client.View;
using Sunflower.Client.ViewModel;

namespace Sunflower.Client;

public class App : Application
{
    public static PluginService PluginService { get; } = new();
    private static RecentFilesService RecentFilesService { get; } = new();
    private static SettingsService SettingsService { get; } = new();
    private static WindowService WindowService { get; } = new(SettingsService);
    public static ThemeService ThemeService { get; private set; } = new();

    public static SolidColorBrush? WorkspaceBrush;
    
    /// <summary>
    /// First registered monotyped font in operating system.
    /// This field updates at Initialize method.
    /// </summary>
    public static readonly Font DefaultFontBlock = new(
        MonospaceFontExtension.Get(),
        13.0
    );
    
    public override void Initialize()
    {
        AvaloniaXamlLoader.Load(this);
    }

    public override void OnFrameworkInitializationCompleted()
    {
        Console.ForegroundColor = ConsoleColor.Green;
        
        if (IsFileSystemSecured(out var s))
        {
            Console.ForegroundColor = ConsoleColor.Magenta;
            Console.WriteLine(
                $"File System entry \"{s}\" is read-only or doesn't exists. Make it with read-write permissions or create new.");
            
            Console.ResetColor();
            Environment.Exit(-1);
            return;
        }
        
        Console.WriteLine("File System Object check was passed");

        // All children (windows in the App collection) must change theme by request
        ThemeService = new ThemeService();
        ThemeService.ThemeChanged += variant => { RequestedThemeVariant = variant; };

        var mainViewModel = new MainWindowViewModel(
            PluginService,
            RecentFilesService,
            WindowService,
            SettingsService,
            ThemeService
        );
        
        Console.WriteLine("Settings callbacks was set");
        
        // Show the main window first, then initialize plugins/recent files in the
        // background so the UI thread stays responsive during startup.
        _ = InitializeWhenReadyAsync(mainViewModel);

        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            desktop.MainWindow = new MainWindow
            {
                DataContext = mainViewModel
            };

            desktop.Exit += async (_, _) => { await mainViewModel.OnApplicationExitAsync(); };
        }
        
        Console.ResetColor();
        
        base.OnFrameworkInitializationCompleted();
    }

    /// <summary>
    ///     Runs startup initialization in the background. The window is already visible,
    ///     and heavy plugin activation is offloaded to the thread pool by PluginService,
    ///     so this never blocks the UI thread. Exceptions are caught instead of being lost.
    /// </summary>
    private static async Task InitializeWhenReadyAsync(MainWindowViewModel mainViewModel)
    {
        try
        {
            await mainViewModel.InitializeAsync();
        }
        catch (Exception ex)
        {
            Console.WriteLine($"Window init failed: {ex}");
        }
    }

    /// <summary>
    ///     Necessary files which stores in the root already is recent files collection
    ///     This is a little but important file.
    /// </summary>
    /// <returns></returns>
    private static bool IsFileSystemSecured(out string reason)
    {
        var registry = new FileInfo(Path.Combine(AppContext.BaseDirectory, "Registry", "recent.json"));
        var settings = new FileInfo(Path.Combine(AppContext.BaseDirectory, "Registry", "settings.json"));
        var ctx = new DirectoryInfo(AppContext.BaseDirectory);
        reason = string.Empty;

        if (!registry.Exists || registry.IsReadOnly)
        {
            reason = "[Registry/recent.json]";
            return true;
        }

        if (!settings.Exists || settings.IsReadOnly)
        {
            reason = "[Registry/settings.json]";
            return true;
        }
        
        return false;
    }
}