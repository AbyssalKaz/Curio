using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Linq; using System.Windows.Forms;
namespace Curio {
// The looks a progress bar can have. Each one is drawn wide in the completion window and small on an icon.
static class Bars {
    public static readonly string[] Names = { "Simple", "Glow", "Hairline", "Blocks", "Ring", "Frame", "Liquid", "Arcade", "Candy" };
    public static readonly string[] Tints = { "Mint", "Highlight colour", "Red to green", "Sky", "Lilac", "White" };
    static readonly Color Gold = Ui.C("#f3c65b");
    static Color Mix(Color a, Color b, float t) { return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t)); }
    static Color Lift(Color c, float t) { return Mix(c, Color.White, t); } static Color Sink(Color c, float t) { return Mix(c, Ui.C("#0b1418"), t); }
    public static Color Tint(int pct, bool full) {
        if (full) return Gold; switch (Store.S.BarTint) { case 1: return Ui.Butter; case 2: { float p = Math.Max(0, pct) / 100f; Color r = Ui.C("#f0705e"), y = Ui.C("#f3c65b"), g = Ui.C("#6fd08f"); return p < .5f ? Mix(r, y, p * 2) : Mix(y, g, p * 2 - 1); } case 3: return Ui.C("#77b7ea"); case 4: return Ui.C("#b79ce8"); case 5: return Ui.C("#eef3f5"); default: return Ui.C("#7fcfa5"); }
    }
    // Draws onto a small picture and fills the shape with it, because a plain clip leaves jagged edges.
    static void Inside(Graphics g, RectangleF r, float rad, Action<Graphics> draw) {
        int x = (int)Math.Floor(r.X) - 1, y = (int)Math.Floor(r.Y) - 1, w = (int)Math.Ceiling(r.Right) - x + 6, h = (int)Math.Ceiling(r.Bottom) - y + 6; if (w < 3 || h < 3) return; using (var b = new Bitmap(w, h, System.Drawing.Imaging.PixelFormat.Format32bppPArgb)) {
            using (var q = Graphics.FromImage(b)) { Ui.Setup(q); q.TranslateTransform(-x, -y); draw(q); } using (var t = new TextureBrush(b, WrapMode.Clamp)) using (var p = Ui.Round(r, rad)) { t.TranslateTransform(x, y); g.FillPath(t, p); }
        }
    }
    static void Flat(Graphics g, RectangleF r, float rad, Color c) { if (r.Width <= 0 || r.Height <= 0) return; using (var b = new SolidBrush(c)) using (var p = Ui.Round(r, rad)) g.FillPath(b, p); }
    static Color Track { get { return Color.FromArgb(95, 0, 0, 0); } }

    public static void Wide(Graphics g, int style, RectangleF r, float p, Color c) {
        p = Math.Max(0, Math.Min(1, p)); float h = r.Height, mid = r.Y + h / 2, w = r.Width * p;
        switch (style) {
            case 1: {       // a soft gradient that lights up what is around it
                Flat(g, r, h / 2, Track); if (p <= 0) return; var f = new RectangleF(r.X, r.Y, Math.Max(h, w), h); for (int k = 3; k > 0; k--) { var o = f; o.Inflate(k * h * .16f, k * h * .16f); Flat(g, o, o.Height / 2, Color.FromArgb(24, c)); }
                using (var b = new LinearGradientBrush(new RectangleF(f.X - 1, f.Y, f.Width + 2, f.Height), Sink(c, .38f), Lift(c, .22f), 0f)) using (var q = Ui.Round(f, h / 2)) g.FillPath(b, q); Flat(g, new RectangleF(f.X + h * .4f, f.Y + h * .16f, Math.Max(0, f.Width - h * .8f), Math.Max(1, h * .2f)), h * .1f, Color.FromArgb(95, 255, 255, 255)); return; }
            case 2: {       // a thin line with a bright end
                float t = Math.Max(2, h * .26f), d = h * .5f; Flat(g, new RectangleF(r.X, mid - t / 2, r.Width, t), t / 2, Color.FromArgb(48, 255, 255, 255)); if (p <= 0) return; Flat(g, new RectangleF(r.X, mid - t / 2, Math.Max(t, w), t), t / 2, c); float x = Math.Max(r.X + d, Math.Min(r.Right - d, r.X + w)); Flat(g, new RectangleF(x - d * 1.7f, mid - d * 1.7f, d * 3.4f, d * 3.4f), d * 1.7f, Color.FromArgb(55, c)); Flat(g, new RectangleF(x - d, mid - d, d * 2, d * 2), d, Lift(c, .45f)); return; }
            case 3: {       // ten or more tiles, the last one partly lit
                int n = Math.Max(5, Math.Min(25, (int)Math.Round(r.Width / (h * 2.6f) / 5) * 5)); float gap = Math.Max(1.5f, h * .24f), bw = (r.Width - gap * (n - 1)) / n, rad = Math.Min(h * .25f, bw / 2); for (int k = 0; k < n; k++) { var b = new RectangleF(r.X + k * (bw + gap), r.Y, bw, h); Flat(g, b, rad, Color.FromArgb(40, 255, 255, 255)); float part = Math.Max(0, Math.Min(1, p * n - k)); if (part > 0) Flat(g, b, rad, Color.FromArgb((int)(90 + 165 * part), Mix(Sink(c, .22f), Lift(c, .1f), k / (float)n))); } return; }
            case 4: {       // a row of beads, the wide cousin of the ring
                int n = Math.Max(5, Math.Min(20, (int)Math.Round(r.Width / (h * 2.4f) / 5) * 5)); float step = (r.Width - h) / (n - 1), line = Math.Max(1.5f, h * .16f); Flat(g, new RectangleF(r.X + h / 2, mid - line / 2, r.Width - h, line), line / 2, Color.FromArgb(48, 255, 255, 255)); if (p > 0) Flat(g, new RectangleF(r.X + h / 2, mid - line / 2, (r.Width - h) * p, line), line / 2, Color.FromArgb(170, c));
                for (int k = 0; k < n; k++) { bool on = p > 0 && p >= k / (float)(n - 1) - .0001f; float d = on ? h : h * .62f, x = r.X + h / 2 + k * step; Flat(g, new RectangleF(x - d / 2, mid - d / 2, d, d), d / 2, on ? c : Mix(Ui.Base, Color.White, .3f)); if (on) Flat(g, new RectangleF(x - d * .2f, mid - d * .28f, d * .24f, d * .24f), d * .12f, Color.FromArgb(150, 255, 255, 255)); } return; }
            case 5: {       // outlined, with the fill floating inside
                float t = Math.Max(1.2f, h * .13f), gap = t + Math.Max(1.5f, h * .14f); using (var pn = new Pen(Color.FromArgb(215, c), t)) using (var q = Ui.Round(new RectangleF(r.X + t / 2, r.Y + t / 2, r.Width - t, h - t), h / 2)) g.DrawPath(pn, q); if (p <= 0) return; float ih = h - 2 * gap; Flat(g, new RectangleF(r.X + gap, r.Y + gap, Math.Max(ih, (r.Width - 2 * gap) * p), ih), ih / 2, c); return; }
            case 6: {       // filled like a tube, with a wave at the surface
                Flat(g, r, h / 2, Track); if (p > 0) Inside(g, r, h / 2, q => { for (int k = 0; k < 2; k++) { var pts = new List<PointF> { new PointF(r.X, r.Bottom), new PointF(r.X, r.Y) }; float amp = p >= 1 ? 0 : h * .34f, x0 = r.X + w + (k == 0 ? h * .4f : 0); for (int y = 0; y <= 12; y++) pts.Add(new PointF(x0 + (float)Math.Sin(y / 12f * Math.PI * 2 + k * 2.3f) * amp, r.Y + h * y / 12f)); using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, h + 2), k == 0 ? Color.FromArgb(110, c) : Lift(c, .16f), k == 0 ? Color.FromArgb(110, c) : Sink(c, .3f), 90f)) q.FillPolygon(b, pts.ToArray()); }
                    for (float x = r.X + h; x < r.X + w - h; x += h * 3.3f) { float d = h * (.14f + .08f * (float)Math.Abs(Math.Sin(x))); Flat(q, new RectangleF(x, r.Y + h * (.35f + .3f * (float)Math.Abs(Math.Sin(x * .7f))), d, d), d / 2, Color.FromArgb(130, 255, 255, 255)); } }); using (var pn = new Pen(Color.FromArgb(60, 255, 255, 255), 1)) using (var q2 = Ui.Round(new RectangleF(r.X + .5f, r.Y + .5f, r.Width - 1, h - 1), h / 2)) g.DrawPath(pn, q2); return; }
            case 7: {       // hard edges and square cells, like an old cartridge
                var sm = g.SmoothingMode; g.SmoothingMode = SmoothingMode.None; int x = (int)r.X, y = (int)r.Y, W = (int)r.Width, H = (int)Math.Round(h), e = Math.Max(1, H / 7); using (var b = new SolidBrush(Color.FromArgb(235, 240, 244, 238))) { g.FillRectangle(b, x + e, y, W - 2 * e, H); g.FillRectangle(b, x, y + e, W, H - 2 * e); } using (var b = new SolidBrush(Ui.C("#10181d"))) g.FillRectangle(b, x + e, y + e, W - 2 * e, H - 2 * e); int cell = Math.Max(3, (int)(H * (H < 12 ? .3f : .62f))), inner = W - 4 * e, n = Math.Max(1, inner / (cell + e)), lit = p <= 0 ? 0 : Math.Max(1, (int)Math.Floor(n * p + .0001f)); float cw = (inner + e) / (float)n;
                for (int k = 0; k < lit; k++) { int cx = x + 2 * e + (int)(k * cw), w1 = (int)((k + 1) * cw) - (int)(k * cw) - e, h1 = H - 4 * e; using (var b = new SolidBrush(c)) g.FillRectangle(b, cx, y + 2 * e, w1, h1); using (var b = new SolidBrush(Lift(c, .5f))) g.FillRectangle(b, cx, y + 2 * e, w1, Math.Max(1, h1 / 4)); using (var b = new SolidBrush(Sink(c, .35f))) g.FillRectangle(b, cx, y + 2 * e + h1 - Math.Max(1, h1 / 4), w1, Math.Max(1, h1 / 4)); } g.SmoothingMode = sm; return; }
            case 8: {       // slanted stripes
                Flat(g, r, h / 2, Track); if (p <= 0) return; var f = new RectangleF(r.X, r.Y, Math.Max(h, w), h); Inside(g, f, h / 2, q => { using (var b = new SolidBrush(c)) q.FillRectangle(b, f); using (var b = new SolidBrush(Color.FromArgb(150, Sink(c, .32f)))) for (float x = f.X - h * 2; x < f.Right + h; x += h * 1.7f) q.FillPolygon(b, new[] { new PointF(x, f.Bottom), new PointF(x + h * .85f, f.Bottom), new PointF(x + h * 1.85f, f.Y), new PointF(x + h, f.Y) }); using (var b = new SolidBrush(Color.FromArgb(50, 255, 255, 255))) q.FillRectangle(b, f.X, f.Y, f.Width, h * .38f); }); return; }
            default: Flat(g, r, h / 2, Color.FromArgb(60, 255, 255, 255)); if (p > 0) Flat(g, new RectangleF(r.X, r.Y, Math.Max(h, w), h), h / 2, c); return;
        }
    }

    static float U(float v) { return v * Ui.Scale; }
    public static void OnIcon(Graphics g, Trophy.Sum s, RectangleF pic) { OnIcon(g, Store.S.BarStyle, s.Pct, s, pic); }
    // White with a soft dark edge, readable straight on any artwork.
    static void Num(Graphics g, string t, RectangleF r, float size, Color c, bool heading, bool bold, StringAlignment h = StringAlignment.Near) { for (int x = -1; x <= 1; x++) for (int y = -1; y <= 1; y++) if (x != 0 || y != 0) Ui.Text(g, t, new RectangleF(r.X + x, r.Y + y + .4f, r.Width, r.Height), size, Color.FromArgb(105, 0, 0, 0), heading, bold, h); Ui.Text(g, t, r, size, c, heading, bold, h); }
    public static void OnIcon(Graphics g, int style, int pct, Trophy.Sum s, RectangleF pic) {
        string t = pct + "%"; var c = Tint(pct, pct >= 100); int back = Math.Max(0, Math.Min(100, Store.S.BarBack)); var plate = Color.FromArgb((int)(back * 2.35f), 16, 24, 30); float p = pct / 100f; bool mark = s != null && s.Mark != "";
        if (style == 4) {       // ring with the number inside, in the corner
            float d = U(30), x = pic.Right - d + U(6), y = pic.Bottom - d + U(6), t1 = U(3.4f); Flat(g, new RectangleF(x, y, d, d), d / 2, plate); var q = new RectangleF(x + U(3), y + U(3), d - U(6), d - U(6)); using (var pn = new Pen(Color.FromArgb(50, 255, 255, 255), t1)) g.DrawEllipse(pn, q); if (pct > 0) using (var pn = new Pen(c, t1) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(pn, q, -90, Math.Max(4, 359.9f * p));
            Num(g, pct >= 100 ? "✓" : pct.ToString(), new RectangleF(x - U(4), y, d + U(8), d), pct >= 100 ? 12 : 11, Color.White, false, true, StringAlignment.Center); if (mark && s.Mark != "playing" && s.Mark != "full") Trophy.Glyph(g, s, pic.X + U(5), pic.Bottom - U(5), U(8)); return;
        }
        if (style == 5) {       // the icon's own edge fills up
            float w = U(2.6f), rad = pic.Width * .22f; var r = pic; r.Inflate(U(1.5f), U(1.5f)); using (var path = Trace(r, rad)) { using (var pn = new Pen(Color.FromArgb(110, 0, 0, 0), w + U(1.6f))) g.DrawPath(pn, path); using (var pn = new Pen(Color.FromArgb(70, 255, 255, 255), w)) g.DrawPath(pn, path); if (pct > 0) using (var part = Part(path, p)) using (var pn = new Pen(c, w) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawPath(pn, part); }
            float tw = Ui.Width(g, t, 10, false, true) + U(5), th = U(14); var b = new RectangleF(pic.X + (pic.Width - tw) / 2, pic.Bottom - th / 2 - U(1), tw, th); Flat(g, b, th / 2, plate); Num(g, t, new RectangleF(b.X - U(6), b.Y, b.Width + U(12), b.Height), 10, Color.White, false, true, StringAlignment.Center); if (mark) Trophy.Glyph(g, s, pic.Right - U(3), pic.Bottom - U(6), U(8)); return;
        }
        float lead = mark ? U(16) : 0;
        if (style == 0 || style == 6) {     // the number sits on the fill
            float h = U(style == 6 ? 16 : 15), w = Math.Max(U(44), Ui.Width(g, t, 11, false, true) + U(10)) + lead; var b = new RectangleF(pic.X + (pic.Width - w) / 2, pic.Bottom - h + U(4), w, h); Flat(g, b, h / 2, plate); if (style == 6) Wide(g, 6, b, p, Sink(c, .28f)); else if (pct > 0) Inside(g, b, h / 2, q => { using (var f = new SolidBrush(Color.FromArgb(165, Sink(c, .3f)))) q.FillRectangle(f, b.X, b.Y, b.Width * p, b.Height); });
            if (mark) Trophy.Glyph(g, s, b.X + U(9), b.Y + h / 2, U(6)); Num(g, t, new RectangleF(b.X + lead - U(6), b.Y, b.Width - lead + U(12), h), 11, Color.White, false, true, StringAlignment.Center); return;
        }
        {       // a small plate: bar, then number
            float h = U(15), tw = Ui.Width(g, t, 11, false, true), bw = U(style == 7 ? 34 : 30), w = U(7) + lead + bw + tw + U(4); var b = new RectangleF(pic.X + (pic.Width - w) / 2, pic.Bottom - h + U(5), w, h); Flat(g, b, style == 7 ? U(3) : h / 2, plate); if (mark) Trophy.Glyph(g, s, b.X + U(9), b.Y + h / 2, U(6)); float bh = U(style == 2 ? 7 : style == 7 ? 9 : 6); Wide(g, style, new RectangleF(b.X + U(7) + lead, b.Y + (h - bh) / 2, bw, bh), p, c); Num(g, t, new RectangleF(b.X + U(9) + lead + bw, b.Y, tw + U(4), h), 11, Color.White, false, true); return;
        }
    }
    // A rounded square that starts at the top middle and runs clockwise.
    static GraphicsPath Trace(RectangleF r, float a) { var p = new GraphicsPath(); float d = a * 2, m = r.X + r.Width / 2; p.AddLine(m, r.Y, r.Right - a, r.Y); p.AddArc(r.Right - d, r.Y, d, d, 270, 90); p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.X, r.Bottom - d, d, d, 90, 90); p.AddArc(r.X, r.Y, d, d, 180, 90); p.CloseFigure(); return p; }
    static GraphicsPath Part(GraphicsPath full, float part) {
        using (var f = (GraphicsPath)full.Clone()) { f.Flatten(); var pt = f.PathPoints.ToList(); pt.Add(pt[0]); float all = 0; for (int k = 1; k < pt.Count; k++) all += Len(pt[k - 1], pt[k]); float left = all * Math.Min(1, part); var o = new List<PointF> { pt[0] }; for (int k = 1; k < pt.Count && left > 0; k++) { float l = Len(pt[k - 1], pt[k]); if (l <= 0) continue; if (l <= left) o.Add(pt[k]); else o.Add(new PointF(pt[k - 1].X + (pt[k].X - pt[k - 1].X) * left / l, pt[k - 1].Y + (pt[k].Y - pt[k - 1].Y) * left / l)); left -= l; } var q = new GraphicsPath(); if (o.Count > 1) q.AddLines(o.ToArray()); return q; }
    }
    static float Len(PointF a, PointF b) { return (float)Math.Sqrt((a.X - b.X) * (a.X - b.X) + (a.Y - b.Y) * (a.Y - b.Y)); }
}

// Every style side by side, shown on the person's own games. A click applies it straight away.
class BarStyleForm : Dialog {
    readonly Canvas c = new Canvas(); readonly List<Item> show; int hot = -1; readonly Action again;
    const int CW = 252, CH = 132;
    public BarStyleForm() : base("Progress bar style", 830, 640) {
        ShowInTaskbar = true; Say("Progress bar style", 24, 16, 500, 34, 24, Ui.Ink, true); Say("Click one to use it. The big bar is for the completion window, the small one goes on icons.", 25, 50, 780, 22, 13, Ui.Soft);
        show = Trophy.All().Where(i => Trophy.Get(i).Pct > 0 && Trophy.Get(i).Pct < 100).OrderByDescending(i => Trophy.Get(i).Pct).ToList(); if (show.Count == 0) show = Trophy.All(); c.SetBounds(Ui.Px(16), Ui.Px(80), Ui.Px(800), Ui.Px(CH * 3 + 34)); c.BackColor = Ui.Base; Controls.Add(c); c.AccessibleName = "Bar styles, use the arrow keys";
        c.Paint += (s, e) => Draw(e.Graphics); c.MouseMove += (s, e) => { int h = Hit(e.Location); if (h != hot) { hot = h; c.Cursor = h >= 0 ? Cursors.Hand : Cursors.Default; c.Invalidate(); } }; c.MouseLeave += (s, e) => { hot = -1; c.Invalidate(); }; c.MouseUp += (s, e) => { int h = Hit(e.Location); if (h >= 0) Use(h); };
        c.KeyDown += (s, e) => { int d = e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Left ? -1 : e.KeyCode == Keys.Down ? 3 : e.KeyCode == Keys.Up ? -3 : 0, n = Store.S.BarStyle + d; if (e.KeyCode == Keys.Escape) Close(); if (e.KeyCode == Keys.Tab) SelectNextControl(c, !e.Shift, true, true, true); if (d != 0 && n >= 0 && n < Bars.Names.Length) Use(n); };
        Say("Colour", 26, 566, 60, 24, 14, Ui.Ink); var cb = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Ui.Side, ForeColor = Ui.Ink, Location = new Point(Ui.Px(90), Ui.Px(563)), Width = Ui.Px(190), Font = Ui.F("", 14, false, false), AccessibleName = "Bar colour" }; cb.Items.AddRange(Bars.Tints); cb.SelectedIndex = Math.Max(0, Math.Min(Bars.Tints.Length - 1, Store.S.BarTint)); cb.SelectedIndexChanged += (s, e) => { Store.S.BarTint = cb.SelectedIndex; Store.Commit(); c.Invalidate(); }; Controls.Add(cb);
        Say("Background on icons", 310, 566, 140, 24, 14, Ui.Ink); var tb = new TrackBar { AutoSize = false, Minimum = 0, Maximum = 100, TickStyle = TickStyle.None, SmallChange = 5, LargeChange = 10, Value = Math.Max(0, Math.Min(100, Store.S.BarBack)), Location = new Point(Ui.Px(452), Ui.Px(562)), Size = new Size(Ui.Px(200), Ui.Px(32)), AccessibleName = "How solid the background behind the bar on icons is" }; tb.ValueChanged += (s, e) => { Store.S.BarBack = tb.Value; Store.Commit(); c.Invalidate(); }; Controls.Add(tb); Say("Left is clear, right is solid. Finished games stay gold.", 26, 600, 420, 22, 13, Ui.Soft); var ok = new Btn("Done", true); ok.Click += (s, e) => Close(); Buttons(ok); CancelButton = ok; again = c.Invalidate; Icons.Loaded += again; Shown += (s, e) => c.Focus();
    }
    protected override void OnFormClosed(FormClosedEventArgs e) { Icons.Loaded -= again; base.OnFormClosed(e); }
    void Use(int k) { Store.S.BarStyle = k; Store.Commit(); c.Invalidate(); }
    static RectangleF Card(int k) { return new RectangleF(Ui.Px(8 + (k % 3) * (CW + 12)), Ui.Px(6 + (k / 3) * (CH + 12)), Ui.Px(CW), Ui.Px(CH)); }
    int Hit(Point p) { for (int k = 0; k < Bars.Names.Length; k++) if (Card(k).Contains(p)) return k; return -1; }
    void Draw(Graphics g) {
        Ui.Setup(g); g.Clear(Ui.Base); for (int k = 0; k < Bars.Names.Length; k++) {
            var r = Card(k); bool on = Store.S.BarStyle == k; Ui.Fill(g, r, 10, hot == k ? Ui.Line : Ui.Raised); if (on) Ui.Stroke(g, r, 10, Ui.Butter, 2); var i = show.Count == 0 ? null : show[k % Math.Min(show.Count, 9)]; int p = i == null ? 64 : Trophy.Get(i).Pct; if (p <= 0 || p >= 100) p = 64; float x = r.X + Ui.Px(14);
            Ui.Text(g, Bars.Names[k], new RectangleF(x, r.Y + Ui.Px(8), Ui.Px(130), Ui.Px(24)), 15, Ui.Ink, true); if (on) Ui.Text(g, "In use", new RectangleF(r.Right - Ui.Px(80), r.Y + Ui.Px(8), Ui.Px(68), Ui.Px(24)), 12, Ui.Butter, false, false, StringAlignment.Far);
            int ic = Ui.Px(58); float ix = r.Right - ic - Ui.Px(18), iy = r.Y + Ui.Px(40), w = ix - x - Ui.Px(20); if (i != null) Icons.Draw(g, i, (int)ix, (int)iy, ic); else Ui.Fill(g, new RectangleF(ix, iy, ic, ic), 12, Ui.Side); Bars.OnIcon(g, k, p, null, new RectangleF(ix, iy, ic, ic));
            Bars.Wide(g, k, new RectangleF(x, r.Y + Ui.Px(52), w, Ui.Px(13)), p / 100f, Bars.Tint(p, false)); Bars.Wide(g, k, new RectangleF(x, r.Y + Ui.Px(82), w, Ui.Px(7)), .3f, Bars.Tint(30, false)); Bars.Wide(g, k, new RectangleF(x, r.Y + Ui.Px(104), w, Ui.Px(7)), 1, Bars.Tint(100, true));
        }
    }
}
}
