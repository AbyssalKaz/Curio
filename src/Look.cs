using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Curio {
static class Theme {
    public static readonly string[] Names = { "Petrol", "Midnight", "Plum", "Forest", "Graphite" };
    static readonly string[][] C = {
        new[]{"#1f323b","#182a32","#2b434d","#3f5c67","#f0f4ee","#a9bfc1"}, new[]{"#1d2140","#161933","#2c3158","#454c7d","#f1f1f8","#aab0d0"}, new[]{"#35213a","#2a1a2f","#482f4f","#68486f","#f6eef4","#cbb2cb"},
        new[]{"#22352a","#1a2a21","#30493b","#4a6a57","#f0f5ee","#aec5b3"}, new[]{"#2a2c2f","#212326","#3a3d41","#565a60","#f2f2f1","#b5b8bc"} };
    public static void Apply() {
        var c = C[Math.Max(0, Array.IndexOf(Names, Store.S.Theme))]; Ui.Base = Ui.C(c[0]); Ui.Side = Ui.C(c[1]); Ui.Raised = Ui.C(c[2]); Ui.Line = Ui.C(c[3]); Ui.Ink = Ui.C(c[4]); Ui.Soft = Ui.C(c[5]); Ui.Butter = Ui.C(Store.S.Accent);
    }
}

// Frosted glass: a blurred, tinted picture of whatever is behind a panel, taken once as the panel opens, so it costs nothing while it stays open.
static class Glass {
    public static Bitmap Take(Rectangle screen) {
        if (!Store.S.Glass || screen.Width < 8 || screen.Height < 8) return null;
        try { using (var shot = new Bitmap(screen.Width, screen.Height, PixelFormat.Format32bppRgb)) { using (var g = Graphics.FromImage(shot)) g.CopyFromScreen(screen.Location, Point.Empty, screen.Size); return Frost(shot); } } catch (Exception) { return null; }
    }
    public static Bitmap Frost(Bitmap src) {
        int k = 8, w = Math.Max(2, src.Width / k), h = Math.Max(2, src.Height / k); var px = new int[w * h];
        using (var small = new Bitmap(w, h, PixelFormat.Format32bppRgb)) {
            using (var g = Graphics.FromImage(small)) { g.InterpolationMode = InterpolationMode.HighQualityBilinear; g.PixelOffsetMode = PixelOffsetMode.Half; using (var ia = new ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(src, new Rectangle(0, 0, w, h), 0, 0, src.Width, src.Height, GraphicsUnit.Pixel, ia); } }
            var d = small.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); Marshal.Copy(d.Scan0, px, 0, px.Length); small.UnlockBits(d);
        }
        int rad = Math.Max(1, (int)(3 * Ui.Scale)); for (int n = 0; n < 3; n++) { px = Blur(px, w, h, rad, true); px = Blur(px, w, h, rad, false); }
        float a = .30f + .55f * Store.S.GlassTint / 100f; const float cap = 104;                 // brightest the glass may get, so light text stays readable over a white wallpaper
        for (int i = 0; i < px.Length; i++) {
            float r = (px[i] >> 16) & 255, g = (px[i] >> 8) & 255, b = px[i] & 255, l = .3f * r + .59f * g + .11f * b; r = l + (r - l) * 1.35f; g = l + (g - l) * 1.35f; b = l + (b - l) * 1.35f;
            r = r * (1 - a) + Ui.Base.R * a; g = g * (1 - a) + Ui.Base.G * a; b = b * (1 - a) + Ui.Base.B * a; l = .3f * r + .59f * g + .11f * b; if (l > cap) { float m = (cap + (l - cap) * .12f) / l; r *= m; g *= m; b *= m; }
            px[i] = unchecked((int)0xFF000000) | Clamp(r) << 16 | Clamp(g) << 8 | Clamp(b);
        }
        var o = new Bitmap(src.Width, src.Height, PixelFormat.Format32bppPArgb);
        using (var small = new Bitmap(w, h, PixelFormat.Format32bppPArgb)) {
            var d = small.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb); Marshal.Copy(px, 0, d.Scan0, px.Length); small.UnlockBits(d);
            using (var g = Graphics.FromImage(o)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.Half; using (var ia = new ImageAttributes()) { ia.SetWrapMode(WrapMode.TileFlipXY); g.DrawImage(small, new Rectangle(0, 0, o.Width, o.Height), 0, 0, w, h, GraphicsUnit.Pixel, ia); } using (var t = new TextureBrush(Grain)) { g.CompositingMode = CompositingMode.SourceOver; g.FillRectangle(t, 0, 0, o.Width, o.Height); } }
        }
        return o;
    }
    static int Clamp(float v) { return v < 0 ? 0 : v > 255 ? 255 : (int)v; }
    public static Bitmap Soften(Bitmap b, int r) {
        using (b) { int w = b.Width, h = b.Height; var px = new int[w * h]; var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppRgb); Marshal.Copy(d.Scan0, px, 0, px.Length); b.UnlockBits(d); for (int n = 0; n < 3; n++) { px = Blur(px, w, h, r, true); px = Blur(px, w, h, r, false); } for (int i = 0; i < px.Length; i++) px[i] |= unchecked((int)0xFF000000);
            var o = new Bitmap(w, h, PixelFormat.Format32bppPArgb); d = o.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb); Marshal.Copy(px, 0, d.Scan0, px.Length); o.UnlockBits(d); return o; }
    }
    static int[] Blur(int[] s, int w, int h, int r, bool across) {
        var o = new int[s.Length]; int lines = across ? h : w, len = across ? w : h, step = across ? 1 : w, n = 2 * r + 1;
        for (int j = 0; j < lines; j++) { int b0 = across ? j * w : j, R = 0, G = 0, B = 0; for (int i = -r; i <= r; i++) { int p = s[b0 + Math.Max(0, Math.Min(len - 1, i)) * step]; R += (p >> 16) & 255; G += (p >> 8) & 255; B += p & 255; }
            for (int i = 0; i < len; i++) { o[b0 + i * step] = (R / n) << 16 | (G / n) << 8 | (B / n); int x = s[b0 + Math.Max(0, i - r) * step], y = s[b0 + Math.Min(len - 1, i + r + 1) * step]; R += ((y >> 16) & 255) - ((x >> 16) & 255); G += ((y >> 8) & 255) - ((x >> 8) & 255); B += (y & 255) - (x & 255); } }
        return o;
    }
    // The faint texture that makes it read as glass rather than a smear, and hides colour banding.
    static Bitmap grain; static Bitmap Grain { get { if (grain != null) return grain; var b = new Bitmap(96, 96, PixelFormat.Format32bppArgb); var r = new Random(7); for (int y = 0; y < 96; y++) for (int x = 0; x < 96; x++) b.SetPixel(x, y, Color.FromArgb(r.Next(0, 11), r.Next(2) == 0 ? Color.White : Color.Black)); return grain = b; } }

    // Fills a rounded panel with glass, or a plain colour when glass is off. (ox, oy) is where the picture's corner sits.
    public static void Panel(Graphics g, Bitmap glass, int ox, int oy, RectangleF r, float rad, Color plain) {
        if (glass == null) { Ui.Fill(g, r, rad, plain); Ui.Stroke(g, r, rad, Ui.Line, 1); return; }
        using (var p = Ui.Round(r, rad * Ui.Scale)) using (var t = new TextureBrush(glass, WrapMode.TileFlipXY)) { t.TranslateTransform(ox, oy); g.FillPath(t, p); using (var l = new LinearGradientBrush(new RectangleF(r.X - 1, r.Y - 1, r.Width + 2, r.Height + 2), Color.FromArgb(105, 255, 255, 255), Color.FromArgb(28, 255, 255, 255), 90f)) using (var e = new Pen(l, Math.Max(1, Ui.Scale))) g.DrawPath(e, p); }
    }
    // Hover and selection tints: a veil of light on glass, the theme's own shade otherwise.
    public static Color Veil(Bitmap glass, Color plain) { return glass == null ? plain : Color.FromArgb(46, 255, 255, 255); }
}

static class Pics {
    static string Dir { get { return Path.Combine(Store.Dir, "icons"); } }
    public static string Of(string id) { string f; return Store.S.Pics.TryGetValue(id, out f) && File.Exists(f) ? f : null; }
    public static void Choose(Item i, IWin32Window o) {
        using (var d = new OpenFileDialog { Title = "Choose an icon for " + Store.NameOf(i), Filter = "Pictures, icons and programs|*.png;*.jpg;*.jpeg;*.bmp;*.gif;*.ico;*.exe|All files|*.*" }) {
            if (d.ShowDialog() != DialogResult.OK) return; string x = Path.GetExtension(d.FileName).ToLowerInvariant(), f = d.FileName;
            try { if (x != ".exe" && x != ".ico") using (var b = new Bitmap(f)) { } if (x != ".exe") { Directory.CreateDirectory(Dir); f = Path.Combine(Dir, Guid.NewGuid().ToString("N").Substring(0, 12) + x); File.Copy(d.FileName, f); } Set(i.Id, f); }
            catch (ArgumentException) { MessageBox.Show("That file isn't a picture Curio can read. Try a PNG, JPG or ICO.", "Curio"); } catch (IOException e) { MessageBox.Show("That picture couldn't be used.\n\n" + e.Message, "Curio"); }
        }
    }
    public static void Set(string id, string file) { var n = new Dictionary<string, string>(Store.S.Pics); if (file == null) n.Remove(id); else n[id] = file; Store.S.Pics = n; Icons.Forget(k => k == id); Store.Commit(); }
}

// Anything installed that has a Start menu entry, ready to tick and add.
class AddAppsForm : Dialog {
    class Entry { public string File, Name; public override string ToString() { return Name; } }
    readonly List<Entry> all = new List<Entry>(); readonly HashSet<string> on = new HashSet<string>(); readonly CheckedListBox list; readonly TextBox find; readonly Btn ok; bool filling;
    public AddAppsForm(SetDef to) : base("Add apps", 480, 600) {
        bool set = to != null && !Store.Auto(to); Say("Add apps", 24, 18, 420, 34, 24, Ui.Ink, true); Say("Apps from your Start menu that aren't in Curio yet." + (set ? " They'll go into " + to.Name + "." : " They'll go into Unsorted."), 24, 56, 432, 40, 14, Ui.Soft);
        find = new TextBox { Location = new Point(Ui.Px(26), Ui.Px(102)), Width = Ui.Px(428), BackColor = Ui.Side, ForeColor = Ui.Ink, BorderStyle = BorderStyle.FixedSingle, Font = Ui.F("", 15, false, false), AccessibleName = "Find an app" };
        list = new CheckedListBox { Location = new Point(Ui.Px(26), Ui.Px(138)), Size = new Size(Ui.Px(428), Ui.Px(386)), BackColor = Ui.Side, ForeColor = Ui.Ink, BorderStyle = BorderStyle.None, CheckOnClick = true, Font = Ui.F("", 15, false, false), IntegralHeight = false };
        ok = new Btn("Add apps", true) { Enabled = false }; var no = new Btn("Cancel", false); no.Click += (s, e) => Close(); Controls.Add(find); Controls.Add(list); Buttons(ok, no); CancelButton = no; ShowInTaskbar = true;
        var have = new HashSet<string>(Store.Items.Values.Select(i => Games.Key(i.Name))); string t = Environment.GetEnvironmentVariable("CURIO_TEST_START");
        foreach (string r in t != null ? new[] { t } : new[] { Environment.GetFolderPath(Environment.SpecialFolder.Programs), Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms) }) Walk(r, have, 0);
        all.Sort((a, b) => string.Compare(a.Name, b.Name, StringComparison.CurrentCultureIgnoreCase)); Fill();
        find.TextChanged += (s, e) => Fill(); list.ItemCheck += (s, e) => { if (filling) return; var x = (Entry)list.Items[e.Index]; if (e.NewValue == CheckState.Checked) on.Add(x.File); else on.Remove(x.File); ok.Enabled = on.Count > 0; };
        ok.Click += (s, e) => { Store.AddFiles(on.ToArray(), to); Close(); }; Shown += (s, e) => find.Focus();
    }
    void Walk(string dir, HashSet<string> have, int deep) {
        if (string.IsNullOrEmpty(dir) || deep > 4) return; string[] f, d; try { f = Directory.GetFiles(dir); d = Directory.GetDirectories(dir); } catch (Exception) { return; }
        foreach (string p in f) { string x = Path.GetExtension(p).ToLowerInvariant(), n = Path.GetFileNameWithoutExtension(p), l = n.ToLowerInvariant(); if (x != ".lnk" && x != ".url" || l == "curio" || l.Contains("uninstall") || l.Contains("제거") || l.Contains("readme") || l.Contains("release notes") || !have.Add(Games.Key(n))) continue; all.Add(new Entry { File = p, Name = n }); }
        foreach (string p in d) Walk(p, have, deep + 1);
    }
    void Fill() { filling = true; list.BeginUpdate(); list.Items.Clear(); foreach (var x in all) if (x.Name.IndexOf(find.Text.Trim(), StringComparison.CurrentCultureIgnoreCase) >= 0) list.Items.Add(x, on.Contains(x.File)); list.EndUpdate(); filling = false; }
}

class SettingsForm : Dialog {
    int x, y; const int W = 400;
    public SettingsForm(List<string> taken) : base("Curio settings", 880, 790) {
        ShowInTaskbar = true; var S = Store.S; Say("Settings", 24, 18, 400, 36, 24, Ui.Ink, true); x = 24; y = 68;
        Head("Desktop"); Check("Names under icons", S.Labels, v => S.Labels = v); Pick("Moving icons", new[] { "Line up with nearby icons", "Snap to the grid", "Place freely" }, S.Snap ? 1 : S.Align ? 0 : 2, k => { S.Snap = k == 1; S.Align = k == 0; }); Check("Open with a single click", S.SingleClick, v => S.SingleClick = v); Check("Open folders when the pointer rests on them", S.HoverFolders, v => S.HoverFolders = v); Check("Lock icons in place", S.Locked, v => S.Locked = v);
        Check("Curio's menu and drag-select on the empty desktop", S.DeskMenu, v => S.DeskMenu = v); Check("Double-click the empty desktop to hide or show icons", S.DblClear, v => S.DblClear = v); Check("Switcher line at the top of the desktop", S.Handle, v => S.Handle = v); Check("Hide Windows' own desktop icons", S.HideWindowsIcons, v => { S.HideWindowsIcons = v; App.ApplyWindowsIcons(); });
        y += 10; Head("Startup and shortcuts"); Check("Start when I sign in to Windows", App.StartsWithWindows, v => App.Install(v)); Check("Keyboard shortcuts", S.Hotkeys, v => { S.Hotkeys = v; App.KeysChanged(); });
        Say(taken.Count > 0 && S.Hotkeys ? "Another program is already using " + string.Join(", ", taken.ToArray()) + "." : "Ctrl+Alt+Space sees everything. Ctrl+Alt+1 to 9 shows a set, again to clear.", x + 22, y, W - 30, 40, 13, Ui.Soft);
        y += 34;
        y += 10; Head("Completion"); Pick("On icons", new[] { "Marks, and % when pointed at", "Marks and % always", "Nothing" }, Math.Max(0, Math.Min(2, S.Badges)), k => S.Badges = k); y += 4; var bs = new Btn("Progress bar style…", false) { Location = new Point(Ui.Px(x + 120), Ui.Px(y)) }; bs.Click += (s, e) => App.BarStyles(); Controls.Add(bs); y += 46; Check("Look up achievement lists online", S.OnlineGoals, v => { S.OnlineGoals = v; if (v) Trophy.Refresh(); });
        x = 456; y = 68; Head("Look"); Pick("Theme", Theme.Names, Math.Max(0, Array.IndexOf(Theme.Names, S.Theme)), k => { S.Theme = Theme.Names[k]; App.Restyle(); });
        string[] an = { "Coral", "Butter", "Mint", "Sky", "Lilac", "Rose", "Sand", "Sea" }; Pick("Highlight", an, Math.Max(0, Array.IndexOf(Store.Palette, S.Accent)), k => { S.Accent = Store.Palette[k]; App.Restyle(); });
        var sc = Screen.AllScreens; if (sc.Length > 1) Pick("Monitor", sc.Select((m, k) => "Monitor " + (k + 1) + ", " + m.Bounds.Width + " × " + m.Bounds.Height + (m.Primary ? ", main" : "")).ToArray(), Math.Max(0, Array.FindIndex(sc, m => m.DeviceName == App.Scr.DeviceName)), k => S.Monitor = sc[k].Primary ? "" : sc[k].DeviceName);
        Slide("Icon size", 32, 96, S.IconSize, v => S.IconSize = v); Check("Icons grow a little under the pointer", S.Grow, v => S.Grow = v); Check("Show the app's banner in the corner while pointing at it", S.Banner, v => S.Banner = v); Check("Game's logo on the banner", S.BannerLogo, v => { S.BannerLogo = v; Art.ForgetBanners(); }); Slide("Banner strength", 0, 100, S.BannerStrength, v => { S.BannerStrength = v; Art.ForgetBanners(); }); Check("Frosted glass", S.Glass, v => S.Glass = v); Slide("Glass tint", 0, 100, S.GlassTint, v => S.GlassTint = v);
        if (Games.Available) { y += 10; Head("Game Hub"); Check("Include games found by Game Hub", S.HubGames, v => { S.HubGames = v; Store.Scan(); }); Check("Track play time while Game Hub is closed", S.TrackPlay, v => S.TrackPlay = v); Check("Find missing banners and better icons online", S.OnlineArt, v => { S.OnlineArt = v; Icons.Forget(k => true); }); Check("Recently played set", S.ShowRecent, v => S.ShowRecent = v); }
        var ok = new Btn("Close", true); ok.Click += (s, e) => Close(); var rm = new Btn("Remove Curio…", false); var bk = new Btn("Restore a backup…", false); Buttons(ok, rm, bk); CancelButton = ok; bk.Click += (s, e) => Backups.Restore(this);
        rm.Click += (s, e) => { if (Ask.Yes(this, "Remove Curio?", "It stops starting with Windows and your normal desktop icons come back. Your sets are kept in case you return.", "Remove")) App.Remove(); };
    }
    void Head(string t) { Say(t, x, y, W, 26, 17, Ui.Ink, true); y += 30; }
    void Check(string t, bool v, Action<bool> f) { var c = new CheckBox { Text = t, UseMnemonic = false, Checked = v, Location = new Point(Ui.Px(x + 2), Ui.Px(y)), Size = new Size(Ui.Px(W), Ui.Px(28)), Font = Ui.F("", 14, false, false), ForeColor = Ui.Ink }; c.CheckedChanged += (s, e) => { f(c.Checked); Store.Commit(); }; Controls.Add(c); y += 31; }
    void Pick(string t, string[] o, int at, Action<int> f) { Say(t, x, y + 4, 110, 24, 14, Ui.Ink); var c = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, FlatStyle = FlatStyle.Flat, BackColor = Ui.Side, ForeColor = Ui.Ink, Location = new Point(Ui.Px(x + 120), Ui.Px(y)), Width = Ui.Px(270), Font = Ui.F("", 14, false, false), AccessibleName = t }; c.Items.AddRange(o); c.SelectedIndex = at; c.SelectedIndexChanged += (s, e) => { f(c.SelectedIndex); Store.Commit(); }; Controls.Add(c); y += 36; }
    void Slide(string t, int lo, int hi, int v, Action<int> f) { Say(t, x, y + 4, 110, 24, 14, Ui.Ink); var b = new TrackBar { AutoSize = false, Minimum = lo, Maximum = hi, TickStyle = TickStyle.None, SmallChange = 4, LargeChange = 8, Value = Math.Max(lo, Math.Min(hi, v)), Location = new Point(Ui.Px(x + 112), Ui.Px(y)), Size = new Size(Ui.Px(284), Ui.Px(32)), AccessibleName = t }; b.ValueChanged += (s, e) => { f(b.Value); Store.Commit(); }; Controls.Add(b); y += 36; }
}

// One copy of the layout per day, kept for two weeks.
static class Backups {
    static string Dir { get { return Path.Combine(Store.Dir, "backups"); } }
    public static void Daily(string file) {
        try { Directory.CreateDirectory(Dir); string f = Path.Combine(Dir, DateTime.Now.ToString("yyyy-MM-dd") + ".json"); if (!File.Exists(f)) File.Copy(file, f); foreach (string old in Directory.GetFiles(Dir, "*.json").OrderByDescending(p => p, StringComparer.Ordinal).Skip(14)) File.Delete(old); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
    public static void Restore(IWin32Window o) {
        using (var d = new OpenFileDialog { Title = "Restore a Curio backup", InitialDirectory = Dir, Filter = "Curio backups|*.json" }) {
            if (d.ShowDialog() != DialogResult.OK) return; var s = Store.Read(d.FileName); if (s == null) { MessageBox.Show("That file isn't a Curio backup.", "Curio"); return; }
            if (!Ask.Yes(o, "Restore " + Path.GetFileNameWithoutExtension(d.FileName) + "?", "Your current sets, folders and layout are replaced by the ones in this backup.", "Restore")) return; Store.Replace(s); App.Restyle(); App.KeysChanged();
        }
    }
}
}
