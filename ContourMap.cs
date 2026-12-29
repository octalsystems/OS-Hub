using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace OS_Hub;

/// <summary>Terrain contour lines behind the drop area. Drawn once per size from a fixed set of hills, so it never flickers.</summary>
public sealed class ContourMap : FrameworkElement
{
    const double Step = 8;
    const int Levels = 9;

    public static readonly DependencyProperty StrokeProperty = DependencyProperty.Register(
        nameof(Stroke), typeof(Brush), typeof(ContourMap), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    // x and y (in heights of the map, so hills keep their shape), width, height above ground.
    static readonly (double X, double Y, double Size, double Rise)[] Hills =
    [
        (0.3, 0.3, 0.30, 1.0), (0.9, 0.8, 0.35, 0.8), (1.5, 0.25, 0.28, 0.9), (2.1, 0.7, 0.36, 1.0),
        (2.8, 0.2, 0.32, 0.8), (3.3, 0.8, 0.30, 0.9), (4.0, 0.35, 0.36, 1.0), (4.7, 0.75, 0.3, 0.8), (5.4, 0.3, 0.35, 0.9),
    ];

    public Brush? Stroke
    {
        get => (Brush?)GetValue(StrokeProperty);
        set => SetValue(StrokeProperty, value);
    }

    protected override void OnRender(DrawingContext drawing)
    {
        if (Stroke == null || ActualWidth < Step || ActualHeight < Step) return;
        var geometry = new StreamGeometry();
        using (var line = geometry.Open())
            foreach (var (from, to) in Lines())
            {
                line.BeginFigure(from, false, false);
                line.LineTo(to, true, false);
            }
        geometry.Freeze();
        drawing.DrawGeometry(null, new Pen(Stroke, 1), geometry);
    }

    double Ground(double x, double y)
    {
        // Never flatter than a 200-high map, or the hills would shrink to specks in a short one.
        var scale = Math.Max(ActualHeight, 200);
        x /= scale;
        y /= scale;
        // Bends the ground a little, so the lines wander like terrain instead of forming ovals.
        var u = x + 0.07 * Math.Sin(7 * y + 1.3 * x) + 0.03 * Math.Sin(17 * y + 5 * x);
        var v = y + 0.07 * Math.Sin(6 * x + 2 * y) + 0.03 * Math.Sin(15 * x - 4 * y);
        double sum = 0;
        foreach (var h in Hills)
        {
            double dx = u - h.X, dy = (v - h.Y) * 0.75;
            sum += h.Rise * Math.Exp(-(dx * dx + dy * dy) / (h.Size * h.Size * 0.5));
        }
        return sum;
    }

    /// <summary>Marching triangles: each grid square is cut in two, and a level crosses a triangle in at most one line.</summary>
    IEnumerable<(Point, Point)> Lines()
    {
        int columns = (int)Math.Ceiling(ActualWidth / Step) + 1, rows = (int)Math.Ceiling(ActualHeight / Step) + 1;
        var heights = new double[columns, rows];
        for (var i = 0; i < columns; i++)
            for (var j = 0; j < rows; j++) heights[i, j] = Ground(i * Step, j * Step);

        var cuts = new Point[2];
        for (var i = 0; i < columns - 1; i++)
            for (var j = 0; j < rows - 1; j++)
                for (var half = 0; half < 2; half++)
                {
                    (int X, int Y)[] corners = half == 0 ? [(i, j), (i + 1, j), (i, j + 1)] : [(i + 1, j + 1), (i + 1, j), (i, j + 1)];
                    for (var level = 1; level <= Levels; level++)
                    {
                        var at = level / (Levels + 1.0) * 1.1;
                        var found = 0;
                        for (var k = 0; k < 3; k++)
                        {
                            var (a, b) = (corners[k], corners[(k + 1) % 3]);
                            double ha = heights[a.X, a.Y], hb = heights[b.X, b.Y];
                            if (ha > at == hb > at) continue;
                            var t = (at - ha) / (hb - ha);
                            cuts[found++] = new Point((a.X + t * (b.X - a.X)) * Step, (a.Y + t * (b.Y - a.Y)) * Step);
                        }
                        if (found == 2) yield return (cuts[0], cuts[1]);
                    }
                }
    }
}
