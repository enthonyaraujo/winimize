using System.Drawing.Drawing2D;

namespace Winimize;

// The page is recreated on navigation. Keep one activity clock in the persistent shell.
internal sealed class LoadingStrip : Control
{
    [System.ComponentModel.DefaultValue(true)]
    internal bool Motion { get; set; } = true;
    readonly System.Windows.Forms.Timer clock = new() { Interval = 33 };
    Label? caption;
    Color accentEnd;
    long started;
    float phase;
    float? progress;
    bool active;

    internal bool Animating => clock.Enabled;
    internal void SetProgress(float? value)
    {
        progress = value;
        Invalidate();
    }
    internal LoadingStrip()
    {
        DoubleBuffered = ResizeRedraw = true;
        Visible = TabStop = false;
        AccessibleRole = AccessibleRole.ProgressBar;
        clock.Tick += (_, _) =>
        {
            phase = (Environment.TickCount64 - started) % 1600 / 1600f;
            if (progress == null) Invalidate();
            if (caption is { IsDisposed:false })
                caption.Invalidate(new Rectangle(0,0,caption.Padding.Left,caption.Height));
        };
    }

    internal void Display(bool show, Label? label, string message, Color track, Color from, Color to)
    {
        if (IsDisposed) return;
        if (!show) label = null;
        if (caption != label)
        {
            if (caption is { IsDisposed:false })
            {
                caption.Paint -= PaintRing;
                caption.Padding = Padding.Empty;
            }
            caption = label;
            if (caption != null)
            {
                caption.Padding = new Padding(LogicalToDeviceUnits(26),0,0,0);
                caption.Paint += PaintRing;
            }
        }
        if (!show)
        {
            clock.Stop();
            active = Visible = false;
            return;
        }
        BackColor = track;
        ForeColor = from;
        accentEnd = to;
        AccessibleName = message;
        if (!active)
        {
            active = true;
            started = Environment.TickCount64;
            clock.Enabled = Motion;
            phase = clock.Enabled ? 0 : .5f;
        }
        Visible = true;
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        if (Width<2 || Height<1) return;
        // Stagger the ends of the stroke so it stretches, then gathers as it exits.
        static float Ease(float t) => .5f - .5f * MathF.Cos(MathF.PI * Math.Clamp(t,0,1));
        float left = progress.HasValue ? 0 : Width * Ease((phase-.25f)/.75f);
        float right = Width * (progress ?? Ease(phase/.75f));
        if (right-left<1) return;
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var stroke = new LinearGradientBrush(new RectangleF(left,0,right-left,Height),ForeColor,accentEnd,0f);
        using var pen = new Pen(stroke,Height) { StartCap=LineCap.Round, EndCap=LineCap.Round };
        e.Graphics.DrawLine(pen,left,Height/2f,right,Height/2f);
    }

    void PaintRing(object? sender, PaintEventArgs e)
    {
        if (caption == null) return;
        float size = LogicalToDeviceUnits(15);
        var box = new RectangleF(LogicalToDeviceUnits(2),(caption.Height-size)/2f,size,size);
        e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(BackColor,LogicalToDeviceUnits(2)) { StartCap=LineCap.Round, EndCap=LineCap.Round };
        e.Graphics.DrawEllipse(pen,box);
        pen.Color = ForeColor;
        e.Graphics.DrawArc(pen,box,phase*720-90,100+85*MathF.Sin(phase*2*MathF.PI));
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) clock.Dispose();
        base.Dispose(disposing);
    }
}
