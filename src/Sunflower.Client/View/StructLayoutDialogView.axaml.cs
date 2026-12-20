// CoffeeLake (C) 2026-*
//
// The StructLayoutDialogView.axaml.cs represents the view of the Struct Layout dialog.
// The dialog reinterprets a selected range of bytes as a packed struct described
// by a JSONC template ("Flower Notation" manifest).
//
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using Avalonia.Controls;
using AvaloniaEdit.TextMate;
using TextMateSharp.Grammars;

namespace Sunflower.Client.View;

public partial class StructLayoutDialogView : UserControl
{
    public StructLayoutDialogView()
    {
        InitializeComponent();
        var registryOptions = new RegistryOptions(App.ThemeService.TextEditorVariant);
        var tm = TemplateTextBox.InstallTextMate(registryOptions);

        var language = registryOptions.GetLanguageByExtension(".jsonc")
                       ?? registryOptions.GetLanguageByExtension(".json");

        if (language is not null)
        {
            var scopeName = registryOptions.GetScopeByLanguageId(language.Id);
            tm.SetGrammar(scopeName);
        }
        TemplateTextBox.UpdateLayout();
    }
}