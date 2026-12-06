using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using Avalonia.Styling;
using Avalonia.VisualTree;

namespace BeatRecorder.UI;

/// <summary>
/// Material style press ripple for every button. Drawn on the adorner layer because the button template has no overlay.
/// </summary>
internal static class Ripple
{
    internal static void Register()
    {
        InputElement.PointerPressedEvent.AddClassHandler<Button>(OnPressed, RoutingStrategies.Tunnel);
    }

    private static void OnPressed(Button button, PointerPressedEventArgs e)
    {
        if (button.IsEffectivelyEnabled && e.GetCurrentPoint(button).Properties.IsLeftButtonPressed)
            Play(button, e.GetPosition(button));
    }

    internal static async void Play(Button button, Avalonia.Point position)
    {
        try
        {
            var layer = AdornerLayer.GetAdornerLayer(button);

            if (layer is null || button.Bounds.Width <= 0)
                return;

            // The layer sits outside the interface scale, so everything is measured in its coordinates
            var toLayer = button.TransformToVisual(layer);

            if (toLayer is null)
                return;

            var scale = toLayer.Value.M11;
            var size = button.Bounds.Size * scale;
            var at = position * scale;
            var diameter = 2 * Math.Sqrt(Math.Max(at.X, size.Width - at.X) * Math.Max(at.X, size.Width - at.X)
                                       + Math.Max(at.Y, size.Height - at.Y) * Math.Max(at.Y, size.Height - at.Y));

            Ellipse wave = new()
            {
                Width = diameter,
                Height = diameter,
                Fill = Avalonia.Media.Brushes.White,
                Opacity = 0.28,
                RenderTransform = TransformOperations.Parse("scale(0.05)"),
                RenderTransformOrigin = RelativePoint.Center,
                IsHitTestVisible = false
            };
            Canvas.SetLeft(wave, at.X - diameter / 2);
            Canvas.SetTop(wave, at.Y - diameter / 2);

            Canvas canvas = new();
            canvas.Children.Add(wave);

            Border host = new()
            {
                Child = canvas,
                ClipToBounds = true,
                CornerRadius = button.CornerRadius,
                IsHitTestVisible = false
            };
            AdornerLayer.SetAdornedElement(host, button);
            layer.Children.Add(host);

            // The .wave style transitions the values, so they are only changed once the wave is on screen
            wave.Classes.Add("wave");
            await Task.Delay(30);
            wave.RenderTransform = TransformOperations.Parse("scale(1)");
            wave.Opacity = 0;
            await Task.Delay(450);
            layer.Children.Remove(host);
        }
        catch (Exception ex)
        {
            _logger.LogDebug("Ripple failed", ex);
        }
    }
}
