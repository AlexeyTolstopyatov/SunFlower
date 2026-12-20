// CoffeeLake (C) 2026-*
//
// WorkspaceWindow container for the workspace view.
// ViewModel opens it via a service, not by creating a Window directly.
//

using System;
using System.Linq;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Styling;
using Sunflower.Client.Model;
using Sunflower.Client.Service;
using Sunflower.Client.ViewModel;

namespace Sunflower.Client.View;

public partial class WorkspaceWindow : Window
{
    private readonly Animation _dialogCloseAnimation;
    private readonly Animation _dialogOpenAnimation;
    private readonly SettingsService _settingsService;
    private IDisposable? _regionBrushBinding;

    public WorkspaceWindow(SettingsService settingsService)
    {
        InitializeComponent();
        _settingsService = settingsService;
        ApplyWindowChrome();
        DialogService = new DialogService(this);
        _dialogOpenAnimation = new Animation
        {
            Duration = TimeSpan.FromSeconds(0.1),
            Children =
            {
                new KeyFrame
                {
                    Setters =
                    {
                        new Setter(ScaleTransform.ScaleXProperty, 0.0),
                        new Setter(ScaleTransform.ScaleYProperty, 0.0)
                    },
                    KeyTime = TimeSpan.FromSeconds(0)
                },
                new KeyFrame
                {
                    Setters =
                    {
                        new Setter(ScaleTransform.ScaleXProperty, 1.0),
                        new Setter(ScaleTransform.ScaleYProperty, 1.0)
                    },
                    KeyTime = TimeSpan.FromSeconds(0.1)
                }
            }
        };
        _dialogCloseAnimation = new Animation
        {
            Duration = TimeSpan.FromSeconds(0.3),
            Children =
            {
                new KeyFrame
                {
                    Setters =
                    {
                        new Setter(ScaleTransform.ScaleYProperty, 1.0),
                        new Setter(ScaleTransform.ScaleXProperty, 1.0)
                    }
                },
                new KeyFrame
                {
                    Setters =
                    {
                        new Setter(ScaleTransform.ScaleYProperty, 0.0),
                        new Setter(ScaleTransform.ScaleXProperty, 0.0)
                    }
                }
            }
        };

        // Apply the command palette hotkey from settings (default Ctrl+Shift+P).
        UpdateCommandPaletteHotkey();

        // Re-apply when the user changes settings live (hotkey + window chrome).
        _settingsService.SettingsChanged += UpdateCommandPaletteHotkey;
        _settingsService.SettingsChanged += ApplyWindowChrome;
    }
    
    /// <summary>
    ///     Applies the backdrop material and client-area chrome hint from settings.
    ///     Must run before the window is shown.
    /// </summary>
    private void ApplyWindowChrome()
    {
        TransparencyLevelHint = _settingsService.Current.Backdrop switch
        {
            WindowBackdrop.Mica => new[] { WindowTransparencyLevel.Mica },
            WindowBackdrop.Acrylic => new[] { WindowTransparencyLevel.AcrylicBlur },
            WindowBackdrop.Blur => new[] { WindowTransparencyLevel.Blur },
            _ => new[] { WindowTransparencyLevel.None },
        };

        // None -> theme's RegionBrush (kept as a dynamic resource so it follows
        // theme changes); any material -> transparent so it shows through.
        _regionBrushBinding?.Dispose();
        _regionBrushBinding = null;

        if (_settingsService.Current.Backdrop == WindowBackdrop.None)
        {
            _regionBrushBinding = Bind(BackgroundProperty,
                new DynamicResourceExtension("RegionBrush"));
        }
        else
        {
            Background = Brushes.Transparent;
        }
        
        ExtendClientAreaToDecorationsHint = _settingsService.Current.ExtendClientArea;
        
        //UpdateLayout();
    }

    public DialogService DialogService { get; }

    private bool IsDialogAnimationEnabled => _settingsService.Current.DialogAnimationEnabled;

    /// <summary>
    ///     Parses the command palette hotkey from settings and applies it as a KeyBinding.
    /// </summary>
    private KeyBinding? _paletteKeyBinding;

    private void UpdateCommandPaletteHotkey()
    {
        if (_paletteKeyBinding is not null)
        {
            RootGrid.KeyBindings.Remove(_paletteKeyBinding);
            _paletteKeyBinding = null;
        }

        var hotkey = _settingsService.Current.CommandPaletteHotkey;
        var gesture = ParseKeyGesture(hotkey);
        if (gesture is null)
            return;

        if (DataContext is not DockWorkspaceViewModel vm /* || vm.BuildCommandPaletteCommand is null*/)
            return;

        _paletteKeyBinding = new KeyBinding
        {
            Gesture = gesture,
            Command = vm.BuildCommandPaletteCommand
        };

        RootGrid.KeyBindings.Add(_paletteKeyBinding);
    }

    private static KeyGesture? ParseKeyGesture(string hotkey)
    {
        if (string.IsNullOrWhiteSpace(hotkey))
            return null;

        var parts = hotkey.Split('+', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (parts.Length == 0)
            return null;

        var modifiers = KeyModifiers.None;
        var key = Key.None;

        foreach (var part in parts)
        {
            var p = part.Trim();
            if (p.Equals("ctrl", StringComparison.OrdinalIgnoreCase))
                modifiers |= KeyModifiers.Control;
            else if (p.Equals("shift", StringComparison.OrdinalIgnoreCase))
                modifiers |= KeyModifiers.Shift;
            else if (p.Equals("alt", StringComparison.OrdinalIgnoreCase))
                modifiers |= KeyModifiers.Alt;
            else if (p.Equals("win", StringComparison.OrdinalIgnoreCase))
                modifiers |= KeyModifiers.Meta;
            else if (Enum.TryParse<Key>(p, true, out var parsedKey))
                key = parsedKey;
        }

        return key == Key.None 
            ? null 
            : new KeyGesture(key, modifiers);
    }
    
    private void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        // Clean up project when window is closed
        if (DataContext is DockWorkspaceViewModel)
        {
            // The ViewModel shouldn't know about Window closing,
            // -> handle cleanup here via the service.
            // MainWindow handles the send dialog on app exit.
        }
        
        _settingsService.SettingsChanged -= UpdateCommandPaletteHotkey;
        _settingsService.SettingsChanged -= ApplyWindowChrome;
        _regionBrushBinding?.Dispose();
    }

    private void DialogContainerClosed(object? sender, EventArgs e)
    {
        if (IsDialogAnimationEnabled)
            _dialogCloseAnimation.RunAsync(DialogPresenter);
        
        DialogLayer.IsVisible = false;
    }
    
    private void DialogContainerOpened(object? sender, EventArgs e)
    {
        DialogLayer.IsVisible = true;
        
        if (IsDialogAnimationEnabled)
            _dialogOpenAnimation.RunAsync(DialogPresenter);
    }

    private void DialogPresenterSizeChanged(object? sender, SizeChangedEventArgs e)
    {
        // _dialogOpenAnimation.RunAsync(DialogPresenter);
    }

    protected override void OnDataContextChanged(EventArgs e)
    {
        base.OnDataContextChanged(e);
        UpdateCommandPaletteHotkey();
        PopulateFlowersMenu();
    }

    /// <summary>
    ///     Fills the "Flowers" native submenu with the available plugin assemblies.
    /// </summary>
    private void PopulateFlowersMenu()
    {
        if (DataContext is not DockWorkspaceViewModel vm)
            return;

        var menu = NativeMenu.GetMenu(this);
        if (menu is null)
            return;

        var flowersItem = menu.Items.OfType<NativeMenuItem>().FirstOrDefault(i => i.Header == "Flowers");
        if (flowersItem?.Menu is not {} flowersMenu)
            return;

        flowersMenu.Items.Clear();
        foreach (var flower in vm.Flowers)
        {
            flowersMenu.Items.Add(new NativeMenuItem
            {
                Header = flower.Instance.Name,
                Command = vm.ExecuteFlowerCommand,
                CommandParameter = flower
            });
        }
    }

    private void InputElement_OnPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            BeginMoveDrag(e);
        }
    }
}