using Avalonia.Animation.Easings;

namespace BeatRecorder.UI;

/// <summary>
/// cubic-bezier(.2, 0, 0, 1), the easing curve of the web interface
/// </summary>
public class StandardEasing : Easing
{
    private const double X1 = 0.2, Y1 = 0, X2 = 0, Y2 = 1;

    public override double Ease(double progress)
    {
        // Solve x(t) = progress by bisection, then return y(t)
        double low = 0, high = 1, t = progress;

        for (var i = 0; i < 20; i++)
        {
            t = (low + high) / 2;

            if (Bezier(t, X1, X2) < progress)
                low = t;
            else
                high = t;
        }

        return Bezier(t, Y1, Y2);
    }

    private static double Bezier(double t, double p1, double p2)
    {
        var u = 1 - t;
        return 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t;
    }
}
