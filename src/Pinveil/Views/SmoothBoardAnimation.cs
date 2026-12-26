using Avalonia;
using Avalonia.Animation.Easings;
using Avalonia.Controls;
using Avalonia.Rendering.Composition;
using Avalonia.Rendering.Composition.Animations;
using Avalonia.Threading;

namespace Pinveil.Views;

internal readonly record struct CardPlacement(NoteCard Card, Vector CenterOffset);

internal sealed class SmoothBoardAnimation
{
    internal const int DurationMs = 235;
    internal static int Stagger(int index) => Math.Min(index * 23, 138);
    internal const double SmallScale = 0.70;
    private static readonly Vector3D FullSize = new(1, 1, 1);
    private static readonly Vector3D SmallSize = new(SmallScale, SmallScale, 1);
    internal static readonly Easing CardEasing = new CubicEaseOut();
    private static readonly Easing ScrimEasing = new LinearEasing();

    private readonly Dictionary<CompositionVisual, NoteCard> _cards = [];
    private CompositionVisual? _scrim;
    private CancellationTokenSource? _completion;
    private bool _startsHidden;
    public bool IsRunning => _completion is not null;

    public bool Start(Border scrim, IReadOnlyList<CardPlacement> placements, bool show, Action complete)
    {
        if (ElementComposition.GetElementVisual(scrim) is not { } visual) return false;
        StopCompletion();
        var completion = _completion = new CancellationTokenSource();
        var token = completion.Token;
        _startsHidden |= scrim.Opacity == 0;
        scrim.Opacity = 1;

        // Se prepara un lote después del layout. Offset, Scale y Opacity se
        // interpolan en el compositor, al ritmo del backend de Windows.
        visual.Compositor.RequestCompositionUpdate(() =>
        {
            if (token.IsCancellationRequested) return;
            var startsHidden = _startsHidden;
            _startsHidden = false;
            var interrupted = _scrim is not null;
            _scrim = visual;
            var longestDelay = 0;
            for (var index = 0; index < placements.Count; index++)
            {
                var (card, offset) = placements[index];
                if (ElementComposition.GetElementVisual(card) is not { } cardVisual) continue;
                var wasAnimated = _cards.ContainsKey(cardVisual);
                _cards[cardVisual] = card;
                var delay = interrupted ? 0 : Stagger(index);
                longestDelay = Math.Max(longestDelay, delay);
                var resting = new Vector3D(card.Bounds.X, card.Bounds.Y, 0);
                var centered = new Vector3D(resting.X + offset.X, resting.Y + offset.Y, 0);
                cardVisual.CenterPoint = new Vector3D(card.Bounds.Width / 2, card.Bounds.Height / 2, 0);

                // Al invertir se omite el fotograma inicial. El compositor usa
                // el valor actual en su hilo, incluso entre dos frames de UI.
                AnimateVector(cardVisual, nameof(CompositionVisual.Offset),
                    wasAnimated ? null : startsHidden ? centered : resting, show ? resting : centered, delay);
                AnimateVector(cardVisual, nameof(CompositionVisual.Scale),
                    wasAnimated ? null : startsHidden ? SmallSize : FullSize, show ? FullSize : SmallSize, delay);
                AnimateOpacity(cardVisual, wasAnimated ? null : startsHidden ? 0 : 1, show ? 1 : 0, delay, CardEasing);
            }

            AnimateOpacity(visual, interrupted ? null : startsHidden ? 0 : 1, show ? 1 : 0, 0, ScrimEasing);
            var firstFrame = visual.Compositor.RequestCompositionBatchCommitAsync().Rendered;
            _ = CompleteAsync(firstFrame, DurationMs + longestDelay, token, complete);
        });
        return true;
    }

    internal static void AnimateVector(CompositionVisual visual, string property, Vector3D? from, Vector3D to,
        int delay = 0, int duration = DurationMs, Easing? easing = null)
    {
        var animation = visual.Compositor.CreateVector3DKeyFrameAnimation();
        Configure(animation, delay, duration);
        if (from is { } start) animation.InsertKeyFrame(0, start);
        animation.InsertKeyFrame(1, to, easing ?? CardEasing);
        visual.StartAnimation(property, animation);
    }

    internal static void AnimateOpacity(CompositionVisual visual, float? from, float to, int delay, Easing easing,
        int duration = DurationMs)
    {
        var animation = visual.Compositor.CreateScalarKeyFrameAnimation();
        Configure(animation, delay, duration);
        if (from is { } start) animation.InsertKeyFrame(0, start);
        animation.InsertKeyFrame(1, to, easing);
        visual.StartAnimation(nameof(CompositionVisual.Opacity), animation);
    }

    private static void Configure(KeyFrameAnimation animation, int delay, int duration)
    {
        animation.Duration = TimeSpan.FromMilliseconds(duration);
        animation.DelayTime = TimeSpan.FromMilliseconds(delay);
        animation.DelayBehavior = AnimationDelayBehavior.SetInitialValueBeforeDelay;
    }

    private static async Task CompleteAsync(Task firstFrame, int duration, CancellationToken token, Action complete)
    {
        try { await WaitForCompletionAsync(firstFrame, duration, token).ConfigureAwait(false); }
        catch (OperationCanceledException) when (token.IsCancellationRequested) { return; }

        Dispatcher.UIThread.Post(() =>
        {
            if (!token.IsCancellationRequested) complete();
        });
    }

    internal static async Task WaitForCompletionAsync(Task firstFrame, int duration, CancellationToken token)
    {
        try { await firstFrame.WaitAsync(TimeSpan.FromSeconds(2), token).ConfigureAwait(false); }
        catch (TimeoutException) { return; }
        // El compositor ya tiene todos los fotogramas clave. La espera única
        // sirve para retirar el elemento cuando acaba la transición.
        await Task.Delay(duration, token).ConfigureAwait(false);
    }

    private void StopCompletion()
    {
        _completion?.Cancel();
        _completion?.Dispose();
        _completion = null;
    }

    public void Reset()
    {
        StopCompletion();
        _startsHidden = false;
        if (_scrim is { IsDisposed: false } scrim) ResetOpacity(scrim);
        _scrim = null;
        foreach (var (visual, card) in _cards)
        {
            ResetCard(visual, card);
        }
        _cards.Clear();
    }

    internal static void ResetCard(CompositionVisual visual, NoteCard card)
    {
        if (visual.IsDisposed) return;
        // Dos asignaciones en el mismo lote fuerzan la escritura del valor
        // base aunque coincida con la copia local anterior a la animación.
        visual.Offset = new Vector3D(card.Bounds.X, card.Bounds.Y, 1);
        visual.Offset = new Vector3D(card.Bounds.X, card.Bounds.Y, 0);
        visual.Scale = SmallSize;
        visual.Scale = FullSize;
        visual.CenterPoint = default;
        ResetOpacity(visual);
    }

    private static void ResetOpacity(CompositionVisual visual)
    {
        visual.Opacity = 0;
        visual.Opacity = 1;
    }
}
