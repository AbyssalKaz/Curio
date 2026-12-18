using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Curio {
// The layer that sits on the wallpaper, under every other window.
class DesktopForm : LayeredForm {
    class Chip { public RectangleF R; public string Key, Text; public SetDef Set; }
    readonly List<Chip> chips = new List<Chip>();
    RectangleF bar; bool open, arrange, raised; string hotChip;
    Dictionary<string, float[]> pos = new Dictionary<string, float[]>(); List<Item> items = new List<Item>(); int idle; readonly Stack<KeyValuePair<string, Dictionary<string, float[]>>> undo = new Stack<KeyValuePair<string, Dictionary<string, float[]>>>();
    int cw, ch, cols, rows, top, left;
    readonly Dictionary<string, Bitmap> cells = new Dictionary<string, Bitmap>();
    readonly HashSet<string> sel = new HashSet<string>(); string hot, press; Point down, mouse; bool dragging, marquee, narrowed;
    readonly Timer tick = new Timer { Interval = 300 };
    readonly int msgShow = Native.Win ? Native.RegisterWindowMessage("CurioShowSorter") : -1, msgTaskbar = Native.Win ? Native.RegisterWindowMessage("TaskbarCreated") : -1;
    public readonly List<string> TakenKeys = new List<string>(); bool keysOn;

    public DesktopForm() : base(false) {
        Text = "Curio desktop"; Fit();
        AllowDrop = Store.S.DeskMenu; Play.Changed += () => { if (Store.Active != null) Refresh2(); }; Trophy.Changed += () => { if (Store.Active != null) Refresh2(); }; Store.Changed += () => { if (AllowDrop != Store.S.DeskMenu) AllowDrop = Store.S.DeskMenu; };
        Store.Changed += Refresh2; Icons.Loaded += () => { DropCells(); Dirty(); };
        tick.Tick += (s, e) => Tick(); tick.Start(); wash.Tick += (s, e) => Wash1(); peek.Tick += (s, e) => { peek.Stop(); var p = PointToClient(Cursor.Position); if (hot != null && HitIcon(p) == hot && MouseButtons == MouseButtons.None) OpenFolder(hot, false, true); };
        slider.Tick += (s, e) => Slide(); dwell.Tick += (s, e) => { dwell.Stop(); if (dragging && over != null) { ready = true; Dirty(); } };
    }
    // Free placement runs right to the screen edges: the icon's picture stays visible, its empty margins may hang over.
    RectangleF Area { get { int ic = Ui.Px(Store.S.IconSize), m = (cw - ic) / 2, t = Ui.Px(8); return RectangleF.FromLTRB(-(left + m) / (float)cw, -(top + t) / (float)ch, (Width - left - m - ic) / (float)cw, (Height - top - t - ic) / (float)ch); } }
    void DropCells() { foreach (var b in cells.Values) b.Dispose(); cells.Clear(); }
    // With an auto-hiding taskbar the free area is the whole screen. Stay one pixel short, or Windows takes this for a full-screen
    // game and stops the taskbar and notifications from appearing.
    static Rectangle Space() { var s = App.Scr; var r = s.WorkingArea; if (r == s.Bounds) r.Height -= 1; return r; }
    // A click must really activate this window: that is what closes the Start menu and lets the taskbar hide.
    protected override bool ClickActivates { get { return true; } }
    bool menuOpen;
    public void Fit() {
        var r = Space(); if (Bounds != r) Bounds = r; Refresh2();
    }
    public void Refresh2() {
        var S = Store.S; int ic = Ui.Px(S.IconSize);
        cw = ic + Ui.Px(S.Labels ? 46 : 26); ch = ic + Ui.Px(S.Labels ? 50 : 24); top = Ui.Px(30); left = Ui.Px(10);
        cols = Math.Max(1, (Width - 2 * left) / cw); rows = Math.Max(1, (Height - top - Ui.Px(8)) / ch);
        var a = Store.Active; items = a == null ? new List<Item>() : Folders.Top(a);
        pos = a == null ? new Dictionary<string, float[]>() : Placer.Compute(a, items, cols, rows, Area);
        sel.RemoveWhere(i => !pos.ContainsKey(i)); if (a == null) arrange = false; if (a == null || arrange) Banner(null);
        DropCells(); Dirty();
    }
    RectangleF CellAt(float[] p) { return new RectangleF((float)Math.Round(left + p[0] * cw), (float)Math.Round(top + p[1] * ch), cw, ch); }

    protected override void Render(Graphics g) {
        var S = Store.S; if (!S.Onboarded) return;
        if (S.DeskMenu) g.Clear(Color.FromArgb(1, 0, 0, 0));      // invisible, but lets the empty desktop take right-clicks and drag-selection
        Paint(g, under); Paint(g, over1);
        if (arrange) {
            using (var b = new SolidBrush(Color.FromArgb(120, Ui.Side))) g.FillRectangle(b, 0, 0, Width, Height);
            using (var b = new SolidBrush(Color.FromArgb(70, Ui.Soft))) for (int c = 0; c <= cols; c++) for (int r = 0; r <= rows; r++) g.FillEllipse(b, left + c * cw - 1.5f, top + r * ch - 1.5f, 3, 3);
        }
        var m = dragging ? Pull() : null; if (m != null && m.Guides.Count > 0) Align.Draw(g, m, Pic);      // behind the icons
        foreach (var i in items) {
            float[] p; if (!pos.TryGetValue(i.Id, out p)) continue; bool moving = dragging && sel.Contains(i.Id);
            var at = CellAt(p); if (!moving) Cell(g, i, at, i.Id == hot || arrange ? 1f : 1f - .82f * Covered(at));
        }
        if (dragging && ready && pos.ContainsKey(over)) { var q = Pic(pos[over]); q.Inflate(Ui.Px(7), Ui.Px(7)); Ui.Fill(g, q, 16, Color.FromArgb(90, Ui.Butter)); Ui.Stroke(g, q, 16, Ui.Butter, 2); Cell(g, items.First(i => i.Id == over), CellAt(pos[over]), 1f); }
        if (dragging) { foreach (var i in items) if (sel.Contains(i.Id)) { var q = pos[i.Id]; var r = CellAt(new[] { q[0] + m.Dx, q[1] + m.Dy }); Cell(g, i, r, 1f); } }
        if (marquee) { var r = Box(); Ui.Fill(g, r, 3, Color.FromArgb(50, Ui.Butter)); Ui.Stroke(g, r, 3, Color.FromArgb(200, Ui.Butter), 1); }
        Bar(g);
    }
    // How far the dragged icons really move: with the pointer, or pulled into line with their neighbours. Shift switches the pull off.
    Align.Hit Pull() {
        float dx = (mouse.X - down.X) / (float)cw, dy = (mouse.Y - down.Y) / (float)ch; var a = Store.Active; int ic = Ui.Px(Store.S.IconSize);
        if (Store.S.Snap || !Store.S.Align || a == null || Store.Auto(a) || ready || bar.Contains(mouse) || (ModifierKeys & Keys.Shift) != 0) return new Align.Hit { Dx = dx, Dy = dy };
        return Align.Find(pos, sel, press, dx, dy, cw, ch, ic, Ui.Px(11), Area);
    }
    void LineUp(List<string> ids, int how) {
        var a = Store.Active; if (a == null || Store.Auto(a)) return; int ic = Ui.Px(Store.S.IconSize); var at = new Dictionary<string, float[]>(pos); Keep(a);
        if (how == 2 || !Align.Straighten(at, ids, how, (ic + 4f) / (how == 0 ? cw : ch), Area)) Align.Block(at, ids, cols, rows, Area);
        a.Sort = "free"; foreach (var kv in at) a.Pos[kv.Key] = kv.Value; Store.Commit();
    }
    void LineMenu(ContextMenuStrip m) {
        var a = Store.Active; if (a == null || Store.Auto(a) || Store.S.Locked && !arrange) return; var ids = items.Where(i => sel.Contains(i.Id) && pos.ContainsKey(i.Id)).Select(i => i.Id).ToList(); if (ids.Count == 0) return;
        var l = Menus.Add(new ContextMenuStrip().Items, "Line up", null);
        if (ids.Count > 1) { Menus.Add(l.DropDownItems, "In an even row", () => LineUp(ids, 0)); Menus.Add(l.DropDownItems, "In an even column", () => LineUp(ids, 1)); Menus.Add(l.DropDownItems, "In a block", () => LineUp(ids, 2)); }
        else { var r = Align.Run(pos, ids[0], 0); var c = Align.Run(pos, ids[0], 1); Menus.Add(l.DropDownItems, "Even out this row", () => LineUp(r, 0)).Enabled = r.Count > 1; Menus.Add(l.DropDownItems, "Even out this column", () => LineUp(c, 1)).Enabled = c.Count > 1; }
        int at = 0; for (int k = 0; k < m.Items.Count; k++) if (m.Items[k].Text == "Move to" || m.Items[k].Text.StartsWith("Move ")) { at = k; break; } m.Items.Insert(at, l);
    }
    // ---- folders ----
    string over; bool ready; readonly Timer dwell = new Timer { Interval = 380 }; FolderForm popup; string shut; DateTime shutAt;
    RectangleF Pic(float[] p) { var r = CellAt(p); int ic = Ui.Px(Store.S.IconSize); return new RectangleF(r.X + (cw - ic) / 2, r.Y + Ui.Px(8), ic, ic); }
    // Passing over an icon means nothing; resting on one offers to group with it. A folder accepts straight away.
    void Aim(Point p) {
        string t = null; var a = Store.Active;
        if (a != null && !Store.Auto(a) && !bar.Contains(p) && !sel.Any(i => i.StartsWith("folder:"))) foreach (var i in items) { float[] q; if (!sel.Contains(i.Id) && pos.TryGetValue(i.Id, out q) && Pic(q).Contains(p)) t = i.Id; }
        if (t == over) return; over = t; ready = t != null && t.StartsWith("folder:"); dwell.Stop(); if (t != null && !ready) dwell.Start();
    }
    // ---- the banner behind the icons ----
    class Wash { public string Id; public Bitmap B; public float A; }
    Wash under, over1; Item wantItem; string want, loading; DateTime wantAt; readonly Timer wash = new Timer { Interval = 16 };
    static void Paint(Graphics g, Wash w) {
        if (w == null || w.A <= .01f) return; if (w.A >= .99f) { g.DrawImageUnscaled(w.B, 0, 0); return; }
        using (var ia = new System.Drawing.Imaging.ImageAttributes()) { var m = new System.Drawing.Imaging.ColorMatrix(); m.Matrix33 = w.A; ia.SetColorMatrix(m); g.DrawImage(w.B, new Rectangle(0, 0, w.B.Width, w.B.Height), 0, 0, w.B.Width, w.B.Height, GraphicsUnit.Pixel, ia); }
    }
    public void Banner(Item i) {
        if (i != null && (i.Fold != null || !Store.S.Banner || arrange)) i = null; string id = i == null ? null : i.Id; if (id == want) return; want = id; wantItem = i; wantAt = DateTime.Now; if (id != null || over1 != null || under != null) wash.Start();
    }
    void Wash1() {
        double age = (DateTime.Now - wantAt).TotalMilliseconds; bool right = over1 != null && over1.Id == want;
        // A short pause first, so sweeping across the desktop doesn't set off a slideshow.
        if (want != null && !right && loading != want && age > 120) {
            var it = wantItem; string id = loading = want; int w = Width, h = Height; System.Threading.ThreadPool.QueueUserWorkItem(_ => { Bitmap b = null; try { b = Art.Banner(it, w, h); } catch (Exception) { }
                try { BeginInvoke((Action)(() => { if (loading == id) loading = null; if (want != id) return; if (b == null) { want = null; return; } under = over1; over1 = new Wash { Id = id, B = b }; wash.Start(); })); } catch (InvalidOperationException) { } });
        }
        float a0 = over1 == null ? 0 : over1.A, u0 = under == null ? 0 : under.A; if (over1 != null) over1.A = right ? Math.Min(1, a0 + .085f) : age > 200 ? Math.Max(0, a0 - .07f) : a0; if (under != null) { under.A = Math.Max(0, u0 - .07f); if (under.A <= 0) under = null; }
        if (over1 != null && over1.A <= 0 && !right) over1 = null; bool moving = (over1 == null ? 0 : over1.A) != a0 || (under == null ? 0 : under.A) != u0; if (moving) Dirty(); else if (want == null ? over1 == null : right) wash.Stop();
    }
    string rested; readonly Timer peek = new Timer { Interval = 320 };
    void Peek() {
        if (hot != rested) rested = null; bool want = Store.S.HoverFolders && hot != null && hot.StartsWith("folder:") && hot != rested && popup == null && !arrange && !dragging && !marquee && !menuOpen && press == null && MouseButtons == MouseButtons.None;
        if (!want) peek.Stop(); else if (!peek.Enabled) peek.Start();
    }
    void OpenFolder(string id, bool rename, bool hover = false) {
        peek.Stop();
        var a = Store.Active; var f = a == null ? null : a.Folders.FirstOrDefault(x => x.Id == id); float[] p; if (f == null || !pos.TryGetValue(id, out p) || shut == id && !rename && (DateTime.Now - shutAt).TotalMilliseconds < 350) return;
        if (popup != null) popup.Bye(); var n = new FolderForm(this, a, f, RectangleToScreen(Rectangle.Round(Pic(p))), rename, hover); popup = n; n.FormClosed += (s, e) => { if (popup == n) popup = null; n.Dispose(); }; n.Show();
    }
    public void FolderClosed(string id) {
        shut = id; shutAt = DateTime.Now; float[] p;       // closed with the pointer still on the folder: wait until it moves off before hovering counts again
        if (pos.TryGetValue(id, out p) && CellAt(p).Contains(PointToClient(Cursor.Position))) rested = id;
    }
    // An icon dragged out of an open folder: put it under the pointer and keep dragging.
    public void Carry(SetDef s, string id, Point screen) {
        if (s != Store.Active) { Folders.TakeOut(s, new[] { id }); return; } var p = PointToClient(screen); foreach (var kv in pos) s.Pos[kv.Key] = kv.Value; s.Sort = "free"; s.Pos[id] = CellOf(p); Folders.TakeOut(s, new[] { id });
        if (!pos.ContainsKey(id) || (MouseButtons & MouseButtons.Left) == 0) return; sel.Clear(); sel.Add(id); press = id; down = mouse = p; dragging = true; Capture = true; Dirty();
    }
    Rectangle Box() { return Rectangle.FromLTRB(Math.Min(down.X, mouse.X), Math.Min(down.Y, mouse.Y), Math.Max(down.X, mouse.X), Math.Max(down.Y, mouse.Y)); }

    // How strongly a banner's logo is showing where this icon sits.
    float Covered(RectangleF r) { float a = 0; foreach (var w in new[] { under, over1 }) if (w != null && w.B.Tag is RectangleF && ((RectangleF)w.B.Tag).IntersectsWith(r)) a = Math.Max(a, w.A); return a; }
    void Cell(Graphics g, Item i, RectangleF r, float alpha) {
        bool s = sel.Contains(i.Id), h = hot == i.Id && !dragging; bool p = i.Fold == null ? Play.Playing(i) : Folders.Inside(Store.Active, i.Fold).Any(Play.Playing);
        int cutL = Math.Max(0, -(int)r.X), cutR = Math.Max(0, (int)r.X + cw - Width); if (dragging && s) cutL = cutR = 0;
        string key = i.Id + (s ? "#s" : "") + (h ? "#h" : "") + (p ? "#p" : "") + "#" + cutL + "," + cutR; Bitmap b;
        if (!cells.TryGetValue(key, out b)) {
            b = new Bitmap(cw, ch, System.Drawing.Imaging.PixelFormat.Format32bppPArgb); int ic = Ui.Px(Store.S.IconSize);
            using (var c = Graphics.FromImage(b)) {
                Ui.Setup(c); var all = new RectangleF(1, 1, cw - 2, ch - 2);
                // Nearly invisible, but enough to make the whole cell clickable rather than just the icon's pixels.
                Ui.Fill(c, all, 8, s ? Color.FromArgb(95, Ui.Soft) : h ? Color.FromArgb(55, 255, 255, 255) : Color.FromArgb(1, 0, 0, 0));
                if (s) Ui.Stroke(c, all, 8, Color.FromArgb(170, Ui.Ink), 1);
                if (i.Fold != null) Folders.Tile(c, i, (cw - ic) / 2, Ui.Px(8), ic); else { int gr = h && Store.S.Grow ? Math.Min(Ui.Px(12), ic / 8) : 0; Icons.Draw(c, i, (cw - ic - gr) / 2, Ui.Px(8) - gr / 2, ic + gr); }
                if (i.Fold == null) Trophy.Badge(c, i, new RectangleF((cw - ic) / 2, Ui.Px(8), ic, ic), h);
                if (Store.S.Labels) Ui.Shadowed(c, Store.NameOf(i), new RectangleF(cutL + Ui.Px(3), ic + Ui.Px(12), cw - cutL - cutR - Ui.Px(6), Ui.Px(35)), 12);
                if (p) { Ui.Pin(c, (cw + ic) / 2f - Ui.Px(3), Ui.Px(11), 7, Ui.Side); Ui.Pin(c, (cw + ic) / 2f - Ui.Px(3), Ui.Px(11), 5, Ui.C("#7fcfa5")); }
            }
            cells[key] = b;
        }
        if (alpha < .995f) { using (var ia = new System.Drawing.Imaging.ImageAttributes()) { var m = new System.Drawing.Imaging.ColorMatrix(); m.Matrix33 = alpha; ia.SetColorMatrix(m); g.DrawImage(b, new Rectangle((int)r.X, (int)r.Y, b.Width, b.Height), 0, 0, b.Width, b.Height, GraphicsUnit.Pixel, ia); } return; }
        g.DrawImageUnscaled(b, (int)r.X, (int)r.Y);
    }

    // ---- the switcher: a small tab at the top edge that opens into the list of sets ----
    Bitmap strip; float slide; readonly Timer slider = new Timer { Interval = 15 }; DateTime slideAt;
    void Slide() { float t = open || arrange || dragging ? 1 : 0, d = (float)(DateTime.Now - slideAt).TotalMilliseconds / 150f; slideAt = DateTime.Now; slide = t > slide ? Math.Min(t, slide + d) : Math.Max(t, slide - d); if (slide == t) slider.Stop(); Dirty(); }
    void Bar(Graphics g) {
        chips.Clear(); var S = Store.S; var a = Store.Active;
        if (!open && !arrange && !(dragging)) {
            if (!S.Handle && slide <= 0) { bar = RectangleF.Empty; Shut(); return; }
            bar = new RectangleF(Width / 2f - Ui.Px(90), 0, Ui.Px(180), Ui.Px(18));      // a generous place to point at
            if (slide <= 0) { Shut(); using (var b = new SolidBrush(Color.FromArgb(1, 0, 0, 0))) g.FillRectangle(b, bar); Line(g, Ui.Px(7)); return; }
        }
        if ((open || arrange || dragging ? 1 : 0) != slide && !slider.Enabled) { slideAt = DateTime.Now; slider.Start(); }
        bool going = !open && !arrange && !dragging; var rest = bar;
        var left1 = new List<Chip>();
        if (arrange) {
            left1.Add(new Chip { Key = "!tidy", Text = "Close the gaps" }); left1.Add(new Chip { Key = "!name", Text = "Sort by name" });
            left1.Add(new Chip { Key = "!most", Text = "Sort by most played" }); if (undo.Count > 0) left1.Add(new Chip { Key = "!undo", Text = "Undo" }); left1.Add(new Chip { Key = "!align", Text = S.Align && !S.Snap ? "Align: on" : "Align: off" }); left1.Add(new Chip { Key = "!done", Text = "Done" });
        } else {
            left1.Add(new Chip { Key = "!clear", Text = "Clear" });
            foreach (var s in S.Sets) left1.Add(new Chip { Key = s.Id, Text = s.Name, Set = s });
            if (!dragging && Store.RecentGames().Count > 0) left1.Add(new Chip { Key = "recent", Text = S.Recent.Name, Set = S.Recent });
            if (Store.Unsorted().Count > 0) left1.Add(new Chip { Key = "unsorted", Text = "Unsorted", Set = S.Inbox });
            if (!dragging) { left1.Add(new Chip { Key = "|" }); left1.Add(new Chip { Key = "!glance", Text = "See all" }); if (a != null) left1.Add(new Chip { Key = "!arrange", Text = "Arrange" }); left1.Add(new Chip { Key = "!sorter", Text = "Open sorter" }); }
        }
        float cap = 4000, total;
        do { total = Ui.Px(16); foreach (var c in left1) { float w = c.Key == "|" ? Ui.Px(14) : Math.Min(cap, Ui.Width(g, c.Text, 14, c.Set != null) + Ui.Px(c.Set != null ? 36 : 24)); c.R = new RectangleF(0, 0, w, Ui.Px(32)); total += w + Ui.Px(2); } cap = cap > 1000 ? Ui.Px(170) : cap - Ui.Px(12); } while (total > Width * .94f && cap > Ui.Px(50));
        string say = arrange ? "Drag icons anywhere. Drag across empty space to pick several." : dragging && ready ? (over.StartsWith("folder:") ? "Drop to put it in this folder." : "Drop to make a folder.") : dragging ? "Drop on a set to move it there. Hold Ctrl to keep it here too." + (S.Align && !S.Snap ? " Hold Shift to ignore alignment." : "") : null;
        float hgt = Ui.Px(say != null ? 74 : 50); if (say != null) total = Math.Max(total, Ui.Width(g, say, 13) + Ui.Px(40));
        bar = new RectangleF((Width - total) / 2, -Ui.Px(14), total, hgt + Ui.Px(14));
        if (strip == null && bar.Width > 8) strip = Glass.Take(new Rectangle(Left, Top, Width, Math.Min(Height, Ui.Px(84))));      // taken before this frame reaches the screen, so the bar never sees itself
        float ease = 1 - (1 - slide) * (1 - slide), off = (1 - ease) * (bar.Bottom + Ui.Px(8)); Line(g, bar.Bottom - off + Ui.Px(15 - 7 * ease)); var held = g.Save(); g.TranslateTransform(0, -off);
        Glass.Panel(g, strip, 0, (int)off, bar, 14, Color.FromArgb(246, Ui.Side));
        float x = bar.X + (total - left1.Sum(c => c.R.Width + Ui.Px(2))) / 2, y = Ui.Px(9);
        foreach (var c in left1) {
            c.R = new RectangleF(x, y, c.R.Width, c.R.Height); x += c.R.Width + Ui.Px(2);
            if (c.Key == "|") { using (var p = new Pen(Ui.Line)) g.DrawLine(p, c.R.X + c.R.Width / 2, y + Ui.Px(6), c.R.X + c.R.Width / 2, y + Ui.Px(26)); continue; }
            bool on = !arrange && (c.Set != null ? c.Set == a : c.Key == "!clear" && a == null), hov = hotChip == c.Key, prim = c.Key == "!done";
            if (prim) Ui.Fill(g, c.R, 8, Ui.Butter); else if (hov || on) Ui.Fill(g, c.R, 8, strip == null ? (hov ? Ui.Line : Ui.Raised) : Color.FromArgb(hov ? 62 : 34, 255, 255, 255));
            if (hov && dragging && c.Set != null) Ui.Stroke(g, c.R, 8, Ui.C(c.Set.Color), 2);
            if (c.Set != null) Ui.Pin(g, c.R.X + Ui.Px(15), c.R.Y + c.R.Height / 2, 5, Ui.C(c.Set.Color));
            float pad = Ui.Px(c.Set != null ? 25 : 10);
            Ui.Text(g, c.Text, new RectangleF(c.R.X + pad, c.R.Y, c.R.Width - pad, c.R.Height), 14, prim ? Ui.Side : c.Set != null || on || hov || strip != null ? Ui.Ink : Ui.Soft, c.Set != null);
            chips.Add(c);
        }
        if (say != null) Ui.Text(g, say, new RectangleF(bar.X, Ui.Px(44), total, Ui.Px(24)), 13, strip == null ? Ui.Soft : Ui.Ink, false, false, StringAlignment.Center);
        g.Restore(held); if (going) { chips.Clear(); bar = rest; }
    }
    void Shut() { if (strip != null) { strip.Dispose(); strip = null; } }
    // One white line: all there is until the pointer reaches it, then the handle that brings the panel down.
    void Line(Graphics g, float y) { float w = Ui.Px(76), h = Ui.Px(4), x = (Width - w) / 2f; for (int k = 3; k > 0; k--) Ui.Fill(g, new RectangleF(x - k, y - k + 1, w + 2 * k, h + 2 * k), 8, Color.FromArgb(26, 0, 0, 0)); Ui.Fill(g, new RectangleF(x, y, w, h), 8, Color.FromArgb(242, 255, 255, 255)); }
    Chip ChipAt(Point p) { return chips.FirstOrDefault(c => c.R.Contains(p)); }
    string HitIcon(Point p) { for (int k = items.Count - 1; k >= 0; k--) { float[] q; if (pos.TryGetValue(items[k].Id, out q) && CellAt(q).Contains(p)) return items[k].Id; } return null; }

    protected override void OnMouseMove(MouseEventArgs e) {
        mouse = e.Location; string h0 = hot, c0 = hotChip;
        if (press != null && !dragging && (!Store.S.Locked || arrange) && (Math.Abs(e.X - down.X) > 5 || Math.Abs(e.Y - down.Y) > 5)) { dragging = true; }
        if (dragging || marquee) {
            if (marquee) { var b = Box(); sel.Clear(); foreach (var kv in pos) if (CellAt(kv.Value).IntersectsWith(b)) sel.Add(kv.Key); }
            var c = ChipAt(e.Location); hotChip = c == null ? null : c.Key; if (dragging) Aim(e.Location); Dirty(); return;
        }
        if (!open && !arrange && bar.Contains(e.Location)) { open = true; Dirty(); }
        var ch1 = bar.Contains(e.Location) ? ChipAt(e.Location) : null; hotChip = ch1 == null ? null : ch1.Key; hot = bar.Contains(e.Location) ? null : HitIcon(e.Location);
        Cursor = hotChip != null ? Cursors.Hand : Cursors.Default;
        if (h0 != hot) { peek.Stop(); var hi = hot == null ? null : items.FirstOrDefault(i => i.Id == hot); if (popup == null) Banner(hi); } Peek();
        if (h0 != hot || c0 != hotChip) Dirty();
    }
    protected override void OnMouseLeave(EventArgs e) { peek.Stop(); if (popup == null) Banner(null); if (dragging) return; if (hot != null || hotChip != null) { hot = null; hotChip = null; Dirty(); } }
    protected override void OnMouseDown(MouseEventArgs e) {
        peek.Stop(); down = mouse = e.Location; narrowed = false; if (bar.Contains(e.Location)) return;
        string id = HitIcon(e.Location); bool ctrl = (ModifierKeys & Keys.Control) != 0;
        if (id == null) { if (!ctrl) sel.Clear(); if (e.Button == MouseButtons.Left) { if (arrange || Store.S.DeskMenu) marquee = true; } Dirty(); return; }
        if (ctrl) { if (!sel.Remove(id)) sel.Add(id); } else if (!sel.Contains(id)) { sel.Clear(); sel.Add(id); } else narrowed = true;
        if (e.Button == MouseButtons.Left && sel.Contains(id)) press = id;
        Dirty();
    }
    protected override void OnMouseUp(MouseEventArgs e) {
        bool was = dragging; mouse = e.Location; var move = was ? Pull() : null; string p = press; press = null; bool ctrl = (ModifierKeys & Keys.Control) != 0;
        if (marquee) { marquee = false; Native.FocusDesktop(); Dirty(); return; }
        if (was) {
            var c = ChipAt(e.Location); var ids = items.Where(i => sel.Contains(i.Id)).Select(i => i.Id).ToList(); var a = Store.Active; dragging = false; hotChip = null; string onto = ready ? over : null; over = null; ready = false; dwell.Stop(); var folds = a == null ? new List<FolderDef>() : a.Folders.Where(x => ids.Contains(x.Id)).ToList();
            if (c != null && c.Set != null) { if (c.Set != a) { foreach (var x in folds) Folders.MoveTo(a, x, c.Set, ctrl); ids.RemoveAll(i => i.StartsWith("folder:")); if (ids.Count > 0) Store.Put(ids, c.Set, ctrl); } }
            else if (onto != null) {
                var into = a.Folders.FirstOrDefault(x => x.Id == onto); foreach (var kv in pos) a.Pos[kv.Key] = kv.Value; a.Sort = "free"; if (into != null) Folders.Group(a, ids, into, null); else { ids.Insert(0, onto); string made = Folders.Group(a, ids, null, pos[onto]).Id; BeginInvoke((Action)(() => OpenFolder(made, true))); }
                sel.Clear();
            }
            else if (!bar.Contains(e.Location) && a != null && !Store.Auto(a)) { Keep(a); Placer.Drop(a, pos, ids, move.Dx, move.Dy, cols, rows, Store.S.Snap, Area); if (!arrange) sel.Clear(); Store.Commit(); }
            Native.FocusDesktop(); Dirty(); return;
        }
        if (e.Button == MouseButtons.Right) {
            ContextMenuStrip m = null; var c = bar.Contains(e.Location) ? ChipAt(e.Location) : null;
            if (c != null) { if (c.Set != null) m = Menus.ForSet(c.Set, this); }
            else if (sel.Count > 0 && HitIcon(e.Location) != null) { var pick = items.Where(i => sel.Contains(i.Id)).ToList(); var fo = pick.FirstOrDefault(i => i.Fold != null); if (fo != null && pick.Count(i => i.Fold == null) == 0) m = Menus.ForFolder(Store.Active, fo.Fold, () => OpenFolder(fo.Id, false), this); else m = Menus.ForIcons(pick.Where(i => i.Fold == null).ToList(), Store.Active, this); }
            else if (Store.S.DeskMenu && !arrange) m = Empty(e.Location);
            if (m != null && c == null && sel.Count > 0 && HitIcon(e.Location) != null) LineMenu(m);
            if (m != null) { menuOpen = true; m.Closed += (s, x) => menuOpen = false; if (Native.Win) Native.SetForegroundWindow(Handle); m.Show(this, e.Location); }
            return;
        }
        if (e.Button != MouseButtons.Left) return;
        if (bar.Contains(e.Location)) { var c = ChipAt(e.Location); if (c != null) Do(c); return; }
        if (p != null && narrowed && !ctrl) { sel.Clear(); sel.Add(p); Dirty(); }
        if (p != null && Store.S.SingleClick && !ctrl && !arrange && Math.Abs(e.X - down.X) < 8 && Math.Abs(e.Y - down.Y) < 8) Open1(p);
    }
    protected override void OnMouseDoubleClick(MouseEventArgs e) {
        if (e.Button == MouseButtons.Left && !arrange && Store.S.DeskMenu && Store.S.DblClear && !bar.Contains(e.Location) && HitIcon(e.Location) == null) { if (Store.Active != null) Store.Show(null); else if (Store.Set(Store.S.Active) != null) Store.Show(Store.S.Active); return; }
        if (Store.S.SingleClick || arrange || e.Button != MouseButtons.Left || bar.Contains(e.Location)) return; string id = HitIcon(e.Location); if (id != null) Open1(id);
    }
    static void FlipAlign() { var S = Store.S; S.Align = S.Snap || !S.Align; S.Snap = false; Store.Commit(); }
    ContextMenuStrip Empty(Point p) {
        var m = Menus.New(); var S = Store.S; var a = Store.Active;
        var show = Menus.Add(m.Items, "Show", null); Menus.Add(show.DropDownItems, "Nothing (clear desktop)", () => Store.Show(null), a == null);
        foreach (var x in S.Sets.Concat(new[] { S.Recent, S.Inbox })) { var t = x; if (Store.InSet(x).Count > 0) Menus.Add(show.DropDownItems, x.Name, () => Store.Show(t.Id), a == x); }
        if (a != null && !Store.Auto(a)) { var by = Menus.Add(m.Items, "Arrange by", null); Menus.Choices(by.DropDownItems, a); Menus.Add(m.Items, "Arrange icons…", () => { arrange = true; undo.Clear(); Dirty(); }); }
        Menus.Add(m.Items, "Align icons as I drag", FlipAlign, S.Align && !S.Snap);
        Menus.Add(m.Items, "Lock icons", () => { S.Locked = !S.Locked; Store.Commit(); }, S.Locked); var un = Menus.Add(m.Items, "Undo last change", Store.Undo); un.Enabled = Store.CanUndo; m.Items.Add(new ToolStripSeparator());
        Menus.Add(m.Items, "Add apps…", () => App.AddApps(a)); Menus.Add(m.Items, "Game completion…", () => App.Tracker(null)); Menus.Add(m.Items, "See all", App.Glance); Menus.Add(m.Items, "Open sorter", App.Sorter); m.Items.Add(new ToolStripSeparator());
        var n = Menus.Add(m.Items, "New", null); if (a != null && !Store.Auto(a)) Menus.Add(n.DropDownItems, "Icon folder", () => { foreach (var kv in pos) a.Pos[kv.Key] = kv.Value; a.Sort = "free"; string id = Folders.Group(a, new string[0], null, CellOf(p)).Id; BeginInvoke((Action)(() => OpenFolder(id, true))); });
        Menus.Add(n.DropDownItems, "Windows folder", () => Make(p, "New folder", null)); Menus.Add(n.DropDownItems, "Text document", () => Make(p, "New text document", ".txt"));
        Menus.Add(m.Items, "Open desktop folder", () => { if (Native.Win) System.Diagnostics.Process.Start("explorer.exe", "\"" + Store.Roots()[0] + "\""); });
        Menus.Add(m.Items, "Refresh", () => { Icons.Forget(k => true); Store.Scan(); Store.Commit(); }); m.Items.Add(new ToolStripSeparator());
        Menus.Add(m.Items, "Display settings", () => WinShell.Settings("display")); Menus.Add(m.Items, "Personalise", () => WinShell.Settings("personalization")); Menus.Add(m.Items, "Curio settings", App.Settings); m.Items.Add(new ToolStripSeparator());
        Menus.Add(m.Items, "More Windows options…", () => { var s = PointToScreen(p); Native.WindowsDesktopMenu(s.X, s.Y); }); return m;
    }
    float[] CellOf(Point p) { var q = new[] { (p.X - left - cw / 2f) / cw, (p.Y - top - ch / 2f) / ch }; var ar = Area; q[0] = Math.Max(ar.Left, Math.Min(ar.Right, q[0])); q[1] = Math.Max(ar.Top, Math.Min(ar.Bottom, q[1])); return q; }
    void PlaceAt(string[] ids, Point p) {
        var a = Store.Active; if (a == null || Store.Auto(a)) { Store.Commit(); return; } if (a.Sort == "free") foreach (var kv in pos) a.Pos[kv.Key] = kv.Value; float step = 0;
        foreach (string id in ids) { if (!a.Items.Contains(id)) a.Items.Add(id); a.Pos[id] = CellOf(new Point(p.X + (int)(step * cw), p.Y)); step += 1; }
        Store.Commit(); if (Store.S.Snap && a.Sort == "free") { Placer.Drop(a, pos, ids.ToList(), 0, 0, cols, rows, true, Area); Store.Commit(); }
    }
    void Make(Point p, string name, string ext) {
        try { string b = System.IO.Path.Combine(Store.Roots()[0], name), f = b + ext; int k = 2; while (System.IO.File.Exists(f) || System.IO.Directory.Exists(f)) f = b + " (" + k++ + ")" + ext; if (ext == null) System.IO.Directory.CreateDirectory(f); else System.IO.File.WriteAllText(f, ""); Store.Scan(); PlaceAt(new[] { f }, p); }
        catch (System.IO.IOException e) { MessageBox.Show("That couldn't be created.\n\n" + e.Message, "Curio"); } catch (UnauthorizedAccessException e) { MessageBox.Show("That couldn't be created.\n\n" + e.Message, "Curio"); }
    }
    protected override void OnDragEnter(DragEventArgs e) { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = (e.AllowedEffect & DragDropEffects.Link) != 0 ? DragDropEffects.Link : DragDropEffects.Copy; }
    protected override void OnDragDrop(DragEventArgs e) { var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f == null) return; var p = PointToClient(new Point(e.X, e.Y)); string h = HitIcon(p); var a = Store.Active; var fo = a == null || h == null ? null : a.Folders.FirstOrDefault(x => x.Id == h); Store.AddFiles(f, fo == null ? null : a); if (fo != null) Folders.Group(a, f, fo, null); else PlaceAt(f, p); }
    // Wheel over the switcher steps through the sets.
    protected override void OnMouseWheel(MouseEventArgs e) {
        if (!bar.Contains(e.Location) || arrange || dragging) return; var l = new List<string> { null }; l.AddRange(Store.S.Sets.Select(s => s.Id)); int k = l.IndexOf(Store.Active == null ? null : Store.Active.Id); Store.Show(l[(Math.Max(0, k) + (e.Delta < 0 ? 1 : l.Count - 1)) % l.Count]);
    }
    void Open1(string id) { press = null; sel.Clear(); Dirty(); if (id.StartsWith("folder:")) { OpenFolder(id, false); return; } Item i; if (Store.Items.TryGetValue(id, out i)) App.Launch(i); }
    void Do(Chip c) {
        var a = Store.Active;
        switch (c.Key) {
            case "!clear": Store.Show(null); break;
            case "!glance": open = false; App.Glance(); break;
            case "!arrange": open = false; arrange = true; undo.Clear(); break;
            case "!sorter": open = false; App.Sorter(); break;
            case "!align": FlipAlign(); break;
            case "!done": arrange = false; sel.Clear(); break;
            case "!name": case "!most": if (a != null) { foreach (var x in new[] { c.Key.Substring(1) }) Bake(a, Store.Order(items, x)); } break;
            case "!undo": if (undo.Count > 0) { var u = undo.Pop(); var t = Store.Set(u.Key); if (t != null) { t.Sort = "free"; t.Pos = u.Value; Store.Commit(); } } break;
            case "!tidy": if (a != null) Bake(a, items.OrderBy(i => pos.ContainsKey(i.Id) ? pos[i.Id][0] * 1000 + pos[i.Id][1] : 1e9).ToList()); break;
            default: Store.Show(c.Key); break;
        }
        Dirty();
    }
    void Keep(SetDef a) { if (arrange) undo.Push(new KeyValuePair<string, Dictionary<string, float[]>>(a.Id, new Dictionary<string, float[]>(pos))); }
    // Places icons once in the given order; they stay free to move afterwards.
    void Bake(SetDef a, List<Item> order) {
        if (Store.Auto(a)) return; Keep(a); a.Sort = "free"; a.Pos.Clear(); int k = 0;
        foreach (var i in order) { if (k >= cols * rows) break; a.Pos[i.Id] = new float[] { k / rows, k % rows }; k++; } Store.Commit();
    }

    void Tick() {
        if (Bounds != Space()) Fit();
        if (open && !dragging) { var p = PointToClient(Cursor.Position); var r = bar; r.Inflate(Ui.Px(14), Ui.Px(14)); if (!r.Contains(p)) { open = false; hotChip = null; Dirty(); } }
        // Clicks on bare wallpaper go to Windows, so let a selection lapse once the pointer has been away for a moment.
        if (!Store.S.DeskMenu && sel.Count > 0 && !arrange && press == null && hot == null && (ModifierKeys & Keys.Control) == 0) { if (++idle > 9) { idle = 0; sel.Clear(); Dirty(); } } else idle = 0;
        if (!Native.Win) return;
        // "Show desktop" (Win+D) lifts the wallpaper above everything, including this layer. Step in front until it ends.
        IntPtr f = Native.GetForegroundWindow(); string c = f == IntPtr.Zero ? "" : Native.ClassOf(f); bool onDesk = c == "Progman" || c == "WorkerW" || f == Handle;
        if (!raised) { if (onDesk && Native.DesktopIsAbove(Handle)) { raised = true; Native.ToTop(Handle); } }
        else if (f != IntPtr.Zero && f != Handle && !onDesk && c != "Shell_TrayWnd") { raised = false; Native.ToBottom(Handle); }
    }
    public void Keys2() {
        if (!Native.Win) return; if (keysOn) for (int i = 0; i <= 11; i++) Native.UnregisterHotKey(Handle, 100 + i);
        TakenKeys.Clear(); keysOn = Store.S.Hotkeys; if (!keysOn) return; const int mod = 1 | 2 | 0x4000;
        if (!Native.RegisterHotKey(Handle, 110, mod, 0x20)) TakenKeys.Add("Ctrl+Alt+Space");
        for (int i = 0; i <= 9; i++) if (!Native.RegisterHotKey(Handle, 100 + i, mod, 0x30 + i)) TakenKeys.Add("Ctrl+Alt+" + i);
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Keys2(); if (Native.Win) { Native.SetProp(Handle, "NonRudeHWND", new IntPtr(1)); Native.ToBottom(Handle); } Dirty(); }
    protected override void WndProc(ref Message m) {
        if (Native.Win) {
            // Windows picked this window by itself (say, after another one closed) rather than through a click: pass it on to the real desktop.
            if (m.Msg == 0x06 && (m.WParam.ToInt64() & 0xFFFF) == 1 && !menuOpen) BeginInvoke((Action)(() => { if (!menuOpen && MouseButtons == MouseButtons.None && Native.GetForegroundWindow() == Handle) Native.FocusDesktop(); }));
            if (m.Msg == 0x46 && !raised) { var w = (Native.WINDOWPOS)m.GetLParam(typeof(Native.WINDOWPOS)); if ((w.flags & Native.NOZORDER) == 0 && w.after != new IntPtr(-2)) { w.after = new IntPtr(1); System.Runtime.InteropServices.Marshal.StructureToPtr(w, m.LParam, false); } }
            if (m.Msg == 0x312) { int k = m.WParam.ToInt32() - 100; App.Key(k); return; }
            if (m.Msg == msgShow && msgShow != 0) { App.Sorter(); return; }
            if (m.Msg == msgTaskbar && msgTaskbar != 0) App.ApplyWindowsIcons();
        }
        base.WndProc(ref m);
    }
}

// Everything at once, one shelf per set, with type-to-find.
class GlanceForm : LayeredForm {
    class Spot { public Item I; public RectangleF R; public SetDef Set; }
    readonly List<Spot> spots = new List<Spot>(); readonly List<KeyValuePair<RectangleF, SetDef>> tags = new List<KeyValuePair<RectangleF, SetDef>>();
    readonly Bitmap glass; string q = ""; Spot hot, pick; float scroll, max; readonly Timer fade = new Timer { Interval = 15 }; bool closing; int ic, cw, ch;
    readonly Action loaded; readonly DateTime born = DateTime.Now;
    Color soft { get { return glass == null ? Ui.Soft : Color.FromArgb(225, Ui.Ink); } }
    public GlanceForm() : base(true) {
        Text = "Curio"; TopMost = true; Bounds = App.Scr.Bounds; glass = Glass.Take(Bounds); KeyPreview = true; loaded = Dirty; Icons.Loaded += loaded;
        if (Native.Win && SystemInformation.UIEffectsEnabled) Opacity255 = 0;
        fade.Tick += (s, e) => { Opacity255 = (byte)Math.Min(255, Opacity255 + 40); Push(); if (Opacity255 == 255) fade.Stop(); };
        Measure();
    }
    protected override void OnShown(EventArgs e) { base.OnShown(e); Redraw(); fade.Start(); if (Native.Win) Native.SetForegroundWindow(Handle); Activate(); }
    protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if ((DateTime.Now - born).TotalMilliseconds > 400) Bye(); }
    void Bye() { if (closing) return; closing = true; fade.Stop(); Icons.Loaded -= loaded; BeginInvoke((Action)(() => { Close(); if (glass != null) glass.Dispose(); })); }
    bool Match(Spot s) { return (q.Length == 0 || s.Set != Store.S.Recent) && Match(s.I); }      // recents repeat games from other shelves, so a search skips them
    bool Match(Item i) { return q.Length == 0 || Store.NameOf(i).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0; }

    float Head { get { return Ui.Px(92); } }
    void Measure() {
        var groups = new List<KeyValuePair<SetDef, List<Item>>>();
        var rec = Store.RecentGames(); if (rec.Count > 0) groups.Add(new KeyValuePair<SetDef, List<Item>>(Store.S.Recent, rec));
        foreach (var s in Store.S.Sets) { var l = Store.InSet(s); if (l.Count > 0) groups.Add(new KeyValuePair<SetDef, List<Item>>(s, l)); }
        var u = Store.Unsorted(); if (u.Count > 0) groups.Add(new KeyValuePair<SetDef, List<Item>>(Store.S.Inbox, Store.InSet(Store.S.Inbox)));
        float x0 = Ui.Px(250), w = Width - x0 - Ui.Px(50);
        foreach (int size in new[] { 60, 52, 46, 40, 34 }) {       // biggest icons that still fit on one screen
            ic = Ui.Px(size); cw = ic + Ui.Px(38); ch = ic + Ui.Px(34); int per = Math.Max(1, (int)(w / cw)); float y = Head; spots.Clear(); tags.Clear();
            foreach (var g in groups) {
                for (int k = 0; k < g.Value.Count; k++) spots.Add(new Spot { I = g.Value[k], Set = g.Key, R = new RectangleF(x0 + (k % per) * cw, y + (k / per) * ch, cw, ch) });
                int lines = (g.Value.Count + per - 1) / per; tags.Add(new KeyValuePair<RectangleF, SetDef>(new RectangleF(Ui.Px(40), y, x0 - Ui.Px(50), lines * ch), g.Key)); y += lines * ch + Ui.Px(14);
            }
            max = Math.Max(0, y - Height + Ui.Px(20)); if (max <= 0) break;
        }
    }
    protected override void Render(Graphics g) {
        if (glass != null) g.DrawImageUnscaled(glass, 0, 0); else using (var b = new SolidBrush(Color.FromArgb(243, Ui.Base))) g.FillRectangle(b, 0, 0, Width, Height);
        g.SetClip(new RectangleF(0, Head - Ui.Px(6), Width, Height));
        foreach (var t in tags) {
            var r = t.Key; r.Y -= scroll; if (r.Bottom < Head || r.Y > Height) continue; Color c = Ui.C(t.Value.Color); int n = spots.Count(s => s.Set == t.Value);
            Ui.Pin(g, r.X + Ui.Px(8), r.Y + Ui.Px(26), 7, c); Ui.Text(g, t.Value.Name, new RectangleF(r.X + Ui.Px(24), r.Y + Ui.Px(4), r.Width - Ui.Px(24), Ui.Px(44)), 20, Ui.Ink, true, false, StringAlignment.Near, StringAlignment.Center, t.Value.Name.Length > 18);
            Ui.Text(g, n == 1 ? "1 icon" : n + " icons", new RectangleF(r.X + Ui.Px(24), r.Y + Ui.Px(46), r.Width, Ui.Px(20)), 13, soft);
            for (float y = r.Y + ch; y <= r.Bottom + 1; y += ch) using (var p = new Pen(Color.FromArgb(y + 2 >= r.Bottom ? 210 : 90, c), Ui.Px(2))) g.DrawLine(p, Ui.Px(250), y - Ui.Px(2), Width - Ui.Px(50), y - Ui.Px(2));
        }
        foreach (var s in spots) {
            var r = s.R; r.Y -= scroll; if (r.Bottom < Head - ch || r.Y > Height) continue; bool m = Match(s), on = s == hot || (s == pick && q.Length > 0);
            if (on && m) Ui.Fill(g, new RectangleF(r.X + 2, r.Y, r.Width - 4, r.Height - Ui.Px(5)), 8, s == pick && q.Length > 0 ? Ui.A(Ui.Butter, 70) : Glass.Veil(glass, Ui.Line));
            Icons.Draw(g, s.I, (int)(r.X + (cw - ic) / 2f), (int)r.Y + Ui.Px(5), ic, m ? 1f : .13f);
            Ui.Text(g, Store.NameOf(s.I), new RectangleF(r.X + 2, r.Y + ic + Ui.Px(7), cw - 4, Ui.Px(19)), 11.5f, m ? Ui.Ink : Color.FromArgb(45, Ui.Ink), false, false, StringAlignment.Center);
        }
        g.ResetClip();
        int hits = q.Length == 0 ? 0 : spots.Count(Match);
        string head = q.Length == 0 ? "Type to find something" : q; float tw = Ui.Width(g, head, 26, true);
        Ui.Text(g, head, new RectangleF(Ui.Px(250), Ui.Px(22), Width - Ui.Px(300), Ui.Px(46)), 26, q.Length == 0 ? soft : Ui.Ink, true);
        if (q.Length > 0) Ui.Text(g, hits == 0 ? "Nothing here has that name. Press Esc to clear." : "Enter opens " + Store.NameOf(pick.I), new RectangleF(Ui.Px(262) + tw, Ui.Px(26), Width - Ui.Px(320) - tw, Ui.Px(44)), 14, soft);
        else if (hot != null) Ui.Text(g, Store.NameOf(hot.I) + (Play.Say(hot.I) == "" ? "" : ". " + Play.Say(hot.I)), new RectangleF(Ui.Px(262) + tw, Ui.Px(26), Width - Ui.Px(320) - tw, Ui.Px(44)), 14, Ui.Ink);
        else if (q.Length == 0 && Play.Week() != "") Ui.Text(g, Play.Week(), new RectangleF(Ui.Px(262) + tw, Ui.Px(26), Width - Ui.Px(320) - tw, Ui.Px(44)), 14, soft);
        if (max > 0) { float vis = Height - Head, th = vis * vis / (vis + max); Ui.Fill(g, new RectangleF(Width - Ui.Px(14), Head + (vis - th) * scroll / max, Ui.Px(6), th), 3, Ui.Line); }
    }
    void Find() { pick = spots.FirstOrDefault(s => Match(s) && Store.NameOf(s.I).StartsWith(q, StringComparison.CurrentCultureIgnoreCase)) ?? spots.FirstOrDefault(Match); See(); Dirty(); }
    void See() { if (pick == null) return; if (pick.R.Y - scroll < Head) scroll = pick.R.Y - Head; if (pick.R.Bottom - scroll > Height) scroll = pick.R.Bottom - Height + Ui.Px(20); scroll = Math.Max(0, Math.Min(max, scroll)); }
    protected override void OnKeyPress(KeyPressEventArgs e) { if (!char.IsControl(e.KeyChar)) { q += e.KeyChar; if (q == " ") q = ""; Find(); } base.OnKeyPress(e); }
    protected override bool ProcessCmdKey(ref Message m, Keys k) {
        if (k == Keys.Escape) { if (q.Length > 0) { q = ""; pick = null; Dirty(); } else Bye(); return true; }
        if (k == Keys.Back) { if (q.Length > 0) { q = q.Substring(0, q.Length - 1); Find(); } return true; }
        if (k == Keys.Enter) { if (q.Length > 0 && pick != null && Match(pick)) Open1(pick); return true; }
        if (q.Length > 0 && (k == Keys.Right || k == Keys.Down || k == Keys.Left || k == Keys.Up || k == Keys.Tab)) {
            var l = spots.Where(Match).ToList(); if (l.Count > 0) { int n = l.IndexOf(pick) + (k == Keys.Left || k == Keys.Up ? -1 : 1); pick = l[(n + l.Count) % l.Count]; See(); Dirty(); } return true;
        }
        return base.ProcessCmdKey(ref m, k);
    }
    Spot At(Point p) { if (p.Y < Head) return null; return spots.FirstOrDefault(s => s.R.Contains(p.X, p.Y + scroll)); }
    protected override void OnMouseMove(MouseEventArgs e) { var h = At(e.Location); if (h != hot) { hot = h; Cursor = h != null ? Cursors.Hand : Cursors.Default; Dirty(); } }
    protected override void OnMouseWheel(MouseEventArgs e) { if (max <= 0) return; scroll = Math.Max(0, Math.Min(max, scroll - e.Delta)); Dirty(); }
    protected override void OnMouseUp(MouseEventArgs e) {
        if (e.Button != MouseButtons.Left) return; var s = At(e.Location); if (s != null) { Open1(s); return; }
        foreach (var t in tags) if (e.Y > Head && t.Key.Contains(e.X, e.Y + scroll)) { Store.Show(t.Value.Id); break; }
        Bye();
    }
    void Open1(Spot s) { if (closing) return; App.Launch(s.I); Bye(); }
}
}
