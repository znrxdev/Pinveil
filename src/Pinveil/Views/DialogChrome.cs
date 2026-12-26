using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace Pinveil.Views;

public sealed class DialogChrome : ContentControl
{
    private Border? _titleBar;
    private Button? _closeButton;
    private Window? _dragWindow;
    private PixelPoint _grabOffset;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        if (_titleBar is not null)
        {
            _titleBar.PointerPressed -= BeginDrag;
            _titleBar.PointerMoved -= MoveDialog;
            _titleBar.PointerReleased -= EndDrag;
            _titleBar.PointerCaptureLost -= CancelDrag;
        }
        _dragWindow = null;
        if (_closeButton is not null) _closeButton.Click -= CloseDialog;
        base.OnApplyTemplate(e);
        _titleBar = e.NameScope.Find<Border>("PART_TitleBar");
        _closeButton = e.NameScope.Find<Button>("PART_CloseButton");
        if (_titleBar is not null)
        {
            _titleBar.PointerPressed += BeginDrag;
            _titleBar.PointerMoved += MoveDialog;
            _titleBar.PointerReleased += EndDrag;
            _titleBar.PointerCaptureLost += CancelDrag;
        }
        if (_closeButton is not null) _closeButton.Click += CloseDialog;
    }

    private void BeginDrag(object? sender, PointerPressedEventArgs e)
    {
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed ||
            TopLevel.GetTopLevel(this) is not Window window) return;

        // La captura mantiene el arrastre fuera del encabezado. El agarre se
        // guarda en píxeles de pantalla, sin acumular deltas en unidades lógicas.
        var point = window.PointToScreen(e.GetPosition(window));
        _grabOffset = new PixelPoint(point.X - window.Position.X, point.Y - window.Position.Y);
        _dragWindow = window;
        e.Pointer.Capture(_titleBar);
        e.Handled = true;
    }

    private void MoveDialog(object? sender, PointerEventArgs e)
    {
        if (_dragWindow is not { } window || e.Pointer.Captured != _titleBar) return;
        var point = window.PointToScreen(e.GetPosition(window));
        window.Position = new PixelPoint(point.X - _grabOffset.X, point.Y - _grabOffset.Y);
        e.Handled = true;
    }

    private void EndDrag(object? sender, PointerReleasedEventArgs e)
    {
        if (_dragWindow is null || e.InitialPressMouseButton != MouseButton.Left) return;
        _dragWindow = null;
        e.Pointer.Capture(null);
        e.Handled = true;
    }

    private void CancelDrag(object? sender, PointerCaptureLostEventArgs e) => _dragWindow = null;

    private void CloseDialog(object? sender, RoutedEventArgs e)
    {
        if (TopLevel.GetTopLevel(this) is Window window) window.Close();
    }
}
