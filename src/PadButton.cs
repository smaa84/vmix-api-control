using System.Drawing.Drawing2D;

namespace VmixSync;

internal sealed class PadButton : Control
{
    private bool _hover, _down;
    private Font? _font;
    private int _fontFor;

    public int Index { get; }
    public ButtonConfig Config { get; set; }
    public bool Live { get; set; }
    public Color? Flash { get; set; }

    public PadButton(int index, ButtonConfig cfg)
    {
        Index = index;
        Config = cfg;
        SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        Dock = DockStyle.Fill;
        Margin = new Padding(4);
        Cursor = Cursors.Hand;
        AccessibleRole = AccessibleRole.PushButton;
        AccessibleName = cfg.Label;
    }

    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.Clear(Theme.Bg);
        var empty = string.IsNullOrWhiteSpace(Config.Source) || string.IsNullOrWhiteSpace(Config.MainSource);
        var back = Live ? Theme.Live : empty ? Theme.Panel : Theme.Parse("#2F4A6D");
        if (_down) back = ControlPaint.Dark(back, 0.05f);
        else if (_hover) back = ControlPaint.Light(back, 0.15f);
        var fore = empty && !Live ? Theme.Muted : Theme.Contrast(back);

        var r = new Rectangle(1, 1, Width - 3, Height - 3);
        using (var path = Round(r, LogicalToDeviceUnits(8)))
        {
            using var fill = new SolidBrush(back);
            g.FillPath(fill, path);
            using var pen = new Pen(Flash ?? Theme.Border, Flash != null ? LogicalToDeviceUnits(3) : 1f);
            g.DrawPath(pen, path);
        }

        var size = Math.Clamp(Math.Min(Height / 4, Width / 7), 12, 48);
        if (_font == null || _fontFor != size)
        {
            _font?.Dispose();
            _font = new Font("Segoe UI", size, FontStyle.Bold, GraphicsUnit.Pixel);
            _fontFor = size;
        }
        var title = string.IsNullOrWhiteSpace(Config.Label) ? $"CAM{Index + 1}" : Config.Label;
        TextRenderer.DrawText(g, title, _font, Rectangle.Inflate(ClientRectangle, -8, -8), fore,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.WordBreak | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) _font?.Dispose();
        base.Dispose(disposing);
    }

    private static GraphicsPath Round(Rectangle r, int rad)
    {
        var p = new GraphicsPath();
        var d = rad * 2;
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}
