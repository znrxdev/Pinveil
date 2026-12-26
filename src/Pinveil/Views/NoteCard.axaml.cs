using System.ComponentModel;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Animations;
using Avalonia.VisualTree;
using Pinveil.ViewModels;

namespace Pinveil.Views;

public partial class NoteCard : UserControl
{
    private const float LowGlow = 0.24f;
    private const float HighGlow = 0.92f;
    private NoteViewModel? _note;
    private bool _allowGlow;
    private int _glowVersion;
    private CompositionVisual? _glow;

    public NoteCard()
    {
        InitializeComponent();
        AttachedToVisualTree += (_, _) => ObserveNote(DataContext as NoteViewModel);
        DetachedFromVisualTree += (_, _) => ObserveNote(null);
        DataContextChanged += (_, _) =>
        {
            if (this.IsAttachedToVisualTree()) ObserveNote(DataContext as NoteViewModel);
        };
    }

    internal void AllowSaveGlow(bool allowed)
    {
        if (_allowGlow == allowed && (!allowed || _glow is not null)) return;
        _allowGlow = allowed;
        UpdateGlow();
    }

    private void ObserveNote(NoteViewModel? note)
    {
        if (ReferenceEquals(_note, note)) return;
        if (_note is not null) _note.PropertyChanged -= NoteChanged;
        StopGlow();
        _note = note;
        if (_note is null)
        {
            _allowGlow = false;
            return;
        }
        _note.PropertyChanged += NoteChanged;
        UpdateGlow();
    }

    private void NoteChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(NoteViewModel.IsDirty)) UpdateGlow();
        if (e.PropertyName == nameof(NoteViewModel.Color) && _glow is not null) TintGlow();
    }

    private void UpdateGlow()
    {
        if (!_allowGlow || _note?.IsDirty != true) { StopGlow(); return; }
        // Una revisión de visibilidad puede comprobar varias veces una nota
        // modificada. El visual activo conserva su fase mientras se edita.
        if (_glow is not null || ElementComposition.GetElementVisual(SaveHalo) is not { } visual) return;
        _glow = visual;
        TintGlow();
        SaveHalo.Opacity = LowGlow;
        var version = ++_glowVersion;
        visual.Compositor.RequestCompositionUpdate(() =>
        {
            if (version != _glowVersion) return;
            var animation = visual.Compositor.CreateScalarKeyFrameAnimation();
            animation.Duration = TimeSpan.FromMilliseconds(1550);
            animation.IterationBehavior = AnimationIterationBehavior.Forever;
            animation.Direction = PlaybackDirection.Alternate;
            animation.InsertKeyFrame(0, LowGlow);
            animation.InsertKeyFrame(1, HighGlow, new SineEaseInOut());
            visual.StartAnimation(nameof(CompositionVisual.Opacity), animation);
        });
    }

    private void TintGlow()
    {
        var color = Color.Parse(_note!.Color);
        Color Highlight(byte alpha) => Color.FromArgb(alpha, (byte)((color.R + 255) / 2),
            (byte)((color.G + 255) / 2), (byte)((color.B + 255) / 2));
        SaveHalo.Background = new RadialGradientBrush
        {
            GradientStops =
            {
                new GradientStop(Highlight(230), 0.38),
                new GradientStop(Highlight(148), 0.66),
                new GradientStop(Highlight(0), 1)
            }
        };
    }

    private void StopGlow()
    {
        if (_glow is not { } visual) return;
        _glowVersion++;
        _glow = null;
        SaveHalo.Opacity = 0;
        if (!visual.IsDisposed)
        {
            // Se escribe el valor base en el siguiente lote y se libera la
            // animación del compositor al guardar, ocultar o cerrar el tablero.
            visual.Opacity = 1;
            visual.Opacity = 0;
        }
    }
}
