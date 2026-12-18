using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Drawing.Text;
using System.IO;
using System.Threading;
using System.Windows.Forms;

namespace Curio {
static class Ui {
    public static float Scale = 1f;
    public static int Px(float v) { return (int)Math.Round(v * Scale); }
    public static Color Base = C("#1f323b"), Side = C("#182a32"), Raised = C("#2b434d"), Line = C("#3f5c67"),
        Ink = C("#f0f4ee"), Soft = C("#a9bfc1"), Butter = C("#f3c65b");
    public static Color C(string hex) { try { return ColorTranslator.FromHtml(hex); } catch (Exception) { return Color.Gray; } }
    public static Color A(Color c, int a) { return Color.FromArgb(a, c); }

    static readonly Dictionary<string, Font> fonts = new Dictionary<string, Font>();
    static string Pick(params string[] names) {
        foreach (string n in names) try { using (var f = new FontFamily(n)) return n; } catch (ArgumentException) { }
        return FontFamily.GenericSansSerif.Name;
    }
    static string body, head, cjk, kor;
    public static Font F(string text, float size, bool heading, bool bold) { lock (fonts) {
        if (body == null) {
            body = Pick("Segoe UI", "Open Sans"); head = Pick("Bahnschrift", "Segoe UI", "Open Sans");
            kor = Pick("Malgun Gothic", "Noto Sans CJK KR"); cjk = Pick("Microsoft YaHei UI", "Microsoft YaHei", "Noto Sans CJK SC");
        }
        string fam = heading ? head : body;
        foreach (char ch in text ?? "") {
            if ((ch >= 0xAC00 && ch <= 0xD7A3) || (ch >= 0x1100 && ch <= 0x11FF) || (ch >= 0x3130 && ch <= 0x318F)) { fam = kor; break; }
            if (ch >= 0x3040 && ch <= 0x9FFF) { fam = cjk; break; }
        }
        string key = fam + size + bold + Scale; Font f;
        if (!fonts.TryGetValue(key, out f)) fonts[key] = f = new Font(fam, Math.Max(1, size * Scale), bold ? FontStyle.Bold : FontStyle.Regular, GraphicsUnit.Pixel);
        return f;
    } }
    public static void Setup(Graphics g) {
        g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
        g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality;
    }
    public static GraphicsPath Round(RectangleF r, float rad) {
        var p = new GraphicsPath(); float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
        if (d < 1) { p.AddRectangle(r); return p; }
        p.AddArc(r.X, r.Y, d, d, 180, 90); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure(); return p;
    }
    public static void Fill(Graphics g, RectangleF r, float rad, Color c) { using (var b = new SolidBrush(c)) using (var p = Round(r, rad * Scale)) g.FillPath(b, p); }
    public static void Stroke(Graphics g, RectangleF r, float rad, Color c, float w) { using (var b = new Pen(c, w * Scale)) using (var p = Round(r, rad * Scale)) g.DrawPath(b, p); }
    // An enamel pin: each set's marker.
    public static void Pin(Graphics g, float cx, float cy, float rad, Color c) {
        rad *= Scale; using (var b = new SolidBrush(c)) g.FillEllipse(b, cx - rad, cy - rad, rad * 2, rad * 2);
        if (rad >= 5) using (var p = new Pen(Color.FromArgb(130, 255, 255, 255), Math.Max(1, rad * .22f))) g.DrawArc(p, cx - rad * .58f, cy - rad * .58f, rad * 1.16f, rad * 1.16f, 190, 80);
    }
    static StringFormat Fmt(StringAlignment h, StringAlignment v, bool wrap) {
        var f = new StringFormat(); f.Alignment = h; f.LineAlignment = v; f.Trimming = StringTrimming.EllipsisCharacter;
        f.FormatFlags = wrap ? StringFormatFlags.LineLimit : StringFormatFlags.NoWrap; return f;
    }
    public static void Text(Graphics g, string s, RectangleF r, float size, Color c, bool heading = false, bool bold = false, StringAlignment h = StringAlignment.Near, StringAlignment v = StringAlignment.Center, bool wrap = false) {
        if (!wrap) s = Trim(g, s, r.Width, size, heading, bold);
        using (var f = Fmt(h, v, wrap)) using (var b = new SolidBrush(c)) g.DrawString(s, F(s, size, heading, bold), b, r, f);
    }
    static readonly Dictionary<string, string> trims = new Dictionary<string, string>();
    static string Trim(Graphics g, string s, float w, float size, bool heading, bool bold) {
        if (string.IsNullOrEmpty(s)) return ""; string key = s + "|" + (int)w + "|" + size + heading + bold, o; if (trims.TryGetValue(key, out o)) return o;
        if (trims.Count > 4000) trims.Clear(); o = s;
        if (Width(g, s, size, heading, bold) > w + 1) { int lo = 0, hi = s.Length; while (lo < hi) { int m = (lo + hi + 1) / 2; if (Width(g, s.Substring(0, m).TrimEnd() + "…", size, heading, bold) <= w + 1) lo = m; else hi = m - 1; } if (lo > 0 && char.IsHighSurrogate(s[lo - 1])) lo--; o = s.Substring(0, lo).TrimEnd() + "…"; }
        return trims[key] = o;
    }
    public static float Width(Graphics g, string s, float size, bool heading = false, bool bold = false) { return g.MeasureString(s, F(s, size, heading, bold), 4000).Width; }
    public static void Shadowed(Graphics g, string s, RectangleF r, float size) {
        for (int x = -1; x <= 1; x++) for (int y = -1; y <= 2; y++) if (x != 0 || y != 0)
            Text(g, s, new RectangleF(r.X + x, r.Y + y, r.Width, r.Height), size, Color.FromArgb(70, 0, 0, 0), false, false, StringAlignment.Center, StringAlignment.Near, true);
        Text(g, s, r, size, Color.White, false, false, StringAlignment.Center, StringAlignment.Near, true);
    }
}

static class Icons {
    static readonly Dictionary<string, Bitmap> raw = new Dictionary<string, Bitmap>();
    static readonly Dictionary<string, Bitmap> sized = new Dictionary<string, Bitmap>();
    static readonly Queue<Item> queue = new Queue<Item>(); static readonly HashSet<string> asked = new HashSet<string>();
    static Thread worker; static readonly AutoResetEvent wake = new AutoResetEvent(false);
    public static event Action Loaded; public static Control Sync;
    static System.Windows.Forms.Timer flush; static volatile bool fresh;

    public static void Start(Control sync) {
        Sync = sync;
        flush = new System.Windows.Forms.Timer { Interval = 150 }; flush.Tick += (s, e) => { if (fresh) { fresh = false; if (Loaded != null) Loaded(); } }; flush.Start();
        worker = new Thread(Work) { IsBackground = true }; if (Native.Win) worker.SetApartmentState(ApartmentState.STA); worker.Start();
    }
    public static void Forget(Func<string, bool> gone) {
        lock (raw) {
            foreach (string k in new List<string>(raw.Keys)) if (gone(k)) { raw.Remove(k); asked.Remove(k); }
            foreach (string k in new List<string>(sized.Keys)) if (gone(k.Substring(k.IndexOf('|') + 1))) sized.Remove(k);
        }
    }
    public static void Poke() { fresh = true; }
    public static Bitmap Copy(string id) { lock (raw) { Bitmap b; return raw.TryGetValue(id, out b) ? new Bitmap(b) : null; } }
    static void Work() {
        while (true) {
            Item i = null; lock (raw) if (queue.Count > 0) i = queue.Dequeue();
            if (i == null) { wake.WaitOne(); continue; }
            Bitmap b = null; try { b = Load(i); } catch (Exception) { }
            lock (raw) raw[i.Id] = b ?? Blank(i);
            fresh = true;
        }
    }
    static Bitmap Load(Item i) {
        string pic = Pics.Of(i.Id) ?? Art.Auto(i); if (pic != null) { string x = Path.GetExtension(pic).ToLowerInvariant(); if (x == ".exe" || x == ".ico") { var e = Shell(pic, true); if (e != null) return e; } else using (var m = new MemoryStream(File.ReadAllBytes(pic))) using (var t = new Bitmap(m)) return Trim(new Bitmap(t)); }
        if (!Native.Win) { Thread.Sleep(2); Art.Want(i); return Blank(i); }
        var own = Own(i); bool poor = own == null || Math.Max(own.Width, own.Height) < 56 || i.Game && i.Icon.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && Native.ExtractIconEx(i.Icon, -1, IntPtr.Zero, IntPtr.Zero, 0) == 0;
        if (!poor || i.HubId == "") return own;
        // Small or missing icon: ask for a proper one, and meanwhile use the game program's own if that is sharper.
        Art.Want(i); string x2 = i.Icon; if (!i.Game && x2.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && File.Exists(x2) && !Play.Skip(Path.GetFileName(x2)) && !Path.GetFileName(x2).StartsWith("crs-", StringComparison.OrdinalIgnoreCase) && !Path.GetFileName(x2).StartsWith("busybox", StringComparison.OrdinalIgnoreCase) && Native.ExtractIconEx(x2, -1, IntPtr.Zero, IntPtr.Zero, 0) > 0) { var g = Shell(x2, true); if (g != null && (own == null || g.Width > own.Width * 1.4f)) return g; }
        return own;
    }
    static Bitmap Own(Item i) {
        if (i.Game) {
            string ic = i.Icon; int c = ic.LastIndexOf(','); if (c > 2) ic = ic.Substring(0, c);
            foreach (string f in new[] { ic, i.Exe }) {
                if (string.IsNullOrEmpty(f) || !File.Exists(f)) continue; string x = Path.GetExtension(f).ToLowerInvariant();
                if (x == ".png" || x == ".jpg" || x == ".jpeg" || x == ".bmp") { using (var m = new MemoryStream(File.ReadAllBytes(f))) using (var t = new Bitmap(m)) return Trim(new Bitmap(t)); }
                var g = Shell(f, true); if (g != null) return g;
            }
            return null;
        }
        return Shell(i.Id, i.Kind == ".lnk" || i.Kind == ".url" || i.Kind == ".exe");
    }
    static Bitmap Shell(string path, bool only) {
        // == ".lnk" || i.Kind == ".url" || i.Kind == ".exe"; 
        Bitmap best = null; float bestPx = 0;
        // Ask for several sizes. A small icon padded out to a big canvas has fewer real pixels than the same icon asked for at its own size.
        foreach (int want in new[] { Math.Min(256, Ui.Px(96)), 64, 48, 32 }) {
            var b = Native.ShellIcon(path, want, only); if (b == null) continue; var r = Content(b); float px = Math.Max(r.Width, r.Height), fill = px / Math.Max(b.Width, b.Height);
            if (px > bestPx * 1.1f) { best = b; bestPx = px; } if (fill > .6f) break;
        }
        return Trim(best);
    }
    // Where the picture really is. Windows pads small icons with empty space and may draw a thin frame round the edge;
    // if there is an empty gap inside that frame, the frame is ignored.
    public static Rectangle Content(Bitmap b) {
        int w = b.Width, h = b.Height; var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        var px = new int[w * h]; System.Runtime.InteropServices.Marshal.Copy(d.Scan0, px, 0, px.Length); b.UnlockBits(d);
        Rectangle all = Box(px, w, h, 0); int m = Math.Max(2, Math.Min(w, h) / 14); Rectangle inner = Box(px, w, h, m);
        bool gap = inner.Width > 0 && inner.Left > m && inner.Top > m && inner.Right < w - m && inner.Bottom < h - m;
        return gap ? inner : all;
    }
    static Rectangle Box(int[] px, int w, int h, int skip) {
        int l = w, t = h, r = -1, b = -1;
        for (int y = skip; y < h - skip; y++) for (int x = skip; x < w - skip; x++) if (((px[y * w + x] >> 24) & 255) > 28) { if (x < l) l = x; if (x > r) r = x; if (y < t) t = y; if (y > b) b = y; }
        return r < 0 ? Rectangle.Empty : Rectangle.FromLTRB(l, t, r + 1, b + 1);
    }
    // Crops to the picture so every icon fills its space equally.
    public static Bitmap Trim(Bitmap b) {
        if (b == null) return null; var r = Content(b); if (r.Width == 0) return null; int m = Math.Max(r.Width, r.Height);
        if (m >= Math.Max(b.Width, b.Height) * .95f) return b;
        var o = new Bitmap(m, m, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(o)) g.DrawImage(b, new Rectangle((m - r.Width) / 2, (m - r.Height) / 2, r.Width, r.Height), r, GraphicsUnit.Pixel);
        return o;
    }
    static Bitmap Blank(Item i) {
        var b = new Bitmap(96, 96, PixelFormat.Format32bppPArgb); int h = 0; foreach (char c in i.Id) h = (h * 31 + c) & 0xffffff;
        Color col = Ui.C(Store.Palette[h % Store.Palette.Length]); float s = Ui.Scale;
        using (var g = Graphics.FromImage(b)) {
            g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.AntiAlias;
            using (var br = new SolidBrush(col)) using (var p = Ui.Round(new RectangleF(6, 6, 84, 84), 18)) g.FillPath(br, p);
            string n = i.Name.Length > 0 ? i.Name.Substring(0, 1).ToUpper() : "?";
            using (var f = new Font(Ui.F(n, 12, true, true).FontFamily, 46, FontStyle.Bold, GraphicsUnit.Pixel)) using (var br = new SolidBrush(Ui.Side)) using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center }) g.DrawString(n, f, br, new RectangleF(0, 2, 96, 96), sf);
        }
        return b;
    }
    public static Bitmap Get(Item i, int size) {
        lock (raw) {
            Bitmap b, s; string key = size + "|" + i.Id;
            if (sized.TryGetValue(key, out s)) return s;
            if (!raw.TryGetValue(i.Id, out b)) { if (asked.Add(i.Id)) { queue.Enqueue(i); wake.Set(); } return null; }
            if (sized.Count > 1500) sized.Clear();
            s = new Bitmap(size, size, PixelFormat.Format32bppPArgb);
            using (var g = Graphics.FromImage(s)) { Ui.Setup(g); float k = Math.Min(size / (float)b.Width, size / (float)b.Height); g.DrawImage(b, new RectangleF((size - b.Width * k) / 2, (size - b.Height * k) / 2, b.Width * k, b.Height * k)); }
            sized[key] = s; return s;
        }
    }
    public static void Draw(Graphics g, Item i, int x, int y, int size, float alpha = 1f) {
        var b = Get(i, size);
        if (b == null) { Ui.Fill(g, new RectangleF(x + size * .1f, y + size * .1f, size * .8f, size * .8f), 10, Color.FromArgb((int)(40 * alpha), 255, 255, 255)); return; }
        if (alpha >= 1) { g.DrawImage(b, new Rectangle(x, y, size, size)); return; }
        using (var ia = new ImageAttributes()) { var m = new ColorMatrix(); m.Matrix33 = alpha; ia.SetColorMatrix(m); g.DrawImage(b, new Rectangle(x, y, size, size), 0, 0, size, size, GraphicsUnit.Pixel, ia); }
    }
}

// A borderless window with per-pixel transparency. Fully transparent pixels let clicks through to whatever is underneath.
class LayeredForm : Form {
    protected readonly bool Activates; IntPtr dib, dc, old; protected Bitmap Buf; bool pending; public byte Opacity255 = 255;
    public LayeredForm(bool activates) {
        Activates = activates; FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; StartPosition = FormStartPosition.Manual; AutoScaleMode = AutoScaleMode.None;
        if (!Native.Win) SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer, true);
    }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; if (Native.Win) c.ExStyle |= 0x80000 | 0x80 | (Activates || ClickActivates ? 0 : 0x08000000); return c; } }
    protected virtual bool ClickActivates { get { return false; } }
    protected override bool ShowWithoutActivation { get { return !Activates; } }
    protected virtual void Render(Graphics g) { }
    public void Dirty() {
        if (pending || !IsHandleCreated || IsDisposed) return; pending = true;
        BeginInvoke((Action)(() => { pending = false; if (!IsDisposed) Redraw(); }));
    }
    void Free() {
        if (Buf != null) { Buf.Dispose(); Buf = null; }
        if (dc != IntPtr.Zero) { Native.SelectObject(dc, old); Native.DeleteDC(dc); Native.DeleteObject(dib); dc = IntPtr.Zero; }
    }
    public void Redraw() {
        int w = Math.Max(1, Width), h = Math.Max(1, Height);
        if (Buf == null || Buf.Width != w || Buf.Height != h) {
            Free();
            if (Native.Win) {
                var bi = Native.Header(w, h); IntPtr bits; dib = Native.CreateDIBSection(IntPtr.Zero, ref bi, 0, out bits, IntPtr.Zero, 0);
                if (dib == IntPtr.Zero) return;
                dc = Native.CreateCompatibleDC(IntPtr.Zero); old = Native.SelectObject(dc, dib);
                Buf = new Bitmap(w, h, w * 4, PixelFormat.Format32bppPArgb, bits);
            } else Buf = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
        }
        using (var g = Graphics.FromImage(Buf)) { g.Clear(Color.Transparent); Ui.Setup(g); Render(g); g.Flush(FlushIntention.Sync); }
        Push();
    }
    public void Push() {
        if (!Native.Win) { Invalidate(); return; }
        if (dc == IntPtr.Zero) return;
        Native.POINT d, s; d.X = Left; d.Y = Top; s.X = s.Y = 0; Native.SIZE z; z.W = Buf.Width; z.H = Buf.Height;
        Native.BLEND b; b.Op = 0; b.Flags = 0; b.Alpha = Opacity255; b.Format = 1;
        Native.UpdateLayeredWindow(Handle, IntPtr.Zero, ref d, ref z, dc, ref s, 0, ref b, 2);
    }
    protected override void OnPaint(PaintEventArgs e) { if (!Native.Win && Buf != null) { e.Graphics.Clear(Ui.C("#5b7f8c")); if (Back != null) e.Graphics.DrawImageUnscaled(Back, -Left, -Top); e.Graphics.DrawImageUnscaled(Buf, 0, 0); } }
    static readonly Bitmap Back = TestWallpaper();
    static Bitmap TestWallpaper() { string f = Environment.GetEnvironmentVariable("CURIO_TEST_BG"); if (f == null) return null; using (var b = new Bitmap(f)) { var o = new Bitmap(b.Width, b.Height, PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(o)) g.DrawImage(b, 0, 0, b.Width, b.Height); return o; } }
    protected override void OnPaintBackground(PaintEventArgs e) { }
    protected override void Dispose(bool d) { Free(); base.Dispose(d); }
}

class Dark : ProfessionalColorTable {
    public override Color ToolStripDropDownBackground { get { return Ui.Raised; } }
    public override Color ImageMarginGradientBegin { get { return Ui.Raised; } }
    public override Color ImageMarginGradientMiddle { get { return Ui.Raised; } }
    public override Color ImageMarginGradientEnd { get { return Ui.Raised; } }
    public override Color MenuItemSelected { get { return Ui.Line; } }
    public override Color MenuItemSelectedGradientBegin { get { return Ui.Line; } }
    public override Color MenuItemSelectedGradientEnd { get { return Ui.Line; } }
    public override Color MenuItemBorder { get { return Ui.Line; } }
    public override Color MenuBorder { get { return Ui.Line; } }
    public override Color SeparatorDark { get { return Ui.Line; } }
    public override Color SeparatorLight { get { return Ui.Raised; } }
    public override Color CheckBackground { get { return Ui.Line; } }
    public override Color CheckSelectedBackground { get { return Ui.Line; } }
    public override Color CheckPressedBackground { get { return Ui.Line; } }
    public override Color ButtonSelectedBorder { get { return Ui.Butter; } }
}
class DarkRenderer : ToolStripProfessionalRenderer {
    public DarkRenderer() : base(new Dark()) { }
    protected override void OnRenderItemText(ToolStripItemTextRenderEventArgs e) { e.TextColor = e.Item.Enabled ? Ui.Ink : Ui.Soft; base.OnRenderItemText(e); }
    protected override void OnRenderArrow(ToolStripArrowRenderEventArgs e) { e.ArrowColor = Ui.Soft; base.OnRenderArrow(e); }
}
static class Menus {
    public static ContextMenuStrip New() { return Dress(new ContextMenuStrip()); }
    static void Soften(ToolStripDropDown d) { if (Native.Win) d.Opened += (s, e) => { try { int r = 2; Native.DwmSetWindowAttribute(d.Handle, 33, ref r, 4); } catch (Exception) { } }; }
    static T Dress<T>(T m) where T : ToolStrip { var dd = m as ToolStripDropDown; if (dd != null) Soften(dd); m.Renderer = new DarkRenderer(); m.Font = Ui.F("", 13, false, false); m.ForeColor = Ui.Ink; return m; }
    public static ToolStripMenuItem Add(ToolStripItemCollection c, string text, Action a, bool check = false) {
        var i = new ToolStripMenuItem(text.Replace("&", "&&")) { Checked = check, ForeColor = Ui.Ink }; if (a != null) i.Click += (s, e) => a(); c.Add(i);
        Soften(i.DropDown); i.DropDown.Renderer = new DarkRenderer(); i.DropDown.ForeColor = Ui.Ink; return i;
    }
    public static Image Dot(string color) { var b = new Bitmap(16, 16); using (var g = Graphics.FromImage(b)) { Ui.Setup(g); using (var br = new SolidBrush(Ui.C(color))) g.FillEllipse(br, 3, 3, 10, 10); } return b; }

    public static ContextMenuStrip ForIcons(List<Item> items, SetDef from, IWin32Window owner) {
        var m = New(); var ids = items.ConvertAll(i => i.Id); bool one = items.Count == 1;
        if (one) {
            var it = items[0]; string played = Play.Say(it), doneTo = Trophy.Say(it); if (doneTo != "") played = played == "" ? doneTo : played + ". " + doneTo; if (played != "") { m.Items.Add(new ToolStripMenuItem(played) { Enabled = false }); m.Items.Add(new ToolStripSeparator()); }
            Add(m.Items, "Open", () => App.Launch(items[0]));
            if (it.Kind == ".lnk" || it.Kind == ".exe" || it.Game && it.Exe != "") Add(m.Items, "Run as administrator", () => WinShell.Admin(it));
            if (!items[0].Shell && (!items[0].Game || items[0].Exe != "" || items[0].Folder != "")) Add(m.Items, "Open file location", () => App.Reveal(items[0]));
            var ci = Add(m.Items, "Change look", null); foreach (var o in new[] { new[] { "Icon", "Icon…" }, new[] { "Logo", "Logo…" }, new[] { "Hero", "Background…" } }) { string kd = o[0]; Add(ci.DropDownItems, o[1], () => { using (var f = new ArtPicker(it, kd)) f.Run(); }); }
            if (!it.Shell && !it.Game) Add(m.Items, "Copy", () => WinShell.Copy(new[] { it.Id }));
            m.Items.Add(new ToolStripSeparator());
            Add(m.Items, "Rename label…", () => { string n = Ask.Text(owner, "Rename label", "Only the name shown in Curio changes.", Store.NameOf(items[0])); if (n != null) { if (n == "" || n == items[0].Name) Store.S.Names.Remove(items[0].Id); else Store.S.Names[items[0].Id] = n; Store.Commit(); } });
            m.Items.Add(new ToolStripSeparator());
        }
        var move = Add(m.Items, one ? "Move to" : "Move " + items.Count + " icons to", null);
        foreach (var s in Store.S.Sets) { var t = s; Add(move.DropDownItems, s.Name, () => Store.Put(ids, t, false)).Image = Dot(s.Color); }
        if (Store.S.Sets.Count > 0) move.DropDownItems.Add(new ToolStripSeparator());
        Add(move.DropDownItems, "New set…", () => { string n = Ask.Text(owner, "New set", "Name this set.", ""); if (!string.IsNullOrEmpty(n)) Store.Put(ids, Store.NewSet(n), false); });
        Trophy.Menu(m.Items, items); var also = Add(m.Items, "Shown in", null);
        foreach (var s in Store.S.Sets) {
            var t = s; bool all = ids.TrueForAll(i => t.Items.Contains(i));
            Add(also.DropDownItems, s.Name, () => { if (all) Store.TakeOut(ids, t); else Store.Put(ids, t, true); }, all);
        }
        also.Enabled = Store.S.Sets.Count > 0;
        Folders.Menu(m.Items, from, ids, owner);
        m.Items.Add(new ToolStripSeparator());
        if (from != null && !Store.Auto(from)) Add(m.Items, "Remove from " + from.Name, () => Store.TakeOut(ids, from));
        bool hid = ids.TrueForAll(i => Store.S.Hidden.Contains(i));
        Add(m.Items, hid ? "Stop hiding" : "Hide in Curio", () => { foreach (string i in ids) { Store.S.Hidden.Remove(i); if (!hid) Store.S.Hidden.Add(i); } Store.Commit(); });
        string file = one ? (items[0].Game ? items[0].Exe : items[0].Id) : "";
        if (file != "") { m.Items.Add(new ToolStripSeparator()); Add(m.Items, "Properties", () => WinShell.Properties(file)); Add(m.Items, "More Windows options…", () => { var p = m.Bounds.Location; WinShell.FullMenu(file, p.X, p.Y); }); }
        return m;
    }
    public static ContextMenuStrip ForFolder(SetDef s, FolderDef f, Action open, IWin32Window owner) {
        var m = New(); Add(m.Items, "Open", open); Add(m.Items, "Rename…", () => { string n = Ask.Text(owner, "Rename folder", "Name this folder.", f.Name); if (!string.IsNullOrEmpty(n)) { f.Name = n; Store.Commit(); } });
        var co = Add(m.Items, "Colour", null); Add(co.DropDownItems, "None", () => { f.Color = ""; Store.Commit(); }, f.Color == ""); string[] cn = { "Coral", "Butter", "Mint", "Sky", "Lilac", "Rose", "Sand", "Sea" }; for (int k = 0; k < cn.Length; k++) { string c = Store.Palette[k]; Add(co.DropDownItems, cn[k], () => { f.Color = c; Store.Commit(); }).Image = Dot(c); }
        var mv = Add(m.Items, "Move to", null); foreach (var x in Store.S.Sets) if (x != s) { var t = x; Add(mv.DropDownItems, x.Name, () => Folders.MoveTo(s, f, t, false)).Image = Dot(x.Color); } mv.Enabled = mv.DropDownItems.Count > 0;
        m.Items.Add(new ToolStripSeparator()); Add(m.Items, "Ungroup", () => Folders.Ungroup(s, f)); return m;
    }
    public static void Choices(ToolStripItemCollection c, SetDef s) {
        foreach (var o in new[] { new[] { "free", "My own placement" }, new[] { "name", "Name" }, new[] { "most", "Most played" }, new[] { "recent", "Last played" } }) { var k = o[0]; Add(c, o[1], () => { s.Sort = k; Store.Commit(); }, s.Sort == k); }
    }
    public static ContextMenuStrip ForSet(SetDef s, IWin32Window owner) {
        var m = New();
        Add(m.Items, "Show on desktop", () => Store.Show(s.Id)); if (s == Store.S.Recent) return m;
        var ar = Add(m.Items, "Arrange by", null); Choices(ar.DropDownItems, s);
        if (Store.Auto(s)) return m;
        if (Games.Available) Add(m.Items, "Put new games here", () => { bool on = Store.S.GamesTo != s.Id; Store.S.GamesTo = on ? s.Id : ""; if (on) foreach (var i in Store.Unsorted()) if (i.Game) s.Items.Add(i.Id); Store.Commit(); }, Store.S.GamesTo == s.Id);
        m.Items.Add(new ToolStripSeparator());
        Add(m.Items, "Rename…", () => { string n = Ask.Text(owner, "Rename set", "Name this set.", s.Name); if (!string.IsNullOrEmpty(n)) { s.Name = n; Store.Commit(); } });
        var col = Add(m.Items, "Colour", null); string[] names = { "Coral", "Butter", "Mint", "Sky", "Lilac", "Rose", "Sand", "Sea" };
        for (int i = 0; i < names.Length; i++) { string c = Store.Palette[i]; Add(col.DropDownItems, names[i], () => { s.Color = c; Store.Commit(); }).Image = Dot(c); }
        m.Items.Add(new ToolStripSeparator());
        Add(m.Items, "Delete set…", () => { if (Ask.Yes(owner, "Delete " + s.Name + "?", "Its icons go back to Unsorted. No files or shortcuts are deleted.", "Delete set")) { Store.S.Sets.Remove(s); if (Store.S.Active == s.Id) Store.S.Clear = true; Store.Commit(); } });
        return m;
    }
}

class Btn : Button {
    public bool Primary; bool hot;
    public Btn(string t, bool primary) {
        Text = t; Primary = primary; FlatStyle = FlatStyle.Flat; Height = Ui.Px(36); Cursor = Cursors.Hand;
        using (var b = new Bitmap(1, 1)) using (var g = Graphics.FromImage(b)) Width = (int)Ui.Width(g, t, 14, false, primary) + Ui.Px(32);
    }
    protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs e) {
        e.Graphics.Clear(Parent.BackColor); Ui.Setup(e.Graphics); var r = new RectangleF(1, 1, Width - 2, Height - 2);
        Ui.Fill(e.Graphics, r, 8, !Enabled ? Ui.Raised : Primary ? (hot ? ControlPaint.Light(Ui.Butter, .4f) : Ui.Butter) : (hot ? Ui.Line : Ui.Raised));
        if (Focused && ShowFocusCues) Ui.Stroke(e.Graphics, r, 8, Ui.Ink, 2);
        Ui.Text(e.Graphics, Text, r, 14, !Enabled ? Ui.Soft : Primary ? Ui.Side : Ui.Ink, false, Primary, StringAlignment.Center);
    }
}
class Dialog : Form {
    // A window like this belongs to whatever opened it and would be closed along with it, so an open folder waits while Depth is above zero.
    public static int Depth; public DialogResult Run() { Depth++; try { return ShowDialog(); } finally { Depth--; } }
    public Dialog(string title, int w, int h) {
        Text = title; ClientSize = new Size(Ui.Px(w), Ui.Px(h)); FormBorderStyle = FormBorderStyle.FixedDialog; MaximizeBox = MinimizeBox = false; BackColor = Ui.Base; ForeColor = Ui.Ink;
        Font = Ui.F("", 14, false, false); StartPosition = FormStartPosition.CenterScreen; AutoScaleMode = AutoScaleMode.None; ShowInTaskbar = false; Icon = App.Ico;
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); DarkTitle(this); }
    public static void DarkTitle(Form f) { if (Native.Win) try { int on = 1; Native.DwmSetWindowAttribute(f.Handle, 20, ref on, 4); } catch (Exception) { } }
    public Label Say(string t, int x, int y, int w, int h, float size, Color c, bool heading = false) {
        var l = new Label { Text = t, UseMnemonic = false, Location = new Point(Ui.Px(x), Ui.Px(y)), Size = new Size(Ui.Px(w), Ui.Px(h)), Font = Ui.F(t, size, heading, heading), ForeColor = c, BackColor = Color.Transparent }; Controls.Add(l); return l;
    }
    public void Buttons(params Btn[] b) { int x = ClientSize.Width - Ui.Px(20); foreach (var k in b) { x -= k.Width; k.Location = new Point(x, ClientSize.Height - Ui.Px(20) - k.Height); Controls.Add(k); x -= Ui.Px(10); } }
}
static class Ask {
    public static string Text(IWin32Window o, string title, string note, string val) {
        using (var d = new Dialog(title, 400, 172)) {
            d.TopMost = true; d.Say(note, 20, 18, 360, 22, 14, Ui.Soft);
            var t = new TextBox { Text = val, Location = new Point(Ui.Px(22), Ui.Px(52)), Width = Ui.Px(356), BackColor = Ui.Side, ForeColor = Ui.Ink, BorderStyle = BorderStyle.FixedSingle, Font = Ui.F("", 16, false, false) };
            d.Controls.Add(t); var ok = new Btn("Save", true) { DialogResult = DialogResult.OK }; var no = new Btn("Cancel", false) { DialogResult = DialogResult.Cancel };
            d.Buttons(ok, no); d.AcceptButton = ok; d.CancelButton = no; d.Shown += (s, e) => { d.Activate(); t.Focus(); t.SelectAll(); };
            return d.Run() == DialogResult.OK ? t.Text.Trim() : null;
        }
    }
    public static System.Collections.Generic.List<string> Lines(IWin32Window o, string title, string note) {
        using (var d = new Dialog(title, 520, 420)) {
            d.TopMost = true; d.Say(note, 20, 18, 480, 22, 14, Ui.Soft); var t = new TextBox { Multiline = true, AcceptsReturn = true, ScrollBars = ScrollBars.Vertical, MaxLength = 200000, Location = new Point(Ui.Px(22), Ui.Px(50)), Size = new Size(Ui.Px(476), Ui.Px(296)), BackColor = Ui.Side, ForeColor = Ui.Ink, BorderStyle = BorderStyle.FixedSingle, Font = Ui.F("", 14, false, false) };
            d.Controls.Add(t); var ok = new Btn("Add these", true) { DialogResult = DialogResult.OK }; var no = new Btn("Cancel", false) { DialogResult = DialogResult.Cancel }; d.Buttons(ok, no); d.CancelButton = no; d.Shown += (s, e) => { d.Activate(); t.Focus(); }; if (d.Run() != DialogResult.OK) return null;
            var r = new System.Collections.Generic.List<string>(); foreach (string l in t.Lines) { string x = l.Trim().TrimStart('•', '-', '*', '·').Trim(); if (x.Length > 160) x = x.Substring(0, 160); if (x.Length > 1 && System.Text.RegularExpressions.Regex.IsMatch(x, @"\p{L}") && !r.Contains(x) && r.Count < 400) r.Add(x); } return r;
        }
    }
    public static bool Yes(IWin32Window o, string title, string note, string verb) {
        using (var d = new Dialog("Curio", 420, 180)) {
            d.TopMost = true; d.Say(title, 20, 18, 380, 28, 18, Ui.Ink, true); d.Say(note, 20, 52, 380, 48, 14, Ui.Soft);
            var ok = new Btn(verb, true) { DialogResult = DialogResult.OK }; var no = new Btn("Cancel", false) { DialogResult = DialogResult.Cancel }; d.Buttons(ok, no); d.CancelButton = no;
            return d.Run() == DialogResult.OK;
        }
    }
}
}
