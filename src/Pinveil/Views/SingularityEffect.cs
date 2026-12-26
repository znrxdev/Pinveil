using Avalonia;
using Avalonia.Animation;
using Avalonia.Animation.Easings;
using Avalonia.Media;
using Avalonia.Rendering.Composition;
using Avalonia.Styling;

namespace Pinveil.Views;

internal static class SingularityEffect
{
    internal const int Duration = 560;

    private static readonly Frame[] Frames =
    [
        new(0.00f, 1.000, 1.000, 0, 1.00f),
        new(0.19f, 0.982, 0.965, -1.5, 1.00f),
        new(0.42f, 0.904, 0.828, 0, 0.99f),
        new(0.64f, 0.696, 0.550, 7, 0.94f),
        new(0.84f, 0.357, 0.239, 18, 0.66f),
        new(1.00f, 0.010, 0.006, 35, 0.00f)
    ];

    public static void Start(CompositionVisual visual, Size size)
    {
        // Escalas distintas deforman la superficie completa. El punto de
        // transformación es el centro local y la reducción cada vez mayor
        // entre claves acelera la implosión sin volver a medir ni recortar la nota.
        visual.CenterPoint = new Vector3D(size.Width / 2, size.Height / 2, 0);
        var compositor = visual.Compositor;
        var scale = compositor.CreateVector3DKeyFrameAnimation();
        var rotation = compositor.CreateScalarKeyFrameAnimation();
        var opacity = compositor.CreateScalarKeyFrameAnimation();
        scale.Duration = rotation.Duration = opacity.Duration = TimeSpan.FromMilliseconds(Duration);
        var linear = new LinearEasing();
        foreach (var frame in Frames)
        {
            scale.InsertKeyFrame(frame.Cue, new Vector3D(frame.ScaleX, frame.ScaleY, 1), linear);
            rotation.InsertKeyFrame(frame.Cue, (float)(frame.Angle * Math.PI / 180), linear);
            opacity.InsertKeyFrame(frame.Cue, frame.Opacity, linear);
        }
        visual.StartAnimation(nameof(CompositionVisual.Scale), scale);
        visual.StartAnimation(nameof(CompositionVisual.RotationAngle), rotation);
        visual.StartAnimation(nameof(CompositionVisual.Opacity), opacity);
    }

    public static Task AnimateFallbackAsync(NoteCard card, CancellationToken token)
    {
        card.RenderTransform = new TransformGroup { Children = { new ScaleTransform(), new RotateTransform() } };
        var animation = new Animation { Duration = TimeSpan.FromMilliseconds(Duration), FillMode = FillMode.Forward };
        foreach (var frame in Frames)
        {
            animation.Children.Add(new KeyFrame
            {
                Cue = new Cue(frame.Cue),
                Setters =
                {
                    new Setter(ScaleTransform.ScaleXProperty, frame.ScaleX),
                    new Setter(ScaleTransform.ScaleYProperty, frame.ScaleY),
                    new Setter(RotateTransform.AngleProperty, frame.Angle),
                    new Setter(Visual.OpacityProperty, (double)frame.Opacity)
                }
            });
        }
        return animation.RunAsync(card, token);
    }

    private readonly record struct Frame(float Cue, double ScaleX, double ScaleY, double Angle, float Opacity);
}
