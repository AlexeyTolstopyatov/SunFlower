// CoffeeLake (C) 2026-*
//
// Code-behind for the Project Explorer: wires drag & drop so a node can be
// moved into a folder by dropping it on top of that folder.
//
// @local_machine: atvlg
// @creator: atolstopyatov2017@vk.com

using System;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Sunflower.Client.ViewModel;
using Sunflower.Client.ViewModel.Dock;

namespace Sunflower.Client.View.Dock;

public partial class ExplorerDocumentView : UserControl
{
    private const double DragThreshold = 4.0;

    private Point _dragStart;
    private ProjectFileViewModel? _dragCandidate;
    private ProjectFileViewModel? _activeDragSource;

    public ExplorerDocumentView()
    {
        InitializeComponent();
    }

    private void OnItemPointerPressed(object? sender, PointerPressedEventArgs e)
    {
        if (sender is not Control { DataContext: ProjectFileViewModel node })
            return;

        if (e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _dragStart = e.GetPosition(this);
            _dragCandidate = node;
        }
        else
        {
            _dragCandidate = null;
        }
    }

    private async void OnItemPointerMoved(object? sender, PointerEventArgs e)
    {
        if (_dragCandidate is null)
            return;

        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
        {
            _dragCandidate = null;
            return;
        }

        var position = e.GetPosition(this);
        if (Math.Abs(position.X - _dragStart.X) < DragThreshold
            && Math.Abs(position.Y - _dragStart.Y) < DragThreshold)
            return;

        var source = _dragCandidate;
        _dragCandidate = null;

        var data = new DataTransfer();
        var item = new DataTransferItem();
        item.SetText(source.RelativePath);
        data.Add(item);

        _activeDragSource = source;
        try
        {
            await DragDrop.DoDragDropAsync(e, data, DragDropEffects.Move);
        }
        finally
        {
            _activeDragSource = null;
        }
    }

    private void OnItemDragOver(object? sender, DragEventArgs e)
    {
        var isFolder = sender is Control { DataContext: ProjectFileViewModel { IsDirectory: true } };
        e.DragEffects = isFolder && _activeDragSource is not null ? DragDropEffects.Move : DragDropEffects.None;
    }

    private async void OnItemDrop(object? sender, DragEventArgs e)
    {
        if (sender is not Control { DataContext: ProjectFileViewModel { IsDirectory: true } target })
            return;

        if (DataContext is not ExplorerDocumentViewModel vm)
            return;

        if (_activeDragSource is null)
            return;

        await vm.MoveIntoAsync(_activeDragSource, target);
    }
}