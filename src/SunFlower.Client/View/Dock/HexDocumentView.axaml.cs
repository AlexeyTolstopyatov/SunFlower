using Avalonia.Controls;
using Avalonia.Interactivity;
using Sunflower.Client.ViewModel.Dock;

namespace Sunflower.Client.View.Dock;

public partial class HexDocumentView : UserControl
{
    public HexDocumentView()
    {
        InitializeComponent();

        Loaded += OnLoaded;
    }

    private void OnLoaded(object? sender, RoutedEventArgs e)
    {
        if (DataContext is HexDocumentViewModel vm)
        {
            vm.Editor = Editor;

            // Apply pending bytes-per-line (fixed or dynamic) now that the editor exists.
            Editor.HexView.BytesPerLine = vm.BytesPerLine;

            // Wire the byte highlighter that paints highlight overlays.
            vm.AttachHighlighter();
        }
    }
}