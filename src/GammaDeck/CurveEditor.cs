using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace GammaDeck;

/// <summary>
/// Point-based tone curve editor. Click to add a point, drag to move it,
/// right-click (or drag off the side) to remove it. End points only move vertically.
/// </summary>
internal sealed class CurveEditor : FrameworkElement
{
    private const double Pad = 8;
    private const double HitRadius = 9;
    private const double MinGap = 0.02;

    private List<CurvePoint> _points = CurveSet.Identity();
    private int _drag = -1;

    public Brush CurveBrush { get; set; } = Brushes.White;

    /// <summary>Raised while the curve changes (drag, add, remove).</summary>
    public event Action? CurveChanged;

    public CurveEditor()
    {
        Cursor = Cursors.Cross;
        Focusable = false;
    }

    public List<CurvePoint> Points
    {
        get => _points;
        set { _points = value.OrderBy(p => p.X).ToList(); InvalidateVisual(); }
    }

    private Rect Area => new(Pad, Pad, Math.Max(1, ActualWidth - 2 * Pad), Math.Max(1, ActualHeight - 2 * Pad));

    private Point ToScreen(double x, double y) => new(Area.Left + x * Area.Width, Area.Bottom - y * Area.Height);

    private (double X, double Y) ToCurve(Point p) =>
        (Math.Clamp((p.X - Area.Left) / Area.Width, 0, 1), Math.Clamp((Area.Bottom - p.Y) / Area.Height, 0, 1));

    private int HitTest(Point p)
    {
        for (int i = 0; i < _points.Count; i++)
        {
            var s = ToScreen(_points[i].X, _points[i].Y);
            if ((s - p).Length <= HitRadius) return i;
        }
        return -1;
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        var p = e.GetPosition(this);
        int hit = HitTest(p);
        if (hit < 0)
        {
            var (x, y) = ToCurve(p);
            int index = _points.FindIndex(q => q.X > x);
            if (index <= 0) return; // outside the end points
            if (x - _points[index - 1].X < MinGap || _points[index].X - x < MinGap) return;
            _points.Insert(index, new CurvePoint(x, y));
            hit = index;
            CurveChanged?.Invoke();
        }
        _drag = hit;
        CaptureMouse();
        InvalidateVisual();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_drag < 0) return;
        var (x, y) = ToCurve(e.GetPosition(this));
        var pt = _points[_drag];
        bool isEnd = _drag == 0 || _drag == _points.Count - 1;
        if (!isEnd)
            pt.X = Math.Clamp(x, _points[_drag - 1].X + MinGap, _points[_drag + 1].X - MinGap);
        pt.Y = y;
        InvalidateVisual();
        CurveChanged?.Invoke();
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (_drag < 0) return;
        _drag = -1;
        ReleaseMouseCapture();
        InvalidateVisual();
    }

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        int hit = HitTest(e.GetPosition(this));
        if (hit > 0 && hit < _points.Count - 1)
        {
            _points.RemoveAt(hit);
            InvalidateVisual();
            CurveChanged?.Invoke();
        }
        e.Handled = true;
    }

    protected override void OnRender(DrawingContext dc)
    {
        var area = Area;
        var bg = (Brush)FindResource("Panel");
        var line = new Pen((Brush)FindResource("Line"), 1);
        dc.DrawRoundedRectangle(bg, line, new Rect(0, 0, ActualWidth, ActualHeight), 6, 6);

        // Quarter grid and identity diagonal.
        for (int i = 1; i < 4; i++)
        {
            double gx = area.Left + area.Width * i / 4, gy = area.Top + area.Height * i / 4;
            dc.DrawLine(line, new Point(gx, area.Top), new Point(gx, area.Bottom));
            dc.DrawLine(line, new Point(area.Left, gy), new Point(area.Right, gy));
        }
        var dashed = new Pen((Brush)FindResource("LineHover"), 1) { DashStyle = DashStyles.Dash };
        dc.DrawLine(dashed, ToScreen(0, 0), ToScreen(1, 1));

        // Curve.
        var curve = new ToneCurve(_points);
        var geo = new StreamGeometry();
        using (var ctx = geo.Open())
        {
            ctx.BeginFigure(ToScreen(0, curve.Eval(0)), false, false);
            for (int i = 1; i <= 128; i++)
            {
                double x = i / 128.0;
                ctx.LineTo(ToScreen(x, curve.Eval(x)), true, false);
            }
        }
        geo.Freeze();
        dc.DrawGeometry(null, new Pen(CurveBrush, 2), geo);

        // Points.
        var dark = (Brush)FindResource("Bg");
        for (int i = 0; i < _points.Count; i++)
        {
            var s = ToScreen(_points[i].X, _points[i].Y);
            dc.DrawEllipse(i == _drag ? CurveBrush : dark, new Pen(CurveBrush, 2), s, 5, 5);
        }
    }
}
