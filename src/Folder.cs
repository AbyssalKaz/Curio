using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Linq;
using System.Windows.Forms;

namespace Curio {
// A group of icons inside one set. Its icons still belong to the set, so the sorter and See all find them as usual.
public class FolderDef { public string Id = "folder:" + Guid.NewGuid().ToString("N").Substring(0, 8), Name = "New folder", Color = ""; public List<string> Items = new List<string>(); }

static class Folders {
    public static FolderDef Of(SetDef s, string id) { return s == null ? null : s.Folders.FirstOrDefault(f => f.Items.Contains(id)); }
    public static List<Item> Inside(SetDef s, FolderDef f) { var h = new HashSet<string>(Store.S.Hidden); Item i; return f.Items.Where(x => !h.Contains(x) && s.Items.Contains(x) && Store.Items.ContainsKey(x)).Select(x => Store.Items.TryGetValue(x, out i) ? i : null).ToList(); }
    // What the desktop shows for a set: folders, and the icons that aren't in one.
    public static List<Item> Top(SetDef s) {
        var l = Store.InSet(s); if (Store.Auto(s) || s.Folders.Count == 0) return l; var used = new HashSet<string>(s.Folders.SelectMany(f => f.Items));
        var r = s.Folders.Select(f => new Item { Id = f.Id, Name = f.Name, Fold = f }).ToList(); if (s.Sort != "free") r = r.OrderBy(i => i.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        r.AddRange(l.Where(i => !used.Contains(i.Id))); return r;
    }
    public static FolderDef Group(SetDef s, IEnumerable<string> ids, FolderDef f, float[] at) {
        var had = new HashSet<FolderDef>(s.Folders.Where(o => o.Items.Count > 0)); if (f == null) { f = new FolderDef(); s.Folders.Add(f); if (at != null) s.Pos[f.Id] = at; }
        foreach (string id in ids.ToList()) { if (!s.Items.Contains(id)) continue; foreach (var o in s.Folders) if (o != f) o.Items.Remove(id); if (!f.Items.Contains(id)) f.Items.Add(id); s.Pos.Remove(id); }
        s.Folders.RemoveAll(o => { bool gone = o != f && had.Contains(o) && o.Items.Count == 0; if (gone) s.Pos.Remove(o.Id); return gone; }); Store.Commit(); return f;
    }
    public static void TakeOut(SetDef s, IEnumerable<string> ids) {
        foreach (string id in ids.ToList()) { var f = Of(s, id); if (f == null) continue; f.Items.Remove(id); if (f.Items.Count == 0) Drop(s, f); } Store.Commit();
    }
    static void Drop(SetDef s, FolderDef f) { s.Folders.Remove(f); s.Pos.Remove(f.Id); }
    public static void Ungroup(SetDef s, FolderDef f) { Drop(s, f); Store.Commit(); }
    public static void MoveTo(SetDef from, FolderDef f, SetDef to, bool keep) {
        var ids = f.Items.Where(from.Items.Contains).ToList(); if (!keep) Drop(from, f); foreach (string id in ids) { var o = Of(to, id); if (o != null) o.Items.Remove(id); }
        Store.Put(ids, to, keep); if (!Store.Auto(to)) { to.Folders.Add(new FolderDef { Name = f.Name, Color = f.Color, Items = ids }); foreach (string id in ids) to.Pos.Remove(id); } Store.Commit();
    }
    // Icons that left a set leave its folders too; a folder emptied that way goes with them.
    public static void Prune() {
        foreach (var s in Store.S.Sets) { if (s.Folders == null) s.Folders = new List<FolderDef>(); if (s.Folders.Count == 0) continue; var have = new HashSet<string>(s.Items); foreach (var f in s.Folders.ToList()) if (f.Items.RemoveAll(i => !have.Contains(i)) > 0 && f.Items.Count == 0) Drop(s, f); }
    }
    public static void Tile(Graphics g, Item i, int x, int y, int size) {
        var r = new RectangleF(x + 1, y + 1, size - 2, size - 2); bool tint = !string.IsNullOrEmpty(i.Fold.Color); Color fc = tint ? Ui.C(i.Fold.Color) : Color.White;
        if (Store.S.Glass) { using (var p = Ui.Round(r, 13 * Ui.Scale)) using (var b = new LinearGradientBrush(new RectangleF(r.X, r.Y - 1, r.Width, r.Height + 2), Color.FromArgb(tint ? 150 : 82, fc), Color.FromArgb(tint ? 105 : 44, fc), 90f)) { using (var d = new SolidBrush(Color.FromArgb(70, Ui.Side))) g.FillPath(d, p); g.FillPath(b, p); } Ui.Stroke(g, r, 13, Color.FromArgb(120, 255, 255, 255), 1); }
        else { Ui.Fill(g, r, 13, Color.FromArgb(tint ? 225 : 200, tint ? fc : Ui.Side)); Ui.Stroke(g, r, 13, Color.FromArgb(150, Ui.Soft), 1); }
        var s = Store.S.Sets.FirstOrDefault(t => t.Folders.Contains(i.Fold)); if (s == null) return; var l = Inside(s, i.Fold); int per = 2, gap = Math.Max(2, size / 18), pad = Math.Max(5, size / 8), m = (size - 2 * pad - (per - 1) * gap) / per;
        for (int k = 0; k < Math.Min(l.Count, per * per); k++) Icons.Draw(g, l[k], x + pad + (k % per) * (m + gap), y + pad + (k / per) * (m + gap), m);
    }
    public static void Menu(ToolStripItemCollection c, SetDef s, List<string> ids, IWin32Window owner) {
        if (s == null || Store.Auto(s)) return; var m = Menus.Add(c, "Folder", null); var now = ids.Count == 0 ? null : Of(s, ids[0]); if (!ids.TrueForAll(i => Of(s, i) == now)) now = null;
        foreach (var f in s.Folders) { var t = f; Menus.Add(m.DropDownItems, f.Name, () => Group(s, ids, t, null), f == now); } if (s.Folders.Count > 0) m.DropDownItems.Add(new ToolStripSeparator());
        Menus.Add(m.DropDownItems, "New folder…", () => { string n = Ask.Text(owner, "New folder", "Name this folder.", "New folder"); if (string.IsNullOrEmpty(n)) return; float[] at; s.Pos.TryGetValue(ids[0], out at); Group(s, ids, null, s.Sort == "free" ? at : null).Name = n; Store.Commit(); });
        if (ids.Any(i => Of(s, i) != null)) Menus.Add(m.DropDownItems, "Take out of folder", () => TakeOut(s, ids));
    }
}

// The popup. It grows out of the folder's tile and shrinks back into it.
class FolderForm : LayeredForm {
    class Spot { public Item I; public RectangleF R; }
    readonly SetDef set; readonly FolderDef f; readonly DesktopForm desk; readonly Rectangle tile; Rectangle panel, start; readonly List<Spot> spots = new List<Spot>();
    readonly Timer clock = new Timer { Interval = 10 }; DateTime t0; float from, to, at; bool closing, menu, edit, all; string text; Bitmap shot;
    int ic, cw, ch, cols; float scroll, max; Spot hot, press, drag; Point down, mouse; int slot = -1; readonly Action again; readonly DateTime born = DateTime.Now; float Head { get { return Ui.Px(52); } } float Pad { get { return Ui.Px(14); } }
    public FolderDef Folder { get { return f; } }

    public FolderForm(DesktopForm d, SetDef s, FolderDef fold, Rectangle tileOnScreen, bool rename, bool byHover) : base(!byHover) {
        desk = d; set = s; f = fold; tile = tileOnScreen; Text = fold.Name; hover = byHover; if (!hover) TopMost = true; again = () => { if (!Store.S.Sets.Contains(set) || !set.Folders.Contains(f)) { Bye(); return; } Lay(); Dirty(); }; text = f.Name; edit = all = rename;
        ic = Ui.Px(Math.Min(64, Store.S.IconSize)); cw = ic + Ui.Px(42); ch = ic + Ui.Px(48); Place(); Lay(); glass = Glass.Take(new Rectangle(Left + panel.X, Top + panel.Y, panel.Width, panel.Height)); Store.Changed += again; Icons.Loaded += again; Play.Changed += again;
        clock.Tick += (x, e) => Step(); if (Native.Win) Opacity255 = 0;
    }
    void Place() {
        int n = Math.Max(1, Folders.Inside(set, f).Count); cols = Math.Max(3, Math.Min(6, (int)Math.Ceiling(Math.Sqrt(n * 1.4)))); var a = App.Scr.WorkingArea; int rows = Math.Max(1, Math.Min((n + cols - 1) / cols, Math.Max(1, (int)((a.Height - Ui.Px(120)) / (float)ch))));
        int w = cols * cw + (int)(2 * Pad), h = (int)(Head + rows * ch + Pad), x = tile.X + tile.Width / 2 - w / 2, y = tile.Y + tile.Height / 2 - h / 2, m = Ui.Px(10);
        x = Math.Max(a.Left + m, Math.Min(a.Right - m - w, x)); y = Math.Max(a.Top + m, Math.Min(a.Bottom - m - h, y));
        var scr = new Rectangle(x, y, w, h); var all = Rectangle.Union(scr, tile); Bounds = all; panel = new Rectangle(x - all.X, y - all.Y, w, h); start = new Rectangle(tile.X - all.X, tile.Y - all.Y, tile.Width, tile.Height);
    }
    void Lay() {
        var l = Folders.Inside(set, f); spots.Clear(); for (int k = 0; k < l.Count; k++) spots.Add(new Spot { I = l[k], R = Cell(k) });
        max = Math.Max(0, ((l.Count + cols - 1) / cols) * ch - (panel.Height - Head - Pad)); scroll = Math.Min(scroll, max); if (hot != null) hot = spots.FirstOrDefault(s => s.I.Id == hot.I.Id);
    }
    RectangleF Cell(int k) { return new RectangleF(panel.X + Pad + (k % cols) * cw, panel.Y + Head + (k / cols) * ch, cw, ch); }

    protected override void OnShown(EventArgs e) { base.OnShown(e); Animate(0, 1); if (hover) { watch.Tick += (s, x) => Watch(); watch.Start(); return; } if (Native.Win) Native.SetForegroundWindow(Handle); Activate(); }
    void Animate(float a, float b) {
        from = a; to = b; at = a; t0 = DateTime.Now; if (Native.Win && !SystemInformation.UIEffectsEnabled) t0 = t0.AddSeconds(-1);
        if (shot != null) shot.Dispose(); shot = new Bitmap(panel.Width, panel.Height, PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(shot)) { Ui.Setup(g); g.TranslateTransform(-panel.X, -panel.Y); Panel(g); }
        clock.Start(); Step();
    }
    void Step() {
        float t = Math.Min(1, (float)(DateTime.Now - t0).TotalMilliseconds / (to > from ? 210 : 140)), k = to > from ? 1 - (float)Math.Pow(1 - t, 3.4) : t * t; at = from + (to - from) * k;
        Opacity255 = (byte)Math.Max(1, Math.Min(255, at * 2.2f * 255)); if (t >= 1 && closing && Dialog.Depth > 0) return;      // faded out, but it still owns an open window
        if (t >= 1) { clock.Stop(); if (closing) { Close(); return; } if (shot != null) { shot.Dispose(); shot = null; } } Redraw();
    }
    public void Bye() { if (closing || Dialog.Depth > 0) return; if (edit) Named(); closing = true; desk.Banner(null); watch.Stop(); desk.FolderClosed(f.Id); drag = press = null; if (IsHandleCreated) Animate(at, 0); else Close(); }
    protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (!menu && Dialog.Depth == 0 && (DateTime.Now - born).TotalMilliseconds > 250) Bye(); }
    protected override void OnFormClosed(FormClosedEventArgs e) { clock.Dispose(); watch.Dispose(); Store.Changed -= again; Icons.Loaded -= again; Play.Changed -= again; if (shot != null) shot.Dispose(); shot = null; if (glass != null) glass.Dispose(); base.OnFormClosed(e); }

    protected override void Render(Graphics g) {
        if (shot == null) { Panel(g); return; }
        g.InterpolationMode = InterpolationMode.Bilinear; g.PixelOffsetMode = PixelOffsetMode.Half; Func<int, int, float> mix = (a, b) => a + (b - a) * at;
        g.DrawImage(shot, new RectangleF(mix(start.X, panel.X), mix(start.Y, panel.Y), mix(start.Width, panel.Width), mix(start.Height, panel.Height)));
    }
    void Panel(Graphics g) {
        var r = new RectangleF(panel.X + 1, panel.Y + 1, panel.Width - 2, panel.Height - 2); Glass.Panel(g, glass, panel.X, panel.Y, r, 18, Color.FromArgb(248, Ui.Base));
        var title = Title(g); if (edit) { Ui.Fill(g, title, 8, Color.FromArgb(glass == null ? 255 : 120, Ui.Side)); if (all && text != "") Ui.Fill(g, new RectangleF(title.X + Ui.Px(8), title.Y + Ui.Px(7), Math.Min(title.Width - Ui.Px(16), Ui.Width(g, text, 18, true)), title.Height - Ui.Px(14)), 3, Ui.Line); }
        else if (title.Contains(mouse) && hot == null && drag == null) Ui.Fill(g, title, 8, Glass.Veil(glass, Ui.Raised));
        Ui.Text(g, text, new RectangleF(title.X + Ui.Px(8), title.Y, title.Width - Ui.Px(8), title.Height), 18, Ui.Ink, true);
        if (edit && !all) { float x = Math.Min(title.Right - Ui.Px(6), title.X + Ui.Px(9) + (text == "" ? 0 : Ui.Width(g, text, 18, true))); using (var p = new Pen(Ui.Butter, Ui.Px(2))) g.DrawLine(p, x, title.Y + Ui.Px(8), x, title.Bottom - Ui.Px(8)); }
        if (spots.Count == 0) { Ui.Text(g, "Drag icons onto this folder to fill it", new RectangleF(panel.X, panel.Y + Head, panel.Width, panel.Height - Head - Pad), 14, glass == null ? Ui.Soft : Ui.Ink, false, false, StringAlignment.Center); return; }
        var clip = g.Save(); g.SetClip(new RectangleF(panel.X, panel.Y + Head - Ui.Px(4), panel.Width, panel.Height - Head - Ui.Px(4)), CombineMode.Intersect); int at = 0, cur = drag == null ? -1 : spots.IndexOf(drag);
        for (int k = 0; k < spots.Count; k++) { if (k == cur) continue; if (cur >= 0 && at == slot) at++; var c = cur >= 0 ? Cell(at) : spots[k].R; at++; One(g, spots[k], new RectangleF(c.X, c.Y - scroll, c.Width, c.Height), false); }
        g.Restore(clip); if (max > 0) { float v = panel.Height - Head - Pad, th = v * v / (v + max); Ui.Fill(g, new RectangleF(panel.Right - Ui.Px(9), panel.Y + Head + (v - th) * scroll / max, Ui.Px(4), th), 2, Ui.Line); }
        if (drag != null) One(g, drag, new RectangleF(mouse.X - cw / 2f, mouse.Y - ic / 2f - Ui.Px(6), cw, ch), true);
    }
    void One(Graphics g, Spot s, RectangleF r, bool lift) {
        if (!lift && s == hot && drag == null) Ui.Fill(g, new RectangleF(r.X + 2, r.Y + 1, r.Width - 4, r.Height - 4), 9, Glass.Veil(glass, Ui.Line)); int x = (int)(r.X + (r.Width - ic) / 2), y = (int)r.Y + Ui.Px(6); Icons.Draw(g, s.I, x, y, ic); if (!lift) Trophy.Badge(g, s.I, new RectangleF(x, y, ic, ic), s == hot && drag == null);
        if (Play.Playing(s.I)) Ui.Pin(g, x + ic - Ui.Px(3), y + Ui.Px(3), 5, Ui.C("#7fcfa5")); if (!lift) Ui.Text(g, Store.NameOf(s.I), new RectangleF(r.X + Ui.Px(3), r.Y + ic + Ui.Px(9), r.Width - Ui.Px(6), Ui.Px(34)), 12, Ui.Ink, false, false, StringAlignment.Center, StringAlignment.Near, true);
    }
    RectangleF Title(Graphics g) { float w = Math.Max(Ui.Px(90), Math.Min(panel.Width - 2 * Pad, Ui.Width(g, text == "" ? " " : text, 18, true) + Ui.Px(20))); return new RectangleF(panel.X + Pad, panel.Y + Ui.Px(10), w, Ui.Px(36)); }
    bool OnTitle(Point p) { using (var b = new Bitmap(1, 1)) using (var g = Graphics.FromImage(b)) return Title(g).Contains(p); }
    void Named() { edit = false; text = text.Trim(); if (text == "") text = f.Name; if (text != f.Name) { f.Name = text; Store.Commit(); } Dirty(); }

    Spot At(Point p) { if (p.Y < panel.Y + Head || !panel.Contains(p)) return null; return spots.FirstOrDefault(s => s.R.Contains(p.X, p.Y + scroll)); }
    protected override void OnMouseDown(MouseEventArgs e) { down = mouse = e.Location; press = null; if (clock.Enabled || hover && (DateTime.Now - born).TotalMilliseconds < 550) return;      // a click meant for the folder itself must not open what just appeared under it
        if (!panel.Contains(e.Location)) { Bye(); return; } if (edit && !OnTitle(e.Location)) Named(); if (e.Button == MouseButtons.Left) press = At(e.Location); }
    protected override void OnMouseMove(MouseEventArgs e) {
        mouse = e.Location; if (clock.Enabled) return; if (press != null && drag == null && !Store.S.Locked && (Math.Abs(e.X - down.X) > 5 || Math.Abs(e.Y - down.Y) > 5)) drag = press;
        if (drag != null) {
            var keep = panel; keep.Inflate(Ui.Px(10), Ui.Px(10)); if (!keep.Contains(e.Location)) { string id = drag.I.Id; var at = PointToScreen(e.Location); drag = press = null; Capture = false; desk.Carry(set, id, at); Bye(); return; }      // dragged out: the desktop carries on with it
            int c = Math.Max(0, Math.Min(cols - 1, (int)((e.X - panel.X - Pad) / cw))), r = Math.Max(0, (int)((e.Y - panel.Y - Head + scroll) / ch)); slot = Math.Min(spots.Count - 1, r * cols + c); Dirty(); return;
        }
        var h = At(e.Location); bool t = h == null && OnTitle(e.Location); Cursor = h != null ? Cursors.Hand : t ? Cursors.IBeam : Cursors.Default; if (h != hot || t || titled) Dirty(); titled = t; hot = h; desk.Banner(h == null ? null : h.I);
    }
    // Opened by hovering: it never takes the keyboard unless it's clicked, and it closes once the pointer has been away for a moment.
    readonly bool hover; DateTime left = DateTime.MaxValue; readonly Timer watch = new Timer { Interval = 60 };
    protected override bool ClickActivates { get { return true; } }
    protected override CreateParams CreateParams { get { var c = base.CreateParams; if (Native.Win) c.ExStyle |= 8; return c; } }
    void Watch() {
        var p = Cursor.Position; var near = new Rectangle(Left + panel.X, Top + panel.Y, panel.Width, panel.Height); near.Inflate(Ui.Px(12), Ui.Px(12));
        if (near.Contains(p) || tile.Contains(p) || menu || Dialog.Depth > 0 || edit || drag != null || MouseButtons != MouseButtons.None || clock.Enabled) { left = DateTime.MaxValue; return; }
        if (left == DateTime.MaxValue) left = DateTime.Now; else if ((DateTime.Now - left).TotalMilliseconds > 260) Bye();
    }
    bool titled; readonly Bitmap glass;
    protected override void OnMouseLeave(EventArgs e) { desk.Banner(null); if (drag == null && hot != null) { hot = null; Dirty(); } }
    protected override void OnMouseWheel(MouseEventArgs e) { if (max > 0) { scroll = Math.Max(0, Math.Min(max, scroll - e.Delta)); Dirty(); } }
    protected override void OnMouseUp(MouseEventArgs e) {
        if (closing || clock.Enabled) return; var p = press; press = null;
        if (drag != null) { string id = drag.I.Id; drag = null; var vis = spots.Select(s => s.I.Id).ToList(); vis.Remove(id); vis.Insert(Math.Max(0, Math.Min(vis.Count, slot)), id); f.Items = vis.Concat(f.Items.Where(x => !vis.Contains(x))).ToList(); Store.Commit(); return; }
        if (e.Button == MouseButtons.Right) { var h = At(e.Location); if (h == null) return; menu = true; var m = Menus.ForIcons(new List<Item> { h.I }, set, this); m.Closed += (s, x) => { try { BeginInvoke((Action)(() => menu = false)); } catch (InvalidOperationException) { menu = false; } }; m.Show(this, e.Location); return; }
        if (e.Button != MouseButtons.Left) return; if (p != null && p == At(e.Location) && Math.Abs(e.X - down.X) < 8 && Math.Abs(e.Y - down.Y) < 8) { App.Launch(p.I); Bye(); return; } if (!edit && OnTitle(e.Location) && OnTitle(down)) { edit = all = true; Dirty(); } else if (edit) { all = false; Dirty(); }
    }
    protected override void OnKeyPress(KeyPressEventArgs e) { if (edit && !char.IsControl(e.KeyChar) && (all || text.Length < 40)) { if (all) text = ""; all = false; text += e.KeyChar; Dirty(); } base.OnKeyPress(e); }
    protected override bool ProcessCmdKey(ref Message m, Keys k) {
        if (k == Keys.Escape) { if (edit) { text = f.Name; edit = false; Dirty(); } else Bye(); return true; }
        if (edit && k == Keys.Enter) { Named(); return true; } if (edit && k == Keys.Back) { if (all) text = ""; else if (text.Length > 0) text = text.Substring(0, text.Length - 1); all = false; Dirty(); return true; } if (k == Keys.F2 && !edit) { edit = all = true; Dirty(); return true; }
        return base.ProcessCmdKey(ref m, k);
    }
}
}
