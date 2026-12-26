using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using Pinveil.Infrastructure;
using Pinveil.Models;
using Pinveil.ViewModels;
using System.Diagnostics;

namespace Pinveil.Views;

// Window representa una superficie de escritorio. Las animaciones pertenecen a
// la vista. Balanced conserva la transición en el Dispatcher; Smooth envía
// fotogramas clave al compositor para evitar trabajo de UI por fotograma.
public partial class BoardWindow : Window
{
    private readonly BoardViewModel _model;
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(16) };
    private readonly Stopwatch _clock = new();
    private readonly Dictionary<NoteCard, CardMotion> _motions = [];
    private readonly SmoothBoardAnimation _smooth = new();
    private readonly CardVisibilityTransition _cardVisibility;
    private bool _wantShown;
    private bool _allowClose;
    private bool _dialogOpen;
    private bool _hadGlowAllowance;
    private double _scrimStart;
    private int _transition;
    public event Action? SettingsRequested;

    public BoardWindow(BoardViewModel model)
    {
        InitializeComponent();
        _model = model;
        // DataContext es la fuente de los bindings compilados del AXAML.
        DataContext = model;
        _cardVisibility = new CardVisibilityTransition(NotesItems, NotesScroll, EmptyBoard);
        _cardVisibility.Settle(_model.DisplayedNotes);
        _model.DisplayChanged += OnDisplayChanged;
        _timer.Tick += Animate;
        LayoutUpdated += (_, _) => RefreshSaveGlows();
        NotesScroll.ScrollChanged += (_, _) => RefreshSaveGlows();
        SizeChanged += (_, _) => ArrangeHeader();
        Closing += (_, e) =>
        {
            if (_allowClose) return;
            e.Cancel = true;
            RequestHide();
        };
        AddHandler(KeyDownEvent, HandleKey, Avalonia.Interactivity.RoutingStrategies.Tunnel);
        _model.DeleteRequested += ConfirmDelete;
    }

    public void Toggle()
    {
        if (_dialogOpen) return;
        if (_wantShown) RequestHide();
        else RequestShow();
    }

    public void RequestShow()
    {
        if (_wantShown) { Activate(); return; }
        _wantShown = true;
        if (!IsVisible)
        {
            var (x, y) = WindowsHotkey.CursorPosition();
            var screen = Screens.ScreenFromPoint(new PixelPoint(x, y)) ?? Screens.Primary;
            if (screen is not null)
            {
                Position = screen.WorkingArea.Position;
                Width = screen.WorkingArea.Width / screen.Scaling;
                Height = screen.WorkingArea.Height / screen.Scaling;
            }
            UpdateAppearance();
            var instant = _model.Preferences.AnimationMode == AnimationMode.Instant;
            Scrim.Opacity = instant ? 1 : 0;
            Show();
            Activate();
            if (instant) return;
            // Tras realizar el layout se conocen las posiciones finales de las tarjetas.
            var transition = ++_transition;
            Dispatcher.UIThread.Post(() =>
            {
                if (_wantShown && transition == _transition) StartAnimation(true);
            }, DispatcherPriority.Loaded);
        }
        else StartAnimation(true);
    }

    public void RequestHide()
    {
        if (_dialogOpen || !_wantShown) return;
        _wantShown = false;
        RefreshSaveGlows();
        if (Scrim.Opacity == 0 && !_clock.IsRunning && !_smooth.IsRunning)
        {
            Finish(false);
            return;
        }
        StartAnimation(false);
    }

    public void UpdateAppearance()
    {
        Classes.Set("animated", _model.Preferences.AnimationMode != AnimationMode.Instant);
        SetBackgroundTransparency(_model.Preferences.BackgroundTransparency);
        if ((_smooth.IsRunning && _model.Preferences.AnimationMode != AnimationMode.Smooth) ||
            (_clock.IsRunning && _model.Preferences.AnimationMode != AnimationMode.Balanced))
            Finish(_wantShown);
        RefreshSaveGlows();
    }

    private void SetBackgroundTransparency(double percent)
    {
        // Solo cambia el pincel de fondo. Scrim.Opacity queda reservado para
        // las transiciones de todo el tablero, incluidas las tarjetas.
        var alpha = (byte)Math.Round(255 * (100 - percent) / 100);
        Scrim.Background = new SolidColorBrush(Color.FromArgb(alpha, 0x15, 0x19, 0x1C));
    }

    private void RefreshSaveGlows()
    {
        var allow = _wantShown && IsVisible && !_allowClose && !_dialogOpen &&
            _model.Preferences is { SpecialAnimations: true, AnimationMode: not AnimationMode.Instant };
        if (!allow && !_hadGlowAllowance) return;
        _hadGlowAllowance = allow;
        var viewport = new Rect(NotesScroll.Bounds.Size);
        // También en un tablero no virtualizado solo respiran las tarjetas
        // visibles. Se comprueba al cambiar el layout o el scroll, no por frame.
        foreach (var card in NotesItems.GetVisualDescendants().OfType<NoteCard>())
        {
            var visible = allow && card.IsHitTestVisible && card.TranslatePoint(default, NotesScroll) is { } origin &&
                viewport.Intersects(new Rect(origin, card.Bounds.Size));
            card.AllowSaveGlow(visible);
        }
    }

    // Avalonia mide en DIPs. En pantallas de menor anchura lógica los controles
    // del encabezado pasan a una segunda fila para conservar su accesibilidad.
    private void ArrangeHeader()
    {
        var compact = ClientSize.Width < 890;
        Grid.SetRow(HeaderActions, compact ? 1 : 0);
        Grid.SetColumn(HeaderActions, compact ? 0 : 2);
        Grid.SetColumnSpan(HeaderActions, compact ? 3 : 1);
        Grid.SetColumnSpan(HeaderNavigation, compact ? 2 : 1);
        HeaderNavigation.HorizontalAlignment = compact ? Avalonia.Layout.HorizontalAlignment.Right : Avalonia.Layout.HorizontalAlignment.Center;
        Tagline.IsVisible = ClientSize.Width >= 640;
    }

    private IEnumerable<CardPlacement> VisibleCards()
    {
        var viewport = new Rect(NotesScroll.Bounds.Size);
        foreach (var card in NotesItems.GetVisualDescendants().OfType<NoteCard>())
        {
            var origin = card.TranslatePoint(default, NotesScroll);
            if (origin is null || !viewport.Intersects(new Rect(origin.Value, card.Bounds.Size))) continue;
            var center = card.TranslatePoint(new Point(card.Bounds.Width / 2, card.Bounds.Height / 2), Scrim);
            if (center is not null)
                yield return new CardPlacement(card, new Point(Scrim.Bounds.Width / 2, Scrim.Bounds.Height / 2) - center.Value);
        }
    }

    private void StartAnimation(bool show)
    {
        _cardVisibility.Settle(_model.DisplayedNotes);
        _transition++;
        if (_model.Preferences.AnimationMode == AnimationMode.Instant)
        {
            Finish(show);
            return;
        }
        if (_model.Preferences.AnimationMode == AnimationMode.Smooth &&
            _smooth.Start(Scrim, VisibleCards().ToArray(), show, () => Finish(show)))
            return;

        _timer.Stop();
        _clock.Restart();
        _scrimStart = Scrim.Opacity;
        var previous = _motions.ToDictionary();
        foreach (var card in previous.Keys)
        {
            card.RenderTransform = null;
            card.Opacity = 1;
        }
        _motions.Clear();
        var index = 0;
        foreach (var (card, offset) in VisibleCards())
        {
            var existing = previous.GetValueOrDefault(card);
            var start = existing?.Progress ?? (_scrimStart == 0 ? 0 : 1);
            // Al invertir se parte del fotograma actual y se elimina la espera
            // escalonada para responder en seguida al siguiente atajo.
            var delay = existing is null ? SmoothBoardAnimation.Stagger(index++) : 0;
            _motions[card] = new CardMotion(card, offset, start, delay);
        }
        Animate(null, EventArgs.Empty);
        if (_clock.IsRunning) _timer.Start();
    }

    private void Animate(object? sender, EventArgs e)
    {
        var target = _wantShown ? 1.0 : 0.0;
        var elapsed = _clock.Elapsed.TotalMilliseconds;
        var allDone = true;
        foreach (var motion in _motions.Values)
        {
            var t = Math.Clamp((elapsed - motion.Delay) / SmoothBoardAnimation.DurationMs, 0, 1);
            var eased = 1 - Math.Pow(1 - t, 3);
            motion.Apply(motion.Start + (target - motion.Start) * eased);
            allDone &= t >= 1;
        }
        var scrimT = Math.Clamp(elapsed / SmoothBoardAnimation.DurationMs, 0, 1);
        Scrim.Opacity = _scrimStart + (target - _scrimStart) * scrimT;
        if (allDone && scrimT >= 1) Finish(_wantShown);
    }

    private sealed class CardMotion
    {
        private readonly NoteCard _card;
        private readonly Vector _offset;
        private readonly ScaleTransform _scale = new();
        private readonly TranslateTransform _translation = new();
        public double Start { get; }
        public double Delay { get; }
        public double Progress { get; private set; }

        public CardMotion(NoteCard card, Vector offset, double start, double delay)
        {
            _card = card;
            _offset = offset;
            Start = start;
            Delay = delay;
            card.RenderTransform = new TransformGroup { Children = { _scale, _translation } };
        }

        public void Apply(double progress)
        {
            Progress = progress;
            _scale.ScaleX = _scale.ScaleY = SmoothBoardAnimation.SmallScale + (1 - SmoothBoardAnimation.SmallScale) * progress;
            _translation.X = _offset.X * (1 - progress);
            _translation.Y = _offset.Y * (1 - progress);
            _card.Opacity = progress;
        }
    }

    private void Finish(bool show)
    {
        _transition++;
        _timer.Stop();
        _clock.Stop();
        if (!show) Hide();
        _smooth.Reset();
        foreach (var card in _motions.Keys)
        {
            card.RenderTransform = null;
            card.Opacity = 1;
        }
        Scrim.Opacity = show ? 1 : 0;
        _motions.Clear();
        RefreshSaveGlows();
    }

    private void HandleKey(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape) return;
        e.Handled = true;
        RequestHide();
    }

    private void HideClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => RequestHide();
    private void SettingsClicked(object? sender, Avalonia.Interactivity.RoutedEventArgs e) => SettingsRequested?.Invoke();

    private async void OnDisplayChanged(CardRemoval? removal)
    {
        if (removal?.Reason == CardRemovalReason.Deletion && _wantShown && IsVisible &&
            (_clock.IsRunning || _smooth.IsRunning || Scrim.Opacity == 0))
            Finish(true);
        var mode = _wantShown && !_clock.IsRunning && !_smooth.IsRunning && !_dialogOpen
            ? _model.Preferences.AnimationMode : AnimationMode.Instant;
        await _cardVisibility.UpdateAsync(_model.DisplayedNotes, removal, mode, _model.Preferences.SpecialAnimations,
            () => (_model.ShowHidden ? HiddenSection : BoardSection).Focus(), UpdateLayout);
        RefreshSaveGlows();
    }

    private async void ConfirmDelete(NoteViewModel note)
    {
        var title = note.IsTasks ? "Delete checklist?" : "Delete note?";
        if (await Ask(title, $"“{note.Title}” will be permanently deleted.",
                new("Delete", ChoiceKind.Destructive), new("Cancel", ChoiceKind.Cancel)) == "Delete")
            _model.Delete(note);
    }

    internal async Task<string?> Ask(string title, string message, params DialogChoice[] options)
    {
        if (_dialogOpen) return null;
        RequestShow();
        _cardVisibility.Settle(_model.DisplayedNotes);
        _dialogOpen = true;
        RefreshSaveGlows();
        try
        {
            var dialog = new ChoiceDialog(title, message, _model.Preferences.AnimationMode, options)
                { MaxHeight = Math.Max(160, Height - 44) };
            return await dialog.ShowDialog<string?>(this);
        }
        finally { _dialogOpen = false; RefreshSaveGlows(); }
    }

    public async Task ShowSettings(SettingsWindow settings)
    {
        if (_dialogOpen) return;
        RequestShow();
        _cardVisibility.Settle(_model.DisplayedNotes);
        settings.MaxHeight = Math.Max(160, Height - 44);
        _dialogOpen = true;
        RefreshSaveGlows();
        settings.BackgroundTransparencyChanged += SetBackgroundTransparency;
        try { await settings.ShowDialog(this); }
        finally
        {
            settings.BackgroundTransparencyChanged -= SetBackgroundTransparency;
            SetBackgroundTransparency(_model.Preferences.BackgroundTransparency);
            _dialogOpen = false;
            RefreshSaveGlows();
        }
    }

    public void AllowClose()
    {
        _allowClose = true;
        _timer.Stop();
        _smooth.Reset();
        _cardVisibility.Settle(_model.DisplayedNotes);
        RefreshSaveGlows();
    }
}
