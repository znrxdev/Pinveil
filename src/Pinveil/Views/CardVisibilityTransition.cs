using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Styling;
using Pinveil.Models;
using Pinveil.ViewModels;

namespace Pinveil.Views;

internal sealed class CardVisibilityTransition
{
    private const int ExitDuration = 145;
    private const int MoveDuration = 185;
    private static readonly Easing ReflowEasing = new SineEaseInOut();
    private readonly ItemsControl _items;
    private readonly ScrollViewer _viewport;
    private readonly Control _empty;
    private readonly Panel _exitLayer;
    private readonly ObservableCollection<NoteViewModel> _presented = [];
    private readonly List<(NoteCard Card, CompositionVisual? Visual)> _moving = [];
    private CancellationTokenSource? _transition;
    private NoteCard? _outgoing;

    public CardVisibilityTransition(ItemsControl items, ScrollViewer viewport, Control empty, Panel exitLayer)
    {
        _items = items;
        _viewport = viewport;
        _empty = empty;
        _exitLayer = exitLayer;
        _items.ItemsSource = _presented;
    }

    public void Settle(IReadOnlyList<NoteViewModel> target)
    {
        if (_transition is { } transition)
        {
            _transition = null;
            transition.Cancel();
        }
        if (ElementComposition.GetElementChildVisual(_exitLayer) is not null)
            ElementComposition.SetElementChildVisual(_exitLayer, null);
        Sync(target);
        ResetVisuals();
    }

    public async Task UpdateAsync(IReadOnlyList<NoteViewModel> target, CardRemoval? removal,
        AnimationMode mode, bool specialAnimations, Action moveFocus, Action updateLayout)
    {
        // El ViewModel ya confirmó el cambio. La salida especial usa un
        // visual independiente; las salidas convencionales retienen la tarjeta.
        if (_transition is not null || removal is not { } outgoing || mode == AnimationMode.Instant ||
            Cards().FirstOrDefault(card => card.DataContext == outgoing.Note && IsInViewport(card)) is not { } card)
        {
            Settle(target);
            return;
        }

        using var transition = _transition = new CancellationTokenSource();
        var token = transition.Token;
        _outgoing = card;
        card.IsHitTestVisible = false;
        card.AllowSaveGlow(false);
        if (card.IsKeyboardFocusWithin) moveFocus();
        try
        {
            var implosion = specialAnimations && outgoing.Reason == CardRemovalReason.Deletion
                ? SingularityEffect.TryPlayAsync(card, _exitLayer, token) : null;
            if (implosion is null)
            {
                var drift = new Vector(0, outgoing.Reason == CardRemovalReason.Deletion || outgoing.Note.IsHidden ? 12 : -10);
                await AnimateAsync([new Motion(card, default, drift, 0.92, 0)], ExitDuration, mode, token);
            }
            token.ThrowIfCancellationRequested();

            // FLIP: se mide cada posición antes y después de retirar la tarjeta.
            // La implosión continúa en su capa, sin depender del nuevo layout.
            var before = Positions();
            Sync(target, showEmpty: implosion is null);
            ResetVisuals();
            updateLayout();
            var viewport = new Rect(_viewport.Bounds.Size);
            var reflow = Positions()
                .Where(entry => before.TryGetValue(entry.Key, out var old) && old != entry.Value &&
                    (viewport.Intersects(new Rect(old, entry.Key.Bounds.Size)) ||
                     viewport.Intersects(new Rect(entry.Value, entry.Key.Bounds.Size))))
                .Select(entry => new Motion(entry.Key, before[entry.Key] - entry.Value, default, 1, 1))
                .ToArray();
            // Se mantiene el primer fotograma del FLIP hasta la fase de
            // contracción acelerada. El desplazamiento entra gradualmente
            // mientras la nota saliente se hace pequeña, sin tapar el efecto.
            var delay = implosion is null ? 0 : SingularityEffect.ReflowStart;
            var duration = implosion is null ? MoveDuration : SingularityEffect.Duration - delay;
            var reflowTask = AnimateAsync(reflow, duration, mode, token, delay, ReflowEasing);
            if (implosion is not null) await Task.WhenAll(implosion, reflowTask);
            else await reflowTask;
        }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { }
        finally
        {
            if (ReferenceEquals(_transition, transition))
            {
                _transition = null;
                Sync(target);
                ResetVisuals();
            }
        }
    }

    private void Sync(IReadOnlyList<NoteViewModel> target, bool showEmpty = true)
    {
        var retained = target.ToHashSet();
        for (var index = _presented.Count - 1; index >= 0; index--)
            if (!retained.Contains(_presented[index])) _presented.RemoveAt(index);
        for (var index = 0; index < target.Count; index++)
        {
            if (index < _presented.Count && _presented[index] == target[index]) continue;
            var existing = _presented.IndexOf(target[index]);
            if (existing >= 0) _presented.Move(existing, index);
            else _presented.Insert(index, target[index]);
        }
        _empty.IsVisible = showEmpty && _presented.Count == 0;
    }

    internal IEnumerable<NoteCard> Cards()
    {
        // ItemsControl conoce sus contenedores realizados. Recorrer todos los
        // descendientes de cada tarjeta incluiría sus editores, iconos y tareas
        // aunque solo necesitáramos la tarjeta raíz para medir o animar.
        foreach (var container in _items.GetRealizedContainers())
        {
            if (container is ContentPresenter { Child: NoteCard card }) yield return card;
            else if (container is NoteCard directCard) yield return directCard;
        }
    }

    private bool IsInViewport(NoteCard card) =>
        card.TranslatePoint(default, _viewport) is { } origin &&
        new Rect(_viewport.Bounds.Size).Intersects(new Rect(origin, card.Bounds.Size));

    private Dictionary<NoteCard, Point> Positions() =>
        Cards().Select(card => (Card: card, Position: card.TranslatePoint(default, _viewport)))
            .Where(entry => entry.Position.HasValue).ToDictionary(entry => entry.Card, entry => entry.Position!.Value);

    private Task AnimateAsync(Motion[] motions, int duration, AnimationMode mode, CancellationToken token,
        int delay = 0, Easing? easing = null)
    {
        if (motions.Length == 0) return Task.CompletedTask;
        easing ??= SmoothBoardAnimation.CardEasing;
        var visuals = motions.Select(motion => ElementComposition.GetElementVisual(motion.Card)).ToArray();
        if (mode == AnimationMode.Smooth && visuals.All(visual => visual is not null))
            return AnimateCompositionAsync(motions, visuals, duration, token, delay, easing);

        return Task.WhenAll(motions.Select(motion => AnimateBalancedAsync(motion, duration, token, delay, easing)));
    }

    private Task AnimateCompositionAsync(Motion[] motions, CompositionVisual?[] visuals, int duration,
        CancellationToken token, int delay, Easing easing)
    {
        return RunCompositionAsync(visuals[0]!.Compositor, () =>
        {
            for (var index = 0; index < motions.Length; index++)
            {
                var motion = motions[index];
                var card = motion.Card;
                var visual = visuals[index]!;
                _moving.Add((card, visual));
                var bounds = card.Bounds;
                var from = new Vector3D(bounds.X + motion.From.X, bounds.Y + motion.From.Y, 0);
                var to = new Vector3D(bounds.X + motion.To.X, bounds.Y + motion.To.Y, 0);
                SmoothBoardAnimation.AnimateVector(visual, nameof(CompositionVisual.Offset), from, to,
                    delay, duration, easing);
                if (motion.Scale != 1)
                {
                    visual.CenterPoint = new Vector3D(bounds.Width / 2, bounds.Height / 2, 0);
                    SmoothBoardAnimation.AnimateVector(visual, nameof(CompositionVisual.Scale),
                        new Vector3D(1, 1, 1), new Vector3D(motion.Scale, motion.Scale, 1), duration: duration);
                    SmoothBoardAnimation.AnimateOpacity(visual, 1, motion.Opacity, 0,
                        SmoothBoardAnimation.CardEasing, duration);
                }
            }
        }, duration + delay, token);
    }

    private static Task RunCompositionAsync(Compositor compositor, Action configure, int duration, CancellationToken token)
    {
        var firstFrame = new TaskCompletionSource<Task>(TaskCreationOptions.RunContinuationsAsynchronously);
        compositor.RequestCompositionUpdate(() =>
        {
            if (token.IsCancellationRequested) return;
            configure();
            firstFrame.TrySetResult(compositor.RequestCompositionBatchCommitAsync().Rendered);
        });
        return SmoothBoardAnimation.WaitForCompletionAsync(firstFrame.Task.Unwrap(), duration, token);
    }

    private Task AnimateBalancedAsync(Motion motion, int duration, CancellationToken token, int delay, Easing easing)
    {
        motion.Card.RenderTransform = new TransformGroup
        {
            Children = { new ScaleTransform(), new TranslateTransform(motion.From.X, motion.From.Y) }
        };
        _moving.Add((motion.Card, null));
        List<(AvaloniaProperty Property, double From, double To)> channels =
        [
            (TranslateTransform.XProperty, motion.From.X, motion.To.X),
            (TranslateTransform.YProperty, motion.From.Y, motion.To.Y)
        ];
        if (motion.Scale != 1)
            channels.AddRange([(ScaleTransform.ScaleXProperty, 1, motion.Scale),
                (ScaleTransform.ScaleYProperty, 1, motion.Scale), (Visual.OpacityProperty, 1, motion.Opacity)]);

        // El destino es la tarjeta. Avalonia resuelve los setters de escala y
        // traslación dentro de su TransformGroup al ejecutar los keyframes.
        var first = new KeyFrame { Cue = new Cue(0) };
        var last = new KeyFrame { Cue = new Cue(1) };
        foreach (var (property, from, to) in channels)
        {
            first.Setters.Add(new Setter(property, from));
            last.Setters.Add(new Setter(property, to));
        }
        var animation = new Animation
        {
            Duration = TimeSpan.FromMilliseconds(duration),
            Delay = TimeSpan.FromMilliseconds(delay),
            Easing = easing,
            FillMode = FillMode.Both,
            Children = { first, last }
        };
        return animation.RunAsync(motion.Card, token);
    }

    private void ResetVisuals()
    {
        if (_outgoing is not null) _outgoing.IsHitTestVisible = true;
        _outgoing = null;
        foreach (var (card, visual) in _moving)
        {
            if (visual is not null) SmoothBoardAnimation.ResetCard(visual, card);
            card.RenderTransform = null;
            card.Opacity = 1;
        }
        _moving.Clear();
    }

    private readonly record struct Motion(NoteCard Card, Vector From, Vector To, double Scale, float Opacity);
}
