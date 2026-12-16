using System.Drawing.Drawing2D;
using SoundMinimum.Themes;

namespace SoundMinimum.Controls;

public class TrimRangeBar : Control
{
    private enum DragTarget { None, Start, End, Playhead }

    private double _totalDuration = 100.0;
    private double _trimStart = 0.0;
    private double _trimEnd = 100.0;
    private double _playhead = 0.0;
    private DragTarget _drag = DragTarget.None;

    public double TotalDuration
    {
        get => _totalDuration;
        set
        {
            _totalDuration = Math.Max(0.1, value);
            _trimStart = Math.Clamp(_trimStart, 0, _totalDuration - 0.1);
            _trimEnd = Math.Clamp(_trimEnd, _trimStart + 0.1, _totalDuration);
            _playhead = Math.Clamp(_playhead, 0, _totalDuration);
            Invalidate();
        }
    }

    public double TrimStart
    {
        get => _trimStart;
        set
        {
            _trimStart = Math.Clamp(value, 0, Math.Max(0, _trimEnd - 0.1));
            Invalidate();
        }
    }

    public double TrimEnd
    {
        get => _trimEnd;
        set
        {
            _trimEnd = Math.Clamp(value, Math.Min(_totalDuration, _trimStart + 0.1), _totalDuration);
            Invalidate();
        }
    }

    public double Playhead
    {
        get => _playhead;
        set
        {
            _playhead = Math.Clamp(value, 0, _totalDuration);
            Invalidate();
        }
    }

    public event Action? RangeChanged;
    public event Action<double>? PlayheadSeeked;

    public TrimRangeBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        Height = 40;
        Width = 360;
        Cursor = Cursors.Hand;
    }

    private int TimeToX(double sec)
    {
        int pad = 10;
        int w = Math.Max(10, Width - pad * 2);
        return pad + (int)Math.Round(Math.Clamp(sec / _totalDuration, 0.0, 1.0) * w);
    }

    private double XToTime(int x)
    {
        int pad = 10;
        int w = Math.Max(10, Width - pad * 2);
        return Math.Clamp((double)(x - pad) / w, 0.0, 1.0) * _totalDuration;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        int pad = 10;
        int trackY = 12;
        int trackH = 16;
        var fullRect = new Rectangle(pad, trackY, Math.Max(10, Width - pad * 2), trackH);

        using var bgBrush = new SolidBrush(DarkTheme.BgInput);
        using var cutBrush = new SolidBrush(Color.FromArgb(45, 25, 25));
        using var activeBrush = new SolidBrush(Color.FromArgb(30, 120, 85));
        using var borderPen = new Pen(DarkTheme.BorderLight);

        g.FillRoundedRect(bgBrush, fullRect, 4);

        int xStart = TimeToX(_trimStart);
        int xEnd = TimeToX(_trimEnd);

        // Dimmed cut-off zones
        if (xStart > fullRect.Left)
            g.FillRectangle(cutBrush, fullRect.Left, trackY, xStart - fullRect.Left, trackH);
        if (xEnd < fullRect.Right)
            g.FillRectangle(cutBrush, xEnd, trackY, fullRect.Right - xEnd, trackH);

        // Active kept range
        if (xEnd > xStart)
            g.FillRectangle(activeBrush, xStart, trackY, xEnd - xStart, trackH);

        g.DrawRoundedRect(borderPen, fullRect, 4);

        // Playhead line
        int xPlay = TimeToX(_playhead);
        using var playPen = new Pen(Color.White, 2f);
        g.DrawLine(playPen, xPlay, trackY - 3, xPlay, trackY + trackH + 3);

        // Start & End handles
        DrawHandle(g, xStart, trackY, trackH, DarkTheme.FgAccent);
        DrawHandle(g, xEnd, trackY, trackH, DarkTheme.FgOrange);
    }

    private static void DrawHandle(Graphics g, int x, int y, int h, Color c)
    {
        using var b = new SolidBrush(c);
        using var p = new Pen(Color.White, 1f);
        var r = new Rectangle(x - 5, y - 3, 10, h + 6);
        g.FillRoundedRect(b, r, 3);
        g.DrawRoundedRect(p, r, 3);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        int xStart = TimeToX(_trimStart);
        int xEnd = TimeToX(_trimEnd);

        if (Math.Abs(e.X - xStart) <= 9) _drag = DragTarget.Start;
        else if (Math.Abs(e.X - xEnd) <= 9) _drag = DragTarget.End;
        else
        {
            _drag = DragTarget.Playhead;
            _playhead = XToTime(e.X);
            PlayheadSeeked?.Invoke(_playhead);
            Invalidate();
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_drag == DragTarget.None) return;
        double t = XToTime(e.X);
        if (_drag == DragTarget.Start)
        {
            TrimStart = Math.Min(t, _trimEnd - 0.1);
            RangeChanged?.Invoke();
        }
        else if (_drag == DragTarget.End)
        {
            TrimEnd = Math.Max(t, _trimStart + 0.1);
            RangeChanged?.Invoke();
        }
        else if (_drag == DragTarget.Playhead)
        {
            _playhead = t;
            PlayheadSeeked?.Invoke(_playhead);
            Invalidate();
        }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _drag = DragTarget.None;
    }
}
