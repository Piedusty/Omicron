using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using Windows.Graphics.Capture;
using WinRT.Interop;

namespace Omicron;

static class Program
{
    [STAThread]
    static void Main()
    {
        using var mutex = new Mutex(true, "Omicron.SingleInstance", out bool created);
        if (!created) return;
        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);
        Application.Run(new MainForm());
    }
}

sealed class Cfg
{
    public string SaveDir { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyVideos), "Omicron");
    public bool SystemAudio { get; set; } = true;
    public bool Microphone { get; set; }
    public bool ShowCursor { get; set; } = true;
    public bool Countdown { get; set; } = true;
    public bool MinimizeOnRecord { get; set; } = true;
    public int Mode { get; set; }
    public int Monitor { get; set; }
    public int Preset { get; set; } = 1;
    public int StartMods { get; set; } = 6;
    public int StartKey { get; set; } = (int)Keys.R;
    public int PauseMods { get; set; } = 6;
    public int PauseKey { get; set; } = (int)Keys.P;

    static readonly JsonSerializerOptions Opts = new() { WriteIndented = true };
    static string[] Paths => new[]
    {
        Path.Combine(AppContext.BaseDirectory, "settings.json"),
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Omicron", "settings.json")
    };

    public static Cfg Load()
    {
        foreach (var p in Paths)
        {
            try { if (File.Exists(p)) return JsonSerializer.Deserialize<Cfg>(File.ReadAllText(p)) ?? new Cfg(); }
            catch { }
        }
        return new Cfg();
    }

    public void Save()
    {
        string json = JsonSerializer.Serialize(this, Opts);
        foreach (var p in Paths)
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(p)!);
                File.WriteAllText(p, json);
                return;
            }
            catch { }
        }
    }
}

static class Th
{
    public static readonly Color Bg = Color.FromArgb(0x0D, 0x0D, 0x0D);
    public static readonly Color Panel = Color.FromArgb(0x1A, 0x1A, 0x1A);
    public static readonly Color Panel2 = Color.FromArgb(0x27, 0x27, 0x27);
    public static readonly Color Red = Color.FromArgb(0xE5, 0x09, 0x14);
    public static readonly Color Red2 = Color.FromArgb(0xDC, 0x14, 0x3C);
    public static readonly Color Text = Color.FromArgb(0xF2, 0xF2, 0xF2);
    public static readonly Color Muted = Color.FromArgb(0x9A, 0x9A, 0x9A);
    public static readonly Color Line = Color.FromArgb(0x2E, 0x2E, 0x2E);

    public static Font F(float pt, FontStyle st = FontStyle.Regular) => new("Segoe UI", pt, st, GraphicsUnit.Point);

    public static GraphicsPath Round(RectangleF r, float rad)
    {
        var p = new GraphicsPath();
        float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        if (d <= 0) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

sealed class DarkColors : ProfessionalColorTable
{
    public override Color MenuItemSelected => Th.Panel2;
    public override Color MenuItemSelectedGradientBegin => Th.Panel2;
    public override Color MenuItemSelectedGradientEnd => Th.Panel2;
    public override Color MenuItemPressedGradientBegin => Th.Panel2;
    public override Color MenuItemPressedGradientMiddle => Th.Panel2;
    public override Color MenuItemPressedGradientEnd => Th.Panel2;
    public override Color MenuItemBorder => Th.Red;
    public override Color MenuBorder => Th.Line;
    public override Color ToolStripDropDownBackground => Th.Panel;
    public override Color ImageMarginGradientBegin => Th.Panel;
    public override Color ImageMarginGradientMiddle => Th.Panel;
    public override Color ImageMarginGradientEnd => Th.Panel;
    public override Color SeparatorDark => Th.Line;
    public override Color SeparatorLight => Th.Line;
}

static class Dark
{
    public static readonly ToolStripProfessionalRenderer R = new(new DarkColors()) { RoundedEdges = false };
}

static class Ico
{
    public static Icon? Load()
    {
        try
        {
            string p = Path.Combine(AppContext.BaseDirectory, "omicron.ico");
            if (File.Exists(p)) return new Icon(p);
        }
        catch { }
        try { return Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
        return null;
    }
}

static class Hk
{
    public static string Fmt(int mods, int key)
    {
        var parts = new List<string>();
        if ((mods & 2) != 0) parts.Add("Ctrl");
        if ((mods & 1) != 0) parts.Add("Alt");
        if ((mods & 4) != 0) parts.Add("Shift");
        if ((mods & 8) != 0) parts.Add("Win");
        var k = (Keys)key;
        parts.Add(k >= Keys.D0 && k <= Keys.D9 ? ((int)k - (int)Keys.D0).ToString() : k.ToString());
        return string.Join(" + ", parts);
    }
}

enum G { Rec, Stop, Pause, Play, Gear, Min, Close, Text }

sealed class OBtn : Control
{
    public G Kind = G.Text;
    public bool Active, Pill;
    bool hot, down;

    public OBtn()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        Cursor = Cursors.Hand;
        Font = Th.F(9f, FontStyle.Bold);
    }

    protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = false; down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Th.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        bool primary = Kind == G.Rec || Kind == G.Stop;
        Color fg = Enabled ? Th.Text : Color.FromArgb(0x66, 0x66, 0x66);
        Color bg;
        if (primary) bg = down ? Color.FromArgb(0xB0, 0x07, 0x10) : hot ? Th.Red2 : Th.Red;
        else if (Active) bg = down ? Color.FromArgb(0xB0, 0x07, 0x10) : Th.Red;
        else if (Kind == G.Close && hot) bg = Th.Red;
        else if (Kind == G.Min || Kind == G.Close || Kind == G.Gear) bg = hot ? Th.Panel2 : Th.Bg;
        else bg = down ? Th.Line : hot ? Th.Panel2 : Th.Panel;
        if (!Enabled) bg = primary ? Color.FromArgb(0x55, 0x10, 0x14) : Th.Panel;
        var rc = new RectangleF(0.5f, 0.5f, Width - 2f, Height - 2f);
        using (var path = Th.Round(rc, Pill ? Math.Min(Width, Height) / 2f : 10f))
        using (var br = new SolidBrush(bg))
            g.FillPath(br, path);
        float m = Math.Min(Width, Height), cx = Width / 2f, cy = Height / 2f;
        using var fb = new SolidBrush(fg);
        using var pen = new Pen(fg, 1.7f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        switch (Kind)
        {
            case G.Rec:
                g.FillEllipse(Brushes.White, cx - m * 0.18f, cy - m * 0.18f, m * 0.36f, m * 0.36f);
                break;
            case G.Stop:
                using (var p = Th.Round(new RectangleF(cx - m * 0.17f, cy - m * 0.17f, m * 0.34f, m * 0.34f), 3f))
                    g.FillPath(Brushes.White, p);
                break;
            case G.Pause:
                g.FillRectangle(fb, cx - m * 0.16f, cy - m * 0.17f, m * 0.10f, m * 0.34f);
                g.FillRectangle(fb, cx + m * 0.06f, cy - m * 0.17f, m * 0.10f, m * 0.34f);
                break;
            case G.Play:
                g.FillPolygon(Brushes.White, new[]
                {
                    new PointF(cx - m * 0.11f, cy - m * 0.19f),
                    new PointF(cx - m * 0.11f, cy + m * 0.19f),
                    new PointF(cx + m * 0.20f, cy)
                });
                break;
            case G.Gear:
                using (var f = new Font("Segoe MDL2 Assets", 11f))
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                    g.DrawString("\uE713", f, fb, new RectangleF(0, 0, Width, Height), sf);
                break;
            case G.Min:
                g.DrawLine(pen, cx - m * 0.17f, cy, cx + m * 0.17f, cy);
                break;
            case G.Close:
                g.DrawLine(pen, cx - m * 0.15f, cy - m * 0.15f, cx + m * 0.15f, cy + m * 0.15f);
                g.DrawLine(pen, cx - m * 0.15f, cy + m * 0.15f, cx + m * 0.15f, cy - m * 0.15f);
                break;
            default:
                using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center, Trimming = StringTrimming.EllipsisCharacter })
                    g.DrawString(Text, Font, fb, new RectangleF(4, 0, Width - 8, Height), sf);
                break;
        }
    }
}

sealed class ODrop : Control
{
    public string[] Items = Array.Empty<string>();
    public string[]? Labels;
    public event EventHandler? Changed;
    int sel;
    bool hot;

    public int Index
    {
        get => sel;
        set { if (value >= 0 && value < Items.Length) { sel = value; Invalidate(); } }
    }

    public ODrop()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        Cursor = Cursors.Hand;
        Font = Th.F(9f);
    }

    protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnEnabledChanged(EventArgs e) { Invalidate(); base.OnEnabledChanged(e); }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (e.Button != MouseButtons.Left || !Enabled || Items.Length == 0) return;
        var m = new ContextMenuStrip { Renderer = Dark.R, BackColor = Th.Panel, ForeColor = Th.Text, ShowImageMargin = false, Font = Font };
        for (int i = 0; i < Items.Length; i++)
        {
            int k = i;
            var it = new ToolStripMenuItem(Items[i]) { ForeColor = i == sel ? Th.Red2 : Th.Text, BackColor = Th.Panel, Padding = new Padding(8, 6, 8, 6) };
            it.Click += (_, _) => { Index = k; Changed?.Invoke(this, EventArgs.Empty); };
            m.Items.Add(it);
        }
        m.MinimumSize = new Size(Width, 0);
        m.Closed += (_, _) => BeginInvoke(new Action(m.Dispose));
        m.Show(this, new Point(0, Height + 2));
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Th.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var rc = new RectangleF(0.5f, 0.5f, Width - 2f, Height - 2f);
        using (var path = Th.Round(rc, 10f))
        using (var br = new SolidBrush(!Enabled ? Th.Panel : hot ? Th.Panel2 : Th.Panel))
            g.FillPath(br, path);
        Color fg = Enabled ? Th.Text : Color.FromArgb(0x66, 0x66, 0x66);
        string t = Items.Length == 0 ? "" : (Labels != null && sel < Labels.Length ? Labels[sel] : Items[sel]);
        TextRenderer.DrawText(g, t, Font, new Rectangle(12, 0, Width - 34, Height), fg, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        using var pen = new Pen(Enabled ? Th.Muted : fg, 1.6f) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        float cx = Width - 16, cy = Height / 2f;
        g.DrawLines(pen, new[] { new PointF(cx - 4, cy - 2), new PointF(cx, cy + 2), new PointF(cx + 4, cy - 2) });
    }
}

sealed class OToggle : Control
{
    bool on;
    public event EventHandler? CheckedChanged;

    public bool Checked
    {
        get => on;
        set { if (on != value) { on = value; Invalidate(); CheckedChanged?.Invoke(this, EventArgs.Empty); } }
    }

    public OToggle()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        Cursor = Cursors.Hand;
        Font = Th.F(10f);
    }

    protected override void OnClick(EventArgs e) { Checked = !Checked; base.OnClick(e); }
    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Th.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width - 56, Height), Th.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
        var track = new RectangleF(Width - 46, (Height - 22) / 2f, 42, 22);
        using (var p = Th.Round(track, 11f))
        using (var br = new SolidBrush(on ? Th.Red : Color.FromArgb(0x3A, 0x3A, 0x3A)))
            g.FillPath(br, p);
        float kx = on ? track.Right - 19 : track.X + 3;
        g.FillEllipse(Brushes.White, kx, track.Y + 3, 16, 16);
    }
}

class OField : Control
{
    protected bool Hl;

    public OField()
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        SetStyle(ControlStyles.Selectable, false);
        Font = Th.F(9f);
    }

    protected override void OnTextChanged(EventArgs e) { Invalidate(); base.OnTextChanged(e); }

    protected virtual string Shown => Text;

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.Clear(Parent?.BackColor ?? Th.Bg);
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var rc = new RectangleF(0.5f, 0.5f, Width - 2f, Height - 2f);
        using (var p = Th.Round(rc, 10f))
        using (var br = new SolidBrush(Th.Panel2))
        using (var pen = new Pen(Hl ? Th.Red : Th.Line, 1.4f))
        {
            g.FillPath(br, p);
            g.DrawPath(pen, p);
        }
        TextRenderer.DrawText(g, Shown, Font, new Rectangle(12, 0, Width - 24, Height), Th.Text, TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis | TextFormatFlags.NoPrefix);
    }
}

sealed class HotkeyBox : OField
{
    public int Mods, Key;
    public event EventHandler? Changed;
    bool cap;
    string live = "";

    public HotkeyBox()
    {
        SetStyle(ControlStyles.Selectable, true);
        TabStop = true;
        Cursor = Cursors.Hand;
    }

    protected override string Shown => cap ? (live.Length == 0 ? "Press keys…" : live) : Hk.Fmt(Mods, Key);
    protected override bool IsInputKey(Keys keyData) => true;

    protected override void OnClick(EventArgs e)
    {
        cap = true;
        live = "";
        Hl = true;
        Focus();
        Invalidate();
        base.OnClick(e);
    }

    protected override void OnLostFocus(EventArgs e)
    {
        cap = false;
        Hl = false;
        Invalidate();
        base.OnLostFocus(e);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (!cap) return base.ProcessCmdKey(ref msg, keyData);
        var key = keyData & Keys.KeyCode;
        int mods = (keyData.HasFlag(Keys.Control) ? 2 : 0) | (keyData.HasFlag(Keys.Shift) ? 4 : 0) | (keyData.HasFlag(Keys.Alt) ? 1 : 0);
        if (key == Keys.Escape) { cap = false; Hl = false; Invalidate(); return true; }
        if (key == Keys.ControlKey || key == Keys.ShiftKey || key == Keys.Menu || key == Keys.LWin || key == Keys.RWin)
        {
            var parts = new List<string>();
            if ((mods & 2) != 0) parts.Add("Ctrl");
            if ((mods & 1) != 0) parts.Add("Alt");
            if ((mods & 4) != 0) parts.Add("Shift");
            live = string.Join(" + ", parts);
            Invalidate();
            return true;
        }
        bool fkey = key >= Keys.F1 && key <= Keys.F24;
        if (mods == 0 && !fkey) return true;
        Mods = mods;
        Key = (int)key;
        cap = false;
        Hl = false;
        Invalidate();
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }
}

class BaseForm : Form
{
    protected static readonly bool Win11 = Environment.OSVersion.Version.Build >= 22000;
    protected Color BorderColor = Th.Line;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        if (Win11) { int pref = 2; N.DwmSetWindowAttribute(Handle, 33, ref pref, 4); }
    }

    protected override void OnSizeChanged(EventArgs e)
    {
        base.OnSizeChanged(e);
        if (!Win11 && Width > 0 && Height > 0)
        {
            var old = Region;
            using var p = Th.Round(new RectangleF(0, 0, Width, Height), 10f);
            Region = new Region(p);
            old?.Dispose();
        }
        Invalidate();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        using var pen = new Pen(BorderColor, 1.5f);
        using var p = Th.Round(new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f), Win11 ? 8f : 10f);
        g.DrawPath(pen, p);
    }

    protected void Drag(object? sender, MouseEventArgs e)
    {
        if (e.Button != MouseButtons.Left) return;
        N.ReleaseCapture();
        N.SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero);
    }
}

sealed class RegionSelector : Form
{
    public Rectangle Selected;
    Point a, b;
    bool drag;

    public RegionSelector()
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.Black;
        Opacity = 0.5;
        Cursor = Cursors.Cross;
        DoubleBuffered = true;
        Bounds = SystemInformation.VirtualScreen;
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        var v = SystemInformation.VirtualScreen;
        N.SetWindowPos(Handle, (IntPtr)(-1), v.X, v.Y, v.Width, v.Height, 0x0040);
        Activate();
    }

    Rectangle R() => Rectangle.FromLTRB(Math.Min(a.X, b.X), Math.Min(a.Y, b.Y), Math.Max(a.X, b.X), Math.Max(a.Y, b.Y));

    protected override bool ProcessDialogKey(Keys keyData)
    {
        if (keyData == Keys.Escape) { DialogResult = DialogResult.Cancel; return true; }
        return base.ProcessDialogKey(keyData);
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (e.Button == MouseButtons.Right) { DialogResult = DialogResult.Cancel; return; }
        drag = true;
        a = b = e.Location;
        Invalidate();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        base.OnMouseMove(e);
        if (!drag) return;
        b = e.Location;
        Invalidate();
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (!drag) return;
        drag = false;
        var r = R();
        if (r.Width < 128 || r.Height < 96) { a = b = Point.Empty; Invalidate(); return; }
        Selected = new Rectangle(PointToScreen(r.Location), r.Size);
        DialogResult = DialogResult.OK;
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        using var f = Th.F(14f, FontStyle.Bold);
        if (!drag && a == b)
        {
            TextRenderer.DrawText(g, "Drag to select a region  ·  Esc to cancel  ·  minimum 128 × 96", f, ClientRectangle, Color.White, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
            return;
        }
        var r = R();
        using (var fill = new SolidBrush(Color.FromArgb(200, 200, 200)))
            g.FillRectangle(fill, r);
        using (var pen = new Pen(Th.Red, 3f))
            g.DrawRectangle(pen, r);
        string t = r.Width + " × " + r.Height;
        var sz = TextRenderer.MeasureText(t, f);
        var tag = new Rectangle(r.X, Math.Max(0, r.Y - sz.Height - 8), sz.Width + 16, sz.Height + 6);
        using (var br = new SolidBrush(Th.Red))
            g.FillRectangle(br, tag);
        TextRenderer.DrawText(g, t, f, new Point(tag.X + 8, tag.Y + 3), Color.White);
    }
}

sealed class RegionOutline : Form
{
    const int B = 3;

    public RegionOutline(Rectangle region)
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Color.Magenta;
        TransparencyKey = Color.Magenta;
        Bounds = Rectangle.Inflate(region, B, B);
    }

    protected override bool ShowWithoutActivation => true;

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.ExStyle |= 0x80000 | 0x20 | 0x80 | 0x08000000;
            return cp;
        }
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        N.SetWindowDisplayAffinity(Handle, 0x11);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        using var br = new SolidBrush(Th.Red);
        g.FillRectangle(br, 0, 0, Width, B);
        g.FillRectangle(br, 0, Height - B, Width, B);
        g.FillRectangle(br, 0, 0, B, Height);
        g.FillRectangle(br, Width - B, 0, B, Height);
    }
}

sealed class CountdownForm : Form
{
    public int Count = 3;

    public CountdownForm(Screen s)
    {
        AutoScaleMode = AutoScaleMode.None;
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        TopMost = true;
        StartPosition = FormStartPosition.Manual;
        BackColor = Th.Bg;
        DoubleBuffered = true;
        int d = Math.Max(140, (int)(Math.Min(s.Bounds.Width, s.Bounds.Height) * 0.18));
        Size = new Size(d, d);
        Location = new Point(s.Bounds.X + (s.Bounds.Width - d) / 2, s.Bounds.Y + (s.Bounds.Height - d) / 2);
        using var p = Th.Round(new RectangleF(0, 0, d, d), d / 2f);
        Region = new Region(p);
    }

    protected override bool ShowWithoutActivation => true;

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        N.SetWindowDisplayAffinity(Handle, 0x11);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var g = e.Graphics;
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        using (var pen = new Pen(Th.Red, Width * 0.04f))
            g.DrawEllipse(pen, Width * 0.03f, Height * 0.03f, Width * 0.94f, Height * 0.94f);
        using var f = new Font("Segoe UI", Width * 0.42f, FontStyle.Bold, GraphicsUnit.Pixel);
        using var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
        using var br = new SolidBrush(Th.Text);
        g.DrawString(Count.ToString(), f, br, new RectangleF(0, 0, Width, Height), sf);
    }
}

sealed class SettingsForm : BaseForm
{
    readonly Cfg s;
    readonly Func<string?> apply;
    readonly Label err = new();

    public SettingsForm(Cfg cfg, Func<string?> applyHotkeys, Icon? ico)
    {
        s = cfg;
        apply = applyHotkeys;
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.None;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = false;
        BackColor = Th.Bg;
        ForeColor = Th.Text;
        DoubleBuffered = true;
        Text = "Omicron Settings";
        if (ico != null) Icon = ico;
        const int L = 24, W = 412;
        int y = 18;

        var title = new Label { Text = "Settings", Font = Th.F(13f, FontStyle.Bold), ForeColor = Th.Text, BackColor = Th.Bg, AutoSize = true, Location = new Point(L, y) };
        var close = new OBtn { Kind = G.Close, Size = new Size(32, 32), Location = new Point(L + W - 32, y - 4) };
        close.Click += (_, _) => Close();
        Controls.Add(title);
        Controls.Add(close);
        title.MouseDown += Drag;
        MouseDown += Drag;

        Label Cap(string t, int yy)
        {
            var l = new Label { Text = t, Font = Th.F(8f, FontStyle.Bold), ForeColor = Th.Red2, BackColor = Th.Bg, AutoSize = true, Location = new Point(L, yy) };
            Controls.Add(l);
            return l;
        }

        y = 64;
        Cap("SAVE DIRECTORY", y);
        y += 22;
        var fPath = new OField { Text = s.SaveDir, Bounds = new Rectangle(L, y, 322, 36) };
        var bBrowse = new OBtn { Text = "Browse", Bounds = new Rectangle(L + 330, y, 82, 36) };
        bBrowse.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog { SelectedPath = s.SaveDir, Description = "Choose where recordings are saved" };
            if (dlg.ShowDialog(this) == DialogResult.OK)
            {
                s.SaveDir = dlg.SelectedPath;
                fPath.Text = s.SaveDir;
                s.Save();
            }
        };
        Controls.Add(fPath);
        Controls.Add(bBrowse);
        y += 52;

        Cap("AUDIO", y);
        y += 22;
        var tSys = new OToggle { Text = "Record system audio", Checked = s.SystemAudio, Bounds = new Rectangle(L, y, W, 34) };
        tSys.CheckedChanged += (_, _) => { s.SystemAudio = tSys.Checked; s.Save(); };
        y += 38;
        var tMic = new OToggle { Text = "Record microphone", Checked = s.Microphone, Bounds = new Rectangle(L, y, W, 34) };
        tMic.CheckedChanged += (_, _) => { s.Microphone = tMic.Checked; s.Save(); };
        Controls.Add(tSys);
        Controls.Add(tMic);
        y += 46;

        Cap("HOTKEYS", y);
        y += 22;
        var l1 = new Label { Text = "Start / Stop recording", Font = Th.F(10f), ForeColor = Th.Text, BackColor = Th.Bg, AutoSize = false, Bounds = new Rectangle(L, y, 220, 34), TextAlign = ContentAlignment.MiddleLeft };
        var h1 = new HotkeyBox { Mods = s.StartMods, Key = s.StartKey, Bounds = new Rectangle(L + W - 176, y, 176, 34) };
        h1.Changed += (_, _) => Rebind(h1, true);
        y += 40;
        var l2 = new Label { Text = "Pause / Resume", Font = Th.F(10f), ForeColor = Th.Text, BackColor = Th.Bg, AutoSize = false, Bounds = new Rectangle(L, y, 220, 34), TextAlign = ContentAlignment.MiddleLeft };
        var h2 = new HotkeyBox { Mods = s.PauseMods, Key = s.PauseKey, Bounds = new Rectangle(L + W - 176, y, 176, 34) };
        h2.Changed += (_, _) => Rebind(h2, false);
        Controls.Add(l1);
        Controls.Add(h1);
        Controls.Add(l2);
        Controls.Add(h2);
        y += 40;
        err.Font = Th.F(8.5f);
        err.ForeColor = Th.Red2;
        err.BackColor = Th.Bg;
        err.Bounds = new Rectangle(L, y, W, 18);
        Controls.Add(err);
        y += 26;

        Cap("EXTRAS", y);
        y += 22;
        var tCur = new OToggle { Text = "Show mouse cursor", Checked = s.ShowCursor, Bounds = new Rectangle(L, y, W, 34) };
        tCur.CheckedChanged += (_, _) => { s.ShowCursor = tCur.Checked; s.Save(); };
        y += 38;
        var tCnt = new OToggle { Text = "Countdown timer (3s)", Checked = s.Countdown, Bounds = new Rectangle(L, y, W, 34) };
        tCnt.CheckedChanged += (_, _) => { s.Countdown = tCnt.Checked; s.Save(); };
        y += 38;
        var tMin = new OToggle { Text = "Minimize to tray while recording", Checked = s.MinimizeOnRecord, Bounds = new Rectangle(L, y, W, 34) };
        tMin.CheckedChanged += (_, _) => { s.MinimizeOnRecord = tMin.Checked; s.Save(); };
        Controls.Add(tCur);
        Controls.Add(tCnt);
        Controls.Add(tMin);
        y += 52;

        var done = new OBtn { Text = "Done", Active = true, Bounds = new Rectangle(L, y, W, 40) };
        done.Click += (_, _) => Close();
        Controls.Add(done);
        y += 40 + 24;
        ClientSize = new Size(L * 2 + W, y);
    }

    void Rebind(HotkeyBox b, bool start)
    {
        int om = start ? s.StartMods : s.PauseMods, ok = start ? s.StartKey : s.PauseKey;
        if (start) { s.StartMods = b.Mods; s.StartKey = b.Key; } else { s.PauseMods = b.Mods; s.PauseKey = b.Key; }
        string? e = apply();
        if (e != null)
        {
            if (start) { s.StartMods = om; s.StartKey = ok; } else { s.PauseMods = om; s.PauseKey = ok; }
            b.Mods = om;
            b.Key = ok;
            b.Invalidate();
            apply();
            err.Text = e;
        }
        else
        {
            err.Text = "";
            s.Save();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        using var br = new SolidBrush(Th.Red);
        e.Graphics.FillRectangle(br, 24, 52, 36, 3);
    }
}

sealed class MainForm : BaseForm
{
    static readonly Quality[] Q =
    {
        new("Low", 720, 30, 3_000_000),
        new("Medium", 1080, 30, 6_000_000),
        new("High", 1080, 60, 12_000_000),
        new("Ultra", 0, 60, 20_000_000)
    };
    static readonly string[] QMenu = { "Low · 720p 30fps · 3 Mbps", "Medium · 1080p 30fps · 6 Mbps", "High · 1080p 60fps · 12 Mbps", "Ultra · Native 60fps · 20 Mbps" };
    static readonly string[] QShort = { "Low · 720p30", "Medium · 1080p30", "High · 1080p60", "Ultra · Native 60" };

    readonly Cfg s = Cfg.Load();
    readonly Icon? ico = Ico.Load();
    readonly FlowLayoutPanel flow = new();
    readonly Panel winPanel = new();
    readonly PictureBox logo = new();
    readonly Label lblBrand = new(), lblTime = new();
    readonly OBtn bRec = new(), bPause = new(), bScreen = new(), bWin = new(), bReg = new(), bGear = new(), bMin = new(), bClose = new();
    readonly ODrop dMon = new(), dQ = new();
    readonly OField fInfo = new();
    readonly NotifyIcon tray = new();
    readonly System.Windows.Forms.Timer tick = new();
    Recorder? rec;
    GraphicsCaptureItem? winItem;
    Rectangle? region;
    RegionOutline? outline;
    string lastFile = "";
    bool busy, fitting;
    int idle;

    static Padding M(int h) => new(4, (52 - h) / 2, 4, (52 - h) / 2);

    public MainForm()
    {
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        Text = "Omicron";
        FormBorderStyle = FormBorderStyle.None;
        BackColor = Th.Bg;
        ForeColor = Th.Text;
        Padding = new Padding(1);
        DoubleBuffered = true;
        MinimumSize = new Size(430, 0);
        ClientSize = new Size(1040, 70);
        if (ico != null) Icon = ico;

        flow.Dock = DockStyle.Fill;
        flow.BackColor = Th.Bg;
        flow.WrapContents = true;
        flow.FlowDirection = FlowDirection.LeftToRight;
        flow.Padding = new Padding(10, 8, 4, 8);
        winPanel.Dock = DockStyle.Right;
        winPanel.Width = 112;
        winPanel.BackColor = Th.Bg;

        logo.Size = new Size(26, 26);
        logo.SizeMode = PictureBoxSizeMode.Zoom;
        logo.Margin = new Padding(6, 13, 2, 13);
        logo.BackColor = Th.Bg;
        try { if (ico != null) logo.Image = new Icon(ico, 32, 32).ToBitmap(); } catch { }

        lblBrand.Text = "Omicron";
        lblBrand.Font = Th.F(11f, FontStyle.Bold);
        lblBrand.ForeColor = Th.Text;
        lblBrand.BackColor = Th.Bg;
        lblBrand.AutoSize = true;
        lblBrand.Margin = new Padding(2, 15, 12, 14);

        bRec.Kind = G.Rec; bRec.Pill = true; bRec.Size = new Size(44, 44); bRec.Margin = M(44);
        bPause.Kind = G.Pause; bPause.Pill = true; bPause.Size = new Size(36, 36); bPause.Margin = M(36); bPause.Enabled = false;

        lblTime.Text = "00:00:00";
        lblTime.AutoSize = false;
        lblTime.Size = new Size(96, 36);
        lblTime.TextAlign = ContentAlignment.MiddleCenter;
        lblTime.Font = new Font("Consolas", 14f, FontStyle.Bold, GraphicsUnit.Point);
        lblTime.ForeColor = Th.Text;
        lblTime.BackColor = Th.Bg;
        lblTime.Margin = M(36);

        foreach (var b in new[] { bScreen, bWin, bReg })
        {
            b.Size = new Size(68, 34);
            b.Margin = new Padding(2, 9, 2, 9);
        }
        bScreen.Text = "Screen";
        bWin.Text = "Window";
        bReg.Text = "Region";

        dMon.Size = new Size(190, 34); dMon.Margin = new Padding(6, 9, 4, 9);
        fInfo.Size = new Size(190, 34); fInfo.Margin = new Padding(6, 9, 4, 9); fInfo.Cursor = Cursors.Hand;
        dQ.Size = new Size(168, 34); dQ.Margin = new Padding(4, 9, 4, 9);
        dQ.Items = QMenu;
        dQ.Labels = QShort;
        dQ.Index = Math.Clamp(s.Preset, 0, Q.Length - 1);

        bGear.Kind = G.Gear; bGear.Bounds = new Rectangle(4, 18, 32, 32);
        bMin.Kind = G.Min; bMin.Bounds = new Rectangle(38, 18, 32, 32);
        bClose.Kind = G.Close; bClose.Bounds = new Rectangle(72, 18, 32, 32);

        flow.Controls.AddRange(new Control[] { logo, lblBrand, bRec, bPause, lblTime, bScreen, bWin, bReg, dMon, fInfo, dQ });
        winPanel.Controls.AddRange(new Control[] { bGear, bMin, bClose });
        Controls.Add(flow);
        Controls.Add(winPanel);

        foreach (Control c in new Control[] { this, flow, winPanel, logo, lblBrand, lblTime }) c.MouseDown += Drag;

        bRec.Click += async (_, _) => await ToggleRec();
        bPause.Click += (_, _) => TogglePause();
        bScreen.Click += (_, _) => SetMode(0);
        bWin.Click += (_, _) => SetMode(1);
        bReg.Click += (_, _) => SetMode(2);
        fInfo.Click += (_, _) => { if (rec == null) SetMode(s.Mode, true); };
        dMon.Changed += (_, _) => { s.Monitor = dMon.Index; s.Save(); };
        dQ.Changed += (_, _) => { s.Preset = dQ.Index; s.Save(); };
        bGear.Click += (_, _) =>
        {
            using var f = new SettingsForm(s, ApplyHotkeys, ico);
            f.ShowDialog(this);
            UpdateUi();
        };
        bMin.Click += (_, _) => HideToTray();
        bClose.Click += (_, _) => Close();

        var menu = new ContextMenuStrip { Renderer = Dark.R, BackColor = Th.Panel, ForeColor = Th.Text, ShowImageMargin = false };
        var miShow = new ToolStripMenuItem("Show Omicron") { Font = Th.F(9f, FontStyle.Bold) };
        var miRec = new ToolStripMenuItem("Start recording");
        var miPause = new ToolStripMenuItem("Pause");
        var miExit = new ToolStripMenuItem("Exit");
        foreach (var mi in new[] { miShow, miRec, miPause, miExit })
        {
            mi.ForeColor = Th.Text;
            mi.BackColor = Th.Panel;
            mi.Padding = new Padding(6);
        }
        menu.Items.AddRange(new ToolStripItem[] { miShow, new ToolStripSeparator(), miRec, miPause, new ToolStripSeparator(), miExit });
        menu.Opening += (_, _) =>
        {
            miRec.Text = rec == null ? "Start recording" : "Stop recording";
            miPause.Enabled = rec != null;
            miPause.Text = rec?.IsPaused == true ? "Resume" : "Pause";
        };
        miShow.Click += (_, _) => ShowFromTray();
        miRec.Click += async (_, _) => await ToggleRec();
        miPause.Click += (_, _) => TogglePause();
        miExit.Click += (_, _) => Close();
        tray.Icon = ico ?? SystemIcons.Application;
        tray.Text = "Omicron";
        tray.ContextMenuStrip = menu;
        tray.Visible = true;
        tray.MouseClick += (_, e) => { if (e.Button == MouseButtons.Left) ShowFromTray(); };
        tray.BalloonTipClicked += (_, _) =>
        {
            try { if (File.Exists(lastFile)) Process.Start("explorer.exe", "/select,\"" + lastFile + "\""); } catch { }
        };

        tick.Interval = 250;
        tick.Tick += OnTick;
        tick.Start();
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged += OnDisplayChanged;

        RefreshMonitors();
        UpdateUi();
    }

    void OnDisplayChanged(object? sender, EventArgs e)
    {
        if (IsHandleCreated && !IsDisposed) BeginInvoke(new Action(RefreshMonitors));
    }

    void RefreshMonitors()
    {
        var sc = Screen.AllScreens;
        var items = new string[sc.Length];
        for (int i = 0; i < sc.Length; i++)
            items[i] = "Display " + (i + 1) + " · " + sc[i].Bounds.Width + "×" + sc[i].Bounds.Height + (sc[i].Primary ? " ★" : "");
        dMon.Items = items;
        dMon.Index = Math.Clamp(s.Monitor, 0, items.Length - 1);
        dMon.Invalidate();
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        N.SetWindowDisplayAffinity(Handle, 0x11);
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        var wa = Screen.PrimaryScreen!.WorkingArea;
        if (Width > wa.Width - 40) Width = wa.Width - 40;
        Location = new Point(wa.Left + (wa.Width - Width) / 2, wa.Top + 24);
        FitHeight();
        string? err = ApplyHotkeys();
        if (err != null) tray.ShowBalloonTip(4000, "Omicron", err, ToolTipIcon.Warning);
        N.TrimMemory();
    }

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        FitHeight();
    }

    void FitHeight()
    {
        if (fitting || !IsHandleCreated) return;
        fitting = true;
        try
        {
            int w = ClientSize.Width - Padding.Horizontal - winPanel.Width;
            int h = flow.GetPreferredSize(new Size(Math.Max(w, 50), 0)).Height + Padding.Vertical;
            if (h != ClientSize.Height) ClientSize = new Size(ClientSize.Width, h);
        }
        finally { fitting = false; }
    }

    protected override CreateParams CreateParams
    {
        get
        {
            var cp = base.CreateParams;
            cp.Style |= 0x20000;
            return cp;
        }
    }

    protected override void WndProc(ref Message m)
    {
        if (m.Msg == 0x84)
        {
            long lp = m.LParam.ToInt64();
            var p = PointToClient(new Point((short)(lp & 0xFFFF), (short)((lp >> 16) & 0xFFFF)));
            int edge = Math.Max(4, (int)(6 * DeviceDpi / 96f));
            if (p.X < edge) { m.Result = (IntPtr)10; return; }
            if (p.X >= Width - edge) { m.Result = (IntPtr)11; return; }
        }
        else if (m.Msg == 0x0312)
        {
            int id = m.WParam.ToInt32();
            BeginInvoke(new Action(() =>
            {
                if (id == 1) _ = ToggleRec();
                else if (id == 2) TogglePause();
            }));
        }
        base.WndProc(ref m);
    }

    public string? ApplyHotkeys()
    {
        N.UnregisterHotKey(Handle, 1);
        N.UnregisterHotKey(Handle, 2);
        var errs = new List<string>();
        if (!N.RegisterHotKey(Handle, 1, (uint)s.StartMods | 0x4000, (uint)s.StartKey)) errs.Add(Hk.Fmt(s.StartMods, s.StartKey));
        if (!N.RegisterHotKey(Handle, 2, (uint)s.PauseMods | 0x4000, (uint)s.PauseKey)) errs.Add(Hk.Fmt(s.PauseMods, s.PauseKey));
        return errs.Count == 0 ? null : string.Join(", ", errs) + " unavailable (already in use)";
    }

    void Msg(string text) => MessageBox.Show(this, text, "Omicron", MessageBoxButtons.OK, MessageBoxIcon.Warning);

    void HideToTray()
    {
        Hide();
        N.TrimMemory();
    }

    void ShowFromTray()
    {
        if (!Visible) Show();
        if (WindowState == FormWindowState.Minimized) WindowState = FormWindowState.Normal;
        Activate();
    }

    void UpdateUi()
    {
        bool recording = rec != null;
        bool paused = recording && rec!.IsPaused;
        bScreen.Active = s.Mode == 0;
        bWin.Active = s.Mode == 1;
        bReg.Active = s.Mode == 2;
        dMon.Visible = s.Mode == 0;
        fInfo.Visible = s.Mode != 0;
        fInfo.Text = s.Mode == 1
            ? (winItem != null ? winItem.DisplayName : "Click to choose a window")
            : (region is Rectangle r ? "Region " + r.Width + " × " + r.Height : "Click to select a region");
        foreach (Control c in new Control[] { bScreen, bWin, bReg, dMon, dQ, fInfo }) c.Enabled = !recording;
        bRec.Kind = recording ? G.Stop : G.Rec;
        bRec.Invalidate();
        bPause.Enabled = recording;
        bPause.Kind = paused ? G.Play : G.Pause;
        bPause.Invalidate();
        lblTime.ForeColor = recording ? (paused ? Th.Muted : Th.Red2) : Th.Text;
        BorderColor = recording ? (paused ? Th.Muted : Th.Red) : Th.Line;
        Invalidate();
        FitHeight();
    }

    void OnTick(object? sender, EventArgs e)
    {
        if (rec != null)
        {
            var t = rec.Elapsed;
            string txt = string.Format("{0:00}:{1:00}:{2:00}", (int)t.TotalHours, t.Minutes, t.Seconds);
            lblTime.Text = txt;
            tray.Text = (rec.IsPaused ? "Omicron · Paused " : "Omicron · Recording ") + txt;
            idle = 0;
            if (rec.Fault != null && !busy)
            {
                string f = rec.Fault;
                _ = StopRec();
                tray.ShowBalloonTip(4000, "Omicron", "Recording stopped: " + f, ToolTipIcon.Error);
            }
        }
        else if (++idle >= 60)
        {
            idle = 0;
            if (!busy) N.TrimMemory();
        }
    }

    void TogglePause()
    {
        if (rec == null) return;
        if (rec.IsPaused) rec.Resume(); else rec.Pause();
        UpdateUi();
    }

    async void SetMode(int m, bool forcePick = false)
    {
        if (rec != null || busy) return;
        bool again = s.Mode == m || forcePick;
        s.Mode = m;
        s.Save();
        UpdateUi();
        try
        {
            if (m == 1 && (again || winItem == null)) await PickWindow();
            else if (m == 2 && (again || region == null)) await PickRegion();
        }
        catch (Exception ex) { Msg(ex.Message); }
    }

    async Task PickWindow()
    {
        if (!Visible) ShowFromTray();
        var picker = new GraphicsCapturePicker();
        InitializeWithWindow.Initialize(picker, Handle);
        var item = await picker.PickSingleItemAsync();
        if (item != null)
        {
            winItem = item;
            item.Closed += (sender, _) =>
            {
                if (IsDisposed) return;
                BeginInvoke(new Action(() =>
                {
                    if (!ReferenceEquals(winItem, sender)) return;
                    winItem = null;
                    if (rec != null) _ = StopRec();
                    UpdateUi();
                }));
            };
        }
        UpdateUi();
    }

    async Task PickRegion()
    {
        bool vis = Visible;
        Hide();
        await Task.Delay(180);
        Rectangle? sel = null;
        using (var f = new RegionSelector())
        {
            if (f.ShowDialog() == DialogResult.OK) sel = f.Selected;
        }
        if (vis) { Show(); Activate(); }
        if (sel != null) region = sel;
        UpdateUi();
    }

    async Task Countdown(Screen scr)
    {
        using var f = new CountdownForm(scr);
        f.Show();
        for (int i = 3; i >= 1; i--)
        {
            f.Count = i;
            f.Invalidate();
            f.Update();
            await Task.Delay(1000);
        }
        f.Close();
        await Task.Delay(150);
    }

    async Task ToggleRec()
    {
        try
        {
            if (rec == null) await StartRec(); else await StopRec();
        }
        catch (Exception ex)
        {
            busy = false;
            Msg(ex.Message);
        }
    }

    async Task StartRec()
    {
        if (busy || rec != null) return;
        busy = true;
        try
        {
            if (!GraphicsCaptureSession.IsSupported())
            {
                Msg("Windows Graphics Capture is not supported on this system.");
                return;
            }
            GraphicsCaptureItem? item = null;
            Rectangle? crop = null;
            Rectangle? shown = null;
            Screen scr = Screen.FromControl(this);
            if (s.Mode == 0)
            {
                var all = Screen.AllScreens;
                scr = all[Math.Clamp(s.Monitor, 0, all.Length - 1)];
                item = N.ItemForMonitor(N.MonitorOf(scr.Bounds));
            }
            else if (s.Mode == 1)
            {
                if (winItem == null) await PickWindow();
                item = winItem;
                if (item == null) return;
            }
            else
            {
                if (region == null) await PickRegion();
                if (region == null) return;
                scr = Screen.FromRectangle(region.Value);
                var inter = Rectangle.Intersect(region.Value, scr.Bounds);
                if (inter.Width < 64 || inter.Height < 64)
                {
                    Msg("The selected region is outside the display. Please select it again.");
                    region = null;
                    UpdateUi();
                    return;
                }
                crop = new Rectangle(inter.X - scr.Bounds.X, inter.Y - scr.Bounds.Y, inter.Width, inter.Height);
                shown = inter;
                item = N.ItemForMonitor(N.MonitorOf(scr.Bounds));
            }
            if (s.Countdown) await Countdown(scr);
            Directory.CreateDirectory(s.SaveDir);
            string path = Path.Combine(s.SaveDir, "Omicron_" + DateTime.Now.ToString("yyyyMMdd_HHmmss") + ".mp4");
            var r = new Recorder();
            var q = Q[Math.Clamp(s.Preset, 0, Q.Length - 1)];
            bool sys = s.SystemAudio, mic = s.Microphone, cur = s.ShowCursor;
            var it = item;
            var cr = crop;
            try { await Task.Run(() => r.Start(it, cr, q, path, cur, sys, mic)); }
            catch (Exception ex)
            {
                Msg("Couldn't start recording:\n" + ex.Message);
                return;
            }
            rec = r;
            lastFile = path;
            if (shown != null)
            {
                outline = new RegionOutline(shown.Value);
                outline.Show();
            }
            lblTime.Text = "00:00:00";
            UpdateUi();
            if (r.Warning.Length > 0) tray.ShowBalloonTip(3500, "Omicron", r.Warning.Trim(), ToolTipIcon.Warning);
            if (s.MinimizeOnRecord) HideToTray();
        }
        finally { busy = false; }
    }

    async Task StopRec()
    {
        if (busy || rec == null) return;
        busy = true;
        var r = rec;
        bool ok = false;
        try
        {
            bRec.Enabled = false;
            await Task.Run(r.Stop);
            ok = true;
        }
        catch (Exception ex) { Msg(ex.Message); }
        finally
        {
            rec = null;
            outline?.Close();
            outline = null;
            busy = false;
            bRec.Enabled = true;
            tray.Text = "Omicron";
            UpdateUi();
        }
        ShowFromTray();
        if (ok && File.Exists(r.FilePath) && new FileInfo(r.FilePath).Length > 0)
            tray.ShowBalloonTip(4000, "Omicron", "Saved " + Path.GetFileName(r.FilePath) + " — click to show in folder", ToolTipIcon.Info);
        N.TrimMemory();
    }

    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (rec != null)
        {
            e.Cancel = true;
            if (!busy) _ = StopThenClose();
            return;
        }
        if (busy) { e.Cancel = true; return; }
        base.OnFormClosing(e);
        tick.Stop();
        N.UnregisterHotKey(Handle, 1);
        N.UnregisterHotKey(Handle, 2);
        Microsoft.Win32.SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        s.Save();
        tray.Visible = false;
        tray.Dispose();
    }

    async Task StopThenClose()
    {
        await StopRec();
        if (rec == null) Close();
    }
}
