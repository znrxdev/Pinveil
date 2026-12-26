using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Styling;
using Avalonia.VisualTree;
using Pinveil.Models;
using Pinveil.ViewModels;

namespace Pinveil.Views;

internal sealed class CardVisibilityTransition
{
    private const int ExitDuration = 145;
    private const int MoveDuration = 185;
    private readonly ItemsControl _items;
    private readonly ScrollViewer _viewport;
    private readonly Control _empty;
    private readonly ObservableCollection<NoteViewModel> _presented = [];
    private readonly List<(NoteCard Card, CompositionVisual? Visual)> _moving = [];
    private CancellationTokenSource? _transition;
    private NoteCard? _outgoing;
    private CompositionVisual? _singularity;

    public CardVisibilityTransition(ItemsControl items, ScrollViewer viewport, Control empty)
    {
        _items = items;
        _viewport = viewport;
        _empty = empty;
        _items.ItemsSource = _presented;
    }

    public void Settle(IReadOnlyList<NoteViewModel> target)
    {
        if (_transition is { } transition)
        {
            _transition = null;
            transition.Cancel();
        }
        Sync(target);
        ResetVisuals();
    }

    public async Task UpdateAsync(IReadOnlyList<NoteViewModel> target, CardRemoval? removal,
        AnimationMode mode, bool specialAnimations, Action moveFocus, Action updateLayout)
    {
        // El ViewModel ya confirmó el cambio. La colección de esta vista solo
        // retiene la tarjeta lo suficiente para reproducir su salida.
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
            if (specialAnimations && outgoing.Reason == CardRemovalReason.Deletion)
                await ImplodeAsync(card, token);
            else
            {
                var drift = new Vector(0, outgoing.Reason == CardRemovalReason.Deletion || outgoing.Note.IsHidden ? 12 : -10);
                await AnimateAsync([new Motion(card, default, drift, 0.92, 0)], ExitDuration, mode, token);
            }
            token.ThrowIfCancellationRequested();

            // FLIP: se mide cada posición antes y después de retirar la tarjeta.
            // Las demás ya tienen su layout final y se desplazan con transforms.
            var before = Positions();
            Sync(target);
            ResetVisuals();
            updateLayout();
            var viewport = new Rect(_viewport.Bounds.Size);
            var reflow = Positions()
                .Where(entry => before.TryGetValue(entry.Key, out var old) && old != entry.Value &&
                    (viewport.Intersects(new Rect(old, entry.Key.Bounds.Size)) ||
                     viewport.Intersects(new Rect(entry.Value, entry.Key.Bounds.Size))))
                .Select(entry => new Motion(entry.Key, before[entry.Key] - entry.Value, default, 1, 1))
                .ToArray();
            await AnimateAsync(reflow, MoveDuration, mode, token);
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

    private void Sync(IReadOnlyList<NoteViewModel> target)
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
        _empty.IsVisible = _presented.Count == 0;
    }

    private IEnumerable<NoteCard> Cards() => _items.GetVisualDescendants().OfType<NoteCard>();

    private bool IsInViewport(NoteCard card) =>
        card.TranslatePoint(default, _viewport) is { } origin &&
        new Rect(_viewport.Bounds.Size).Intersects(new Rect(origin, card.Bounds.Size));

    private Dictionary<NoteCard, Point> Positions() =>
        Cards().Select(card => (Card: card, Position: card.TranslatePoint(default, _viewport)))
            .Where(entry => entry.Position.HasValue).ToDictionary(entry => entry.Card, entry => entry.Position!.Value);

    private Task AnimateAsync(Motion[] motions, int duration, AnimationMode mode, CancellationToken token)
    {
        if (motions.Length == 0) return Task.CompletedTask;
        var visuals = motions.Select(motion => ElementComposition.GetElementVisual(motion.Card)).ToArray();
        if (mode == AnimationMode.Smooth && visuals.All(visual => visual is not null))
            return AnimateCompositionAsync(motions, visuals, duration, token);

        return Task.WhenAll(motions.Select(motion => AnimateBalancedAsync(motion, duration, token)));
    }

    private Task ImplodeAsync(NoteCard card, CancellationToken token)
    {
        var visual = ElementComposition.GetElementVisual(card);
        _moving.Add((card, visual));
        if (visual is null) return SingularityEffect.AnimateFallbackAsync(card, token);

        _singularity = visual;
        return RunCompositionAsync(visual.Compositor, () => SingularityEffect.Start(visual, card.Bounds.Size),
            SingularityEffect.Duration, token);
    }

    private Task AnimateCompositionAsync(Motion[] motions, CompositionVisual?[] visuals, int duration,
        CancellationToken token)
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
                SmoothBoardAnimation.AnimateVector(visual, nameof(CompositionVisual.Offset), from, to, duration: duration);
                if (motion.Scale != 1)
                {
                    visual.CenterPoint = new Vector3D(bounds.Width / 2, bounds.Height / 2, 0);
                    SmoothBoardAnimation.AnimateVector(visual, nameof(CompositionVisual.Scale),
                        new Vector3D(1, 1, 1), new Vector3D(motion.Scale, motion.Scale, 1), duration: duration);
                    SmoothBoardAnimation.AnimateOpacity(visual, 1, motion.Opacity, 0,
                        SmoothBoardAnimation.CardEasing, duration);
                }
            }
        }, duration, token);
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

    private Task AnimateBalancedAsync(Motion motion, int duration, CancellationToken token)
    {
        motion.Card.RenderTransform = new TransformGroup { Children = { new ScaleTransform(), new TranslateTransform() } };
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
            Easing = SmoothBoardAnimation.CardEasing,
            FillMode = FillMode.Forward,
            Children = { first, last }
        };
        return animation.RunAsync(motion.Card, token);
    }

    private void ResetVisuals()
    {
        if (_singularity is { IsDisposed: false } visualWithRotation)
        {
            visualWithRotation.RotationAngle = 1;
            visualWithRotation.RotationAngle = 0;
        }
        _singularity = null;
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
