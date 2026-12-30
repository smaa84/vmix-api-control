namespace VmixSync;

internal static class Theme
{
    public static readonly Color Bg = Color.FromArgb(24, 26, 30);
    public static readonly Color Panel = Color.FromArgb(34, 37, 43);
    public static readonly Color Field = Color.FromArgb(46, 50, 58);
    public static readonly Color Border = Color.FromArgb(64, 69, 79);
    public static readonly Color Text = Color.FromArgb(232, 234, 238);
    public static readonly Color Muted = Color.FromArgb(150, 156, 166);
    public static readonly Color Ok = Color.FromArgb(64, 186, 110);
    public static readonly Color Err = Color.FromArgb(226, 76, 76);
    public static readonly Color Warn = Color.FromArgb(232, 170, 60);
    public static readonly Color Live = Color.FromArgb(214, 48, 49);
    public static readonly Color Accent = Color.FromArgb(52, 120, 210);

    public static readonly Font Ui = new("Segoe UI", 9.5f);
    public static readonly Font Bold = new("Segoe UI", 9.5f, FontStyle.Bold);

    public static void Apply(Form f)
    {
        f.BackColor = Bg;
        f.ForeColor = Text;
        f.Font = Ui;
        f.RightToLeft = RightToLeft.Yes;
        f.SuspendLayout();
        f.AutoScaleDimensions = new SizeF(96F, 96F);
        f.AutoScaleMode = AutoScaleMode.Dpi;
    }

    public static void Finish(Form f)
    {
        f.ResumeLayout(false);
        f.PerformLayout();
        var area = Screen.FromPoint(Cursor.Position).WorkingArea;
        if (f.MinimumSize.Width > area.Width || f.MinimumSize.Height > area.Height)
            f.MinimumSize = new Size(Math.Min(f.MinimumSize.Width, area.Width), Math.Min(f.MinimumSize.Height, area.Height));
        if (f.Width > area.Width || f.Height > area.Height)
            f.Size = new Size(Math.Min(f.Width, area.Width), Math.Min(f.Height, area.Height));
    }

    public static Button Button(string text, Color? back = null)
    {
        var b = new Button
        {
            Text = text,
            FlatStyle = FlatStyle.Flat,
            BackColor = back ?? Field,
            ForeColor = Text,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Padding = new Padding(8, 3, 8, 3),
            Cursor = Cursors.Hand,
            UseVisualStyleBackColor = false,
        };
        b.FlatAppearance.BorderColor = Border;
        return b;
    }

    public static TextBox TextBox(string text = "", int width = 120) => new()
    {
        Text = text,
        Width = width,
        BackColor = Field,
        ForeColor = Text,
        BorderStyle = BorderStyle.FixedSingle,
    };

    public static ComboBox Combo(int width, bool editable = true)
    {
        var c = new ComboBox
        {
            Width = width,
            BackColor = Field,
            ForeColor = Text,
            FlatStyle = FlatStyle.Flat,
            DropDownStyle = editable ? ComboBoxStyle.DropDown : ComboBoxStyle.DropDownList,
        };
        if (!editable)
        {
            c.DrawMode = DrawMode.OwnerDrawFixed;
            c.DrawItem += (_, e) =>
            {
                var sel = (e.State & DrawItemState.Selected) != 0 && (e.State & DrawItemState.ComboBoxEdit) == 0;
                using var bg = new SolidBrush(sel ? Accent : Field);
                e.Graphics.FillRectangle(bg, e.Bounds);
                if (e.Index < 0) return;
                var flags = TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix;
                if (c.RightToLeft == RightToLeft.Yes) flags |= TextFormatFlags.Right | TextFormatFlags.RightToLeft;
                TextRenderer.DrawText(e.Graphics, c.GetItemText(c.Items[e.Index]), e.Font, e.Bounds, Text, flags);
            };
        }
        return c;
    }

    public static Label Label(string text, Color? color = null) => new()
    {
        Text = text,
        AutoSize = true,
        ForeColor = color ?? Muted,
        Margin = new Padding(6, 8, 3, 0),
    };

    public static Color Parse(string hex)
    {
        try { return ColorTranslator.FromHtml(hex); }
        catch { return Color.FromArgb(47, 74, 109); }
    }

    public static string Hex(Color c) => $"#{c.R:X2}{c.G:X2}{c.B:X2}";

    public static Color Contrast(Color c) =>
        (c.R * 299 + c.G * 587 + c.B * 114) / 1000 > 150 ? Color.Black : Color.White;
}
