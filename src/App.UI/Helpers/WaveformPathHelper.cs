using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Shapes;
using Windows.Foundation;
using Windows.UI;
using Path = Microsoft.UI.Xaml.Shapes.Path;

namespace WinPersonalization.App.Helpers;

/// <summary>
/// Renders the smooth filled organic progress waveform seen in the reference media cards,
/// split cleanly at progressFraction into played and unplayed layers without custom bitmap overhead.
/// </summary>
internal static class WaveformPathHelper
{
    public static Grid BuildOrganicWaveform(
        double width,
        double height,
        double progressFraction,
        double audioPeak,
        Color playedColor,
        Color unplayedColor)
    {
        var w = Math.Max(80, width);
        var h = Math.Max(14, height);
        var clamped = Math.Clamp(progressFraction, 0.0, 1.0);
        var peakBoost = 1.0 + Math.Clamp(audioPeak, 0.0, 1.0) * 0.25;

        var host = new Grid
        {
            Width = w,
            Height = h,
            Clip = new RectangleGeometry { Rect = new Rect(0, 0, w, h) }
        };

        var unplayedPath = new Path
        {
            Data = BuildWaveGeometry(w, h, peakBoost),
            Fill = new SolidColorBrush(unplayedColor)
        };
        host.Children.Add(unplayedPath);

        var playedWidth = Math.Max(0, w * clamped);
        if (playedWidth > 1)
        {
            var playedPath = new Path
            {
                Data = BuildWaveGeometry(w, h, peakBoost),
                Fill = new SolidColorBrush(playedColor),
                Clip = new RectangleGeometry { Rect = new Rect(0, 0, playedWidth, h) }
            };
            host.Children.Add(playedPath);
        }

        return host;
    }

    private static PathGeometry BuildWaveGeometry(double width, double height, double ampScale)
    {
        var midY = height * 0.62;
        var baseAmp = height * 0.34 * ampScale;

        // Deterministic multi-harmonic envelope creating smooth organic contour across width
        double Envelope(double t)
        {
            var arch = Math.Sin(t * Math.PI);
            var ripple = 0.65 + 0.35 * Math.Sin(t * 17.0 + 0.8) * Math.Cos(t * 7.0);
            return Math.Clamp(arch * ripple + 0.14, 0.12, 1.0);
        }

        const int steps = 20;
        var topPoints = new Point[steps + 1];
        for (var i = 0; i <= steps; i++)
        {
            var t = (double)i / steps;
            var x = t * width;
            var y = midY - Envelope(t) * baseAmp;
            topPoints[i] = new Point(x, y);
        }

        var figure = new PathFigure
        {
            StartPoint = new Point(0, height * 0.78),
            IsClosed = true,
            IsFilled = true
        };
        figure.Segments.Add(new LineSegment { Point = topPoints[0] });

        for (var i = 1; i < topPoints.Length; i++)
        {
            var prev = topPoints[i - 1];
            var cur = topPoints[i];
            var midX = (prev.X + cur.X) * 0.5;
            figure.Segments.Add(new BezierSegment
            {
                Point1 = new Point(midX, prev.Y),
                Point2 = new Point(midX, cur.Y),
                Point3 = cur
            });
        }

        figure.Segments.Add(new LineSegment { Point = new Point(width, height * 0.78) });

        var geo = new PathGeometry();
        geo.Figures.Add(figure);
        return geo;
    }
}
