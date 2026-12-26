using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Rendering.Composition;

namespace Pinveil.Views;

internal static class SingularityEffect
{
    internal const int Duration = 560;
    // Coincide con la fase en la que la escala empieza a caer rápidamente.
    internal const int ReflowStart = (int)(Duration * 0.55);
    private const double ShadowMargin = 32;
    private static readonly BoxShadows Shadow = BoxShadows.Parse("0 8 24 0 #38000000");

    private static readonly Frame[] Frames =
    [
        new(0.00, 1.000, 1.000, 0, 1.00),
        new(0.19, 0.982, 0.965, -1.5, 1.00),
        new(0.42, 0.904, 0.828, 0, 0.99),
        new(0.64, 0.696, 0.550, 7, 0.94),
        new(0.84, 0.357, 0.239, 18, 0.66),
        new(1.00, 0.010, 0.006, 35, 0.00)
    ];

    internal static Task? TryPlayAsync(NoteCard card, Panel layer, CancellationToken token)
    {
        if (ElementComposition.GetElementVisual(layer) is not { } host ||
            card.TranslatePoint(default, layer) is not { } origin ||
            TopLevel.GetTopLevel(layer) is not { } topLevel)
            return null;

        var size = card.Bounds.Size;
        // Una sola captura al DPI activo. La tarjeta real ya se puede retirar
        // del WrapPanel mientras el compositor conserva esta imagen inerte.
        if (size.Width <= 0 || size.Height <= 0) return null;
        var scaling = topLevel.RenderScaling;
        RenderTargetBitmap? bitmap = null;
        try
        {
            bitmap = new RenderTargetBitmap(PixelSize.FromSize(size, scaling), new Vector(96 * scaling, 96 * scaling));
            bitmap.Render(card);
        }
        catch (Exception error) when (error is InvalidOperationException or NotSupportedException)
        {
            // Si este backend no puede capturar el control, se usa la salida
            // convencional. El borrado ya está confirmado en disco.
            bitmap?.Dispose();
            return null;
        }

        return PlayAsync(bitmap, size, layer, host.Compositor, origin, token);
    }

    private static async Task PlayAsync(RenderTargetBitmap bitmap, Size size, Panel layer,
        Compositor compositor, Point origin, CancellationToken token)
    {
        using var snapshot = bitmap;
        var handler = new ImplosionVisual(bitmap, size);
        var visual = compositor.CreateCustomVisual(handler);
        visual.Size = new Vector(size.Width + ShadowMargin * 2, size.Height + ShadowMargin * 2);
        visual.Offset = new Vector3D(origin.X - ShadowMargin, origin.Y - ShadowMargin, 0);
        ElementComposition.SetElementChildVisual(layer, visual);
        try
        {
            visual.SendHandlerMessage(true);
            await handler.Finished.WaitAsync(token);
            // Finished pertenece al reloj del compositor. La barrera deja
            // presentar el estado transparente antes de separar el visual.
            await compositor.RequestCompositionBatchCommitAsync().Rendered.WaitAsync(token);
        }
        finally
        {
            if (ReferenceEquals(ElementComposition.GetElementChildVisual(layer), visual))
                ElementComposition.SetElementChildVisual(layer, null);
            // La imagen sigue viva hasta que el hilo de renderizado haya
            // procesado la retirada, también en caso de cancelación.
            await compositor.RequestCompositionBatchCommitAsync().Rendered;
        }
    }

    private sealed class ImplosionVisual(Bitmap bitmap, Size size) : CompositionCustomVisualHandler
    {
        private readonly TaskCompletionSource _finished = new(TaskCreationOptions.RunContinuationsAsynchronously);
        private readonly Rect _paper = new(new Point(ShadowMargin, ShadowMargin), size);
        private TimeSpan _start;
        private Frame _frame = Frames[0];
        internal Task Finished => _finished.Task;

        public override void OnMessage(object message)
        {
            _start = CompositionNow;
            Invalidate();
            RegisterForNextAnimationFrameUpdate();
        }

        public override void OnAnimationFrameUpdate()
        {
            // El compositor invoca el callback al ritmo de renderizado. Se
            // invalida la región fija para limpiar todos los píxeles previos.
            var progress = Math.Min(1, (CompositionNow - _start).TotalMilliseconds / Duration);
            _frame = Sample(progress);
            Invalidate();
            if (progress == 1) _finished.TrySetResult();
            else RegisterForNextAnimationFrameUpdate();
        }

        public override void OnRender(ImmediateDrawingContext context)
        {
            if (_frame.Opacity == 0) return;
            var center = Matrix.CreateTranslation(_paper.Center.X, _paper.Center.Y);
            var transform = center.Invert() * Matrix.CreateScale(_frame.ScaleX, _frame.ScaleY) *
                Matrix.CreateRotation(_frame.Angle * Math.PI / 180) * center;
            using var opacity = context.PushOpacity(_frame.Opacity, GetRenderBounds());
            using var position = context.PushPostTransform(transform);
            context.DrawRectangle(null, null, _paper, 14, 14, Shadow);
            context.DrawBitmap(bitmap, _paper);
        }
    }

    private static Frame Sample(double progress)
    {
        for (var index = 1; index < Frames.Length; index++)
        {
            var to = Frames[index];
            if (progress > to.Cue) continue;
            var from = Frames[index - 1];
            var amount = (progress - from.Cue) / (to.Cue - from.Cue);
            return new(progress, double.Lerp(from.ScaleX, to.ScaleX, amount), double.Lerp(from.ScaleY, to.ScaleY, amount),
                double.Lerp(from.Angle, to.Angle, amount), double.Lerp(from.Opacity, to.Opacity, amount));
        }
        return Frames[^1];
    }

    private readonly record struct Frame(double Cue, double ScaleX, double ScaleY, double Angle, double Opacity);
}
