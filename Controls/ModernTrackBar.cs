using System.Drawing.Drawing2D;
using SoundMinimum.Themes;

namespace SoundMinimum.Controls;

public class ModernTrackBar : Control
{
    private int _value = 100;
    private bool _isDragging;

    public int Min { get; set; } = 0;
    public int Max { get; set; } = 100;

    public int Value
    {
        get => _value;
        set
        {
            _value = Math.Clamp(value, Min, Max);
            Invalidate();
            ValueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void SetValueSilent(int value)
    {
        _value = Math.Clamp(value, Min, Max);
        Invalidate();
    }

    public double Normalized => Max > Min ? (double)(_value - Min) / (Max - Min) : 0.0;

    public event EventHandler? ValueChanged;
    public event EventHandler? UserChanged;

    public ModernTrackBar()
    {
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint |
                 ControlStyles.OptimizedDoubleBuffer, true);
        Height = 24;
        Width = 200;
        Cursor = Cursors.Hand;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;

        var trackRect = new Rectangle(6, Height / 2 - 2, Math.Max(10, Width - 12), 4);
        var fillWidth = (int)(trackRect.Width * Normalized);

        using var trackBg = new SolidBrush(DarkTheme.BgInput);
        using var trackFill = new SolidBrush(DarkTheme.FgAccent);
        using var thumbBrush = new SolidBrush(DarkTheme.FgBright);
        using var border = new Pen(DarkTheme.BorderColor);

        g.FillRoundedRect(trackBg, trackRect, 2);

        if (fillWidth > 0)
        {
            var fillRect = new Rectangle(trackRect.X, trackRect.Y, fillWidth, trackRect.Height);
            g.FillRoundedRect(trackFill, fillRect, 2);
        }

        var thumbX = trackRect.X + fillWidth;
        var thumbY = Height / 2;
        g.FillEllipse(thumbBrush, thumbX - 6, thumbY - 6, 12, 12);
        g.DrawEllipse(border, thumbX - 6, thumbY - 6, 12, 12);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        if (e.Button == MouseButtons.Left)
        {
            _isDragging = true;
            UpdateValue(e.X, fromUser: true);
        }
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (_isDragging)
            UpdateValue(e.X, fromUser: true);
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        _isDragging = false;
    }

    private void UpdateValue(int mouseX, bool fromUser)
    {
        var trackWidth = Width - 12;
        if (trackWidth <= 0) return;
        var ratio = Math.Clamp((double)(mouseX - 6) / trackWidth, 0.0, 1.0);
        int next = (int)Math.Round(Min + ratio * (Max - Min));
        if (next != _value)
        {
            Value = next;
            if (fromUser)
                UserChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
