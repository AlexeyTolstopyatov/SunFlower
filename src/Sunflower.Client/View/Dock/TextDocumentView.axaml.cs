using System;
using System.Collections.Generic;
using System.IO;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using AvaloniaEdit.TextMate;
using TextMateSharp.Grammars;

namespace Sunflower.Client.View.Dock;

public partial class TextDocumentView : UserControl
{
    /// <summary>
    /// Supported extension by given extension
    /// </summary>
    private static readonly Dictionary<string, string> ExtensionByExtension = new(StringComparer.OrdinalIgnoreCase)
    {
        { ".cpp",  ".cpp" },
        { ".cc",   ".cpp" },
        { ".cxx",  ".cpp" },
        { ".hpp",  ".cpp" },
        { ".hxx",  ".cpp" },
        { ".m",    ".m" },

        { ".lrp",  ".pas" },
        { ".drp",  ".pas" },
        
        { ".go.mod",  ".go" },
        
        { ".mjs",  ".js" },
        { ".cjs",  ".js" },
        { ".jsx",  ".js" },
        
        { ".tsx",  ".ts" },

        { ".jsonc", ".json" },

        { ".pyw",  ".py" },
        
        { ".R",    "R"},
        
        { ".hlsl",  ".hls" },
        { ".ini",  ".ini" },
        { ".cfg",  ".ini" },
        { ".conf", ".ini" },
        
        { ".rt",  ".rs" },

        { ".csh",  ".sh" },
        { ".fish",  ".sh" },
        { ".bash",  ".sh" },
        { ".ksh",  ".sh" },
        
        { ".bas",  ".vb"},
        { ".frm",  ".vb"},
        { ".cls",  ".vb"},
        { ".vb",   ".vb"},
        
        { ".xml",  ".xml" },
        { ".xsd",  ".XML" },
        { ".xsl",  ".XML" },
        { ".xslt", ".XML" },
        { ".xaml", ".XML" },
    };

   private static readonly Dictionary<string, string> ExternGrammarFileByExtension =
        new(StringComparer.OrdinalIgnoreCase)
        {
            [".asm"] = "intel.json",
            [".x86"] = "intel.json",
            [".arm"] = "arm.json",
            [".arm7"] = "arm.json"
        };

    private RegistryOptions? _registryOptions;
    private TextMate.Installation? _installation;

    public TextDocumentView()
    {
        InitializeComponent();
        Loaded += OnLoaded;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        InstallGrammar();
    }

    private void OnEditorThemeChanged(object? sender, ThemeName variant)
    {
        _registryOptions = new RegistryOptions(variant);
        _installation?.SetTheme(_registryOptions.LoadTheme(variant));
    }

    private void InstallGrammar()
    {
        var filePath = (DataContext as ViewModel.Dock.FileDocument)?.FilePath;
        if (string.IsNullOrEmpty(filePath))
            return;

        _installation?.Dispose();
        _registryOptions = new RegistryOptions(App.ThemeService.TextEditorVariant);
        _installation = Editor.InstallTextMate(_registryOptions);

        var ext = Path.GetExtension(filePath);
        if (string.IsNullOrEmpty(ext))
            return;

        var language = _registryOptions.GetLanguageByExtension(ext);
        if (language is null)
        {
            ExtensionByExtension.TryGetValue(ext, out var aaa);
            ext = aaa ?? ext;
        }
        
        if (language is not null)
        {
            var scope = _registryOptions.GetScopeByLanguageId(language.Id);
            if (!string.IsNullOrEmpty(scope))
            {
                _installation.SetGrammar(scope);
                return;
            }
        }
        
        // Extern grammar by file extension
        
        if (!ExternGrammarFileByExtension.TryGetValue(ext, out var fileName)) 
            return;
        
        var grammarFile = Path.Combine(AppContext.BaseDirectory, "Grammar", fileName);
        if (File.Exists(grammarFile))
            _installation.SetGrammarFile(grammarFile);
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        App.ThemeService.EditorChanged += OnEditorThemeChanged;
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        App.ThemeService.EditorChanged -= OnEditorThemeChanged;
        _installation?.Dispose();
        _installation = null;
        base.OnDetachedFromVisualTree(e);
    }
}