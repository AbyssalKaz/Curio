using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

namespace Curio {
class Canvas : Control {
    public Canvas() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.Selectable | ControlStyles.ResizeRedraw, true); TabStop = true; }
    protected override bool IsInputKey(Keys k) { return true; }
}
class SorterForm : Form {
    class Row { public RectangleF R; public string View; public SetDef Set; }
    class Spot { public Item I; public RectangleF R; }
    class Act { public RectangleF R; public Action Do; public string Text; public bool Primary; public Color? Dot; }
    readonly Canvas c = new Canvas { Dock = DockStyle.Fill }; readonly TextBox find = new TextBox(); readonly Timer wait = new Timer { Interval = 120 };
    string view = "all", sort = "name"; List<Item> items = new List<Item>(); readonly List<Row> rows = new List<Row>(); readonly List<Spot> spots = new List<Spot>(); readonly List<Act> acts = new List<Act>();
    readonly HashSet<string> sel = new HashSet<string>(); string hot, anchor; Row hotRow, rowPress; Act hotAct; Point down, mouse; string press; bool dragging, rowDrag, marquee, narrowed; float scroll, max, sideScroll, sideMax; HashSet<string> before;
    string done; DateTime doneAt; readonly Action changed, loaded;
    int SideW { get { return Ui.Px(230); } } int TopH { get { return Ui.Px(66); } } int BotH { get { return Ui.Px(sel.Count > 0 ? 62 : 34); } }

    public SorterForm() {
        Text = "Curio sorter"; Icon = App.Ico; BackColor = Ui.Base; ClientSize = new Size(Math.Min(Ui.Px(1120), Screen.PrimaryScreen.WorkingArea.Width - 60), Math.Min(Ui.Px(740), Screen.PrimaryScreen.WorkingArea.Height - 80)); MinimumSize = new Size(Ui.Px(700), Ui.Px(440)); StartPosition = FormStartPosition.CenterScreen; AutoScaleMode = AutoScaleMode.None; AllowDrop = true;
        find.BorderStyle = BorderStyle.None; find.BackColor = Ui.Side; find.ForeColor = Ui.Ink; find.Font = Ui.F("", 15, false, false); find.AccessibleName = "Find an icon";
        Controls.Add(find); Controls.Add(c); find.BringToFront();
        find.TextChanged += (s, e) => { scroll = 0; Reload(); }; find.KeyDown += (s, e) => { if (e.KeyCode == Keys.Escape) { find.Text = ""; c.Focus(); e.SuppressKeyPress = true; } if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Enter) { c.Focus(); if (items.Count > 0) One(items[0].Id); e.SuppressKeyPress = true; } };
        c.Paint += (s, e) => Draw(e.Graphics); c.MouseDown += MDown; c.MouseMove += MMove; c.MouseUp += MUp; c.MouseWheel += (s, e) => { if (mouse.X < SideW) sideScroll = Math.Max(0, Math.Min(sideMax, sideScroll - e.Delta)); else scroll = Math.Max(0, Math.Min(max, scroll - e.Delta)); c.Invalidate(); };
        c.MouseDoubleClick += (s, e) => { var h = Hit(e.Location); if (h != null) App.Launch(h.I); else { var r = RowAt(e.Location); if (r != null && r.Set != null) Store.Show(r.Set.Id); } };
        c.KeyDown += Keyed; c.Resize += (s, e) => Place();
        DragEnter += (s, e) => { if (e.Data.GetDataPresent(DataFormats.FileDrop)) e.Effect = DragDropEffects.Link; };
        DragDrop += (s, e) => { var f = e.Data.GetData(DataFormats.FileDrop) as string[]; if (f == null) return; var r = RowAt(c.PointToClient(new Point(e.X, e.Y))); Store.AddFiles(f, r != null && r.Set != null ? r.Set : Current); Say(f.Length == 1 ? "Added 1 icon" : "Added " + f.Length + " icons"); };
        changed = Reload; loaded = c.Invalidate; Store.Changed += changed; Play.Changed += changed; Trophy.Changed += changed; Icons.Loaded += loaded; wait.Tick += (s, e) => { if (done != null && (DateTime.Now - doneAt).TotalSeconds > 5) { done = null; wait.Stop(); c.Invalidate(); } };
        if (Store.Unsorted().Count > 0) view = "unsorted"; Place(); Reload(); Shown += (s, e) => c.Focus();
    }
    protected override void OnHandleCreated(EventArgs e) { base.OnHandleCreated(e); Dialog.DarkTitle(this); }
    protected override void OnFormClosed(FormClosedEventArgs e) { Store.Changed -= changed; Play.Changed -= changed; Trophy.Changed -= changed; Icons.Loaded -= loaded; wait.Dispose(); base.OnFormClosed(e); }
    SetDef Current { get { return Store.Set(view); } }
    void Place() { find.SetBounds(c.Width - Ui.Px(20 + 206), Ui.Px(24), Ui.Px(190), Ui.Px(22)); Flow(); c.Invalidate(); }
    void Say(string s) { done = s; doneAt = DateTime.Now; wait.Start(); c.Invalidate(); }
    void Reload() {
        if (view != "all" && view != "unsorted" && view != "hidden" && Current == null) view = "all";
        if (view == "hidden" && Store.S.Hidden.Count == 0) view = "all";
        IEnumerable<Item> l = view == "all" ? Store.Visible() : view == "unsorted" ? Store.Unsorted() : view == "hidden" ? Store.S.Hidden.Where(Store.Items.ContainsKey).Select(i => Store.Items[i]) : Store.InSet(Current);
        string q = find.Text.Trim(); if (q != "") l = l.Where(i => Store.NameOf(i).IndexOf(q, StringComparison.CurrentCultureIgnoreCase) >= 0);
        items = view == "recent" ? l.ToList() : Store.Order(l.ToList(), sort); var ids = new HashSet<string>(items.Select(i => i.Id)); sel.RemoveWhere(i => !ids.Contains(i)); Flow(); c.Invalidate();
    }
    void Flow() {
        spots.Clear(); int cw = Ui.Px(106), ch = Ui.Px(112), x0 = SideW + Ui.Px(16), w = c.Width - x0 - Ui.Px(18), per = Math.Max(1, w / cw); cw = w / per;
        for (int k = 0; k < items.Count; k++) spots.Add(new Spot { I = items[k], R = new RectangleF(x0 + (k % per) * cw, TopH + (k / per) * ch, cw, ch) });
        max = Math.Max(0, ((items.Count + per - 1) / per) * ch - (c.Height - TopH - Ui.Px(62))); scroll = Math.Max(0, Math.Min(max, scroll));
    }
    string Title { get { return view == "all" ? "All icons" : view == "hidden" ? "Hidden" : Current.Name; } }

    void Draw(Graphics g) {
        Ui.Setup(g); g.Clear(Ui.Base); rows.Clear(); acts.Clear();
        // icons
        g.SetClip(new RectangleF(SideW, TopH, c.Width - SideW, c.Height - TopH - BotH));
        foreach (var s in spots) {
            var r = s.R; r.Y -= scroll; if (r.Bottom < TopH || r.Y > c.Height) continue; bool on = sel.Contains(s.I.Id);
            var box = new RectangleF(r.X + Ui.Px(3), r.Y + Ui.Px(2), r.Width - Ui.Px(6), r.Height - Ui.Px(6));
            if (on) { Ui.Fill(g, box, 9, Ui.Line); Ui.Stroke(g, box, 9, Ui.Butter, 1.5f); } else if (hot == s.I.Id) Ui.Fill(g, box, 9, Ui.Raised);
            int ic = Ui.Px(48); Icons.Draw(g, s.I, (int)(r.X + (r.Width - ic) / 2), (int)r.Y + Ui.Px(10), ic, dragging && on ? .4f : 1f); if (!dragging) Trophy.Badge(g, s.I, new RectangleF(r.X + (r.Width - ic) / 2, r.Y + Ui.Px(10), ic, ic), hot == s.I.Id);
            Ui.Text(g, Store.NameOf(s.I), new RectangleF(box.X + 2, r.Y + Ui.Px(62), box.Width - 4, Ui.Px(34)), 12, Ui.Ink, false, false, StringAlignment.Center, StringAlignment.Near, true);
            var inn = Store.SetsOf(s.I.Id); if (view != "all" && inn.Count < 2) continue; float dx = box.Right - Ui.Px(10);
            foreach (var t in inn) { Ui.Pin(g, dx, box.Y + Ui.Px(11), 4.5f, Ui.C(t.Color)); dx -= Ui.Px(12); }
        }
        if (items.Count == 0) {
            string a = find.Text != "" ? "No icon here matches “" + find.Text.Trim() + "”" : view == "unsorted" ? "Everything is sorted" : "This set is empty";
            string b = find.Text != "" ? "Try All icons, or clear the search with Esc." : view == "unsorted" ? "New shortcuts on your desktop will show up here first." : "Drag icons onto its name on the left, or drop files here from any folder.";
            Ui.Text(g, a, new RectangleF(SideW, c.Height / 2 - Ui.Px(40), c.Width - SideW, Ui.Px(34)), 22, Ui.Ink, true, false, StringAlignment.Center); Ui.Text(g, b, new RectangleF(SideW, c.Height / 2, c.Width - SideW, Ui.Px(26)), 14, Ui.Soft, false, false, StringAlignment.Center);
        }
        if (marquee) { var r = Box(); Ui.Fill(g, r, 3, Color.FromArgb(40, Ui.Butter)); Ui.Stroke(g, r, 3, Ui.Butter, 1); }
        g.ResetClip();
        if (max > 0) { float vis = c.Height - TopH - BotH, th = Math.Max(Ui.Px(30), vis * vis / (vis + max)); Ui.Fill(g, new RectangleF(c.Width - Ui.Px(10), TopH + (vis - th) * scroll / max, Ui.Px(5), th), 2.5f, Ui.Line); }
        // top
        Ui.Text(g, Title, new RectangleF(SideW + Ui.Px(18), Ui.Px(12), c.Width - SideW - Ui.Px(590), Ui.Px(46)), 24, Ui.Ink, true);
        Ui.Fill(g, new RectangleF(find.Left - Ui.Px(10), Ui.Px(17), find.Width + Ui.Px(16), Ui.Px(34)), 8, Ui.Side); if (find.Text == "" && !find.Focused) find.Invalidate();
        Ui.Text(g, "Find", new RectangleF(find.Left - Ui.Px(52), Ui.Px(17), Ui.Px(42), Ui.Px(34)), 14, Ui.Soft);
        string sn = sort == "name" ? "Name" : sort == "type" ? "Type" : sort == "most" ? "Most played" : "Newest"; float bx = find.Left - Ui.Px(64);
        bx = Button(g, "Sorted by " + sn.ToLower(), bx, Ui.Px(17), SortMenu, false, null);
        if (Current != null && items.Count + (find.Text == "" ? 0 : 1) > 0) { bool live = !Store.S.Clear && Store.S.Active == view; bx = Button(g, live ? "Showing on desktop" : "Show on desktop", bx, Ui.Px(17), () => Store.Show(live ? null : view), false, null); }
        if ((view == "all" || view == "unsorted") && Games.Available && Store.S.HubGames) Button(g, finding ? "Looking for games…" : "Find new games", bx, Ui.Px(17), FindGames, false, null);
        // bottom
        float by = c.Height - BotH; using (var b = new SolidBrush(Ui.Side)) g.FillRectangle(b, SideW, by, c.Width - SideW, BotH);
        if (sel.Count > 0) {
            float x = SideW + Ui.Px(18); string n = sel.Count == 1 ? "Move to" : "Move " + sel.Count + " to"; Ui.Text(g, n, new RectangleF(x, by, Ui.Px(120), BotH), 14, Ui.Soft); x += Ui.Width(g, n, 14) + Ui.Px(8); int k = 1;
            foreach (var s in Store.S.Sets) {
                var t = s; string txt = (k <= 9 ? k + "  " : "") + s.Name; k++; float w = Ui.Width(g, txt, 14) + Ui.Px(36); if (x + w > c.Width - Ui.Px(90)) break;
                Chip(g, txt, new RectangleF(x, by + Ui.Px(14), w, Ui.Px(34)), () => MoveSel(t, false), Ui.C(s.Color)); x += w + Ui.Px(6);
            }
            float mw = Ui.Width(g, "More", 14) + Ui.Px(24); Chip(g, "More", new RectangleF(c.Width - mw - Ui.Px(14), by + Ui.Px(14), mw, Ui.Px(34)), () => Menus.ForIcons(Sel(), Current, this).Show(c, mouse), null);
        } else { var hi = hot == null ? null : items.FirstOrDefault(i => i.Id == hot); string info = hi == null ? "" : Play.Say(hi), comp = hi == null ? "" : Trophy.Say(hi); if (comp != "") info = info == "" ? comp : info + ". " + comp; Ui.Text(g, done ?? (info != "" ? Store.NameOf(hi) + ". " + info : null) ?? "Select icons, then press a set's number or drag them onto it. Hold Ctrl while dropping to keep them in both.", new RectangleF(SideW + Ui.Px(18), by, c.Width - SideW - Ui.Px(30), BotH), 13, done != null ? Ui.Butter : info != "" ? Ui.Ink : Ui.Soft); }
        Sidebar(g);
        if (dragging) {
            var l = Sel(); int ic = Ui.Px(44); for (int k = Math.Min(3, l.Count) - 1; k >= 0; k--) Icons.Draw(g, l[k], mouse.X - ic / 2 + k * Ui.Px(7), mouse.Y - ic / 2 + k * Ui.Px(5), ic);
            if (l.Count > 1) { string n = l.Count.ToString(); float w = Ui.Width(g, n, 13, false, true) + Ui.Px(12); var r = new RectangleF(mouse.X + ic / 2, mouse.Y - ic / 2 - Ui.Px(8), w, Ui.Px(22)); Ui.Fill(g, r, 11, Ui.Butter); Ui.Text(g, n, r, 13, Ui.Side, false, true, StringAlignment.Center); }
        }
    }
    public void Restyle() { BackColor = Ui.Base; find.BackColor = Ui.Side; find.ForeColor = Ui.Ink; c.Invalidate(); }
    float Button(Graphics g, string t, float right, float y, Action a, bool prim, Color? dot) { float w = Ui.Width(g, t, 14) + Ui.Px(26); Chip(g, t, new RectangleF(right - w, y, w, Ui.Px(34)), a, dot, prim); return right - w - Ui.Px(8); }
    void Chip(Graphics g, string t, RectangleF r, Action a, Color? dot, bool prim = false) {
        bool h = hotAct != null && hotAct.Text == t && r.Contains(mouse); Ui.Fill(g, r, 8, prim ? Ui.Butter : h ? Ui.Line : Ui.Raised); float p = dot.HasValue ? Ui.Px(22) : 0; if (dot.HasValue) Ui.Pin(g, r.X + Ui.Px(14), r.Y + r.Height / 2, 5, dot.Value);
        Ui.Text(g, t, new RectangleF(r.X + p, r.Y, r.Width - p, r.Height), 14, prim ? Ui.Side : Ui.Ink, false, false, dot.HasValue ? StringAlignment.Near : StringAlignment.Center); acts.Add(new Act { R = r, Do = a, Text = t });
    }
    void Sidebar(Graphics g) {
        using (var b = new SolidBrush(Ui.Side)) g.FillRectangle(b, 0, 0, SideW, c.Height); int foot = Ui.Px(140); g.SetClip(new RectangleF(0, 0, SideW, c.Height - foot)); float y = Ui.Px(14) - sideScroll;
        y = SideRow(g, y, "all", "All icons", Store.Visible().Count, null, 0); y = SideRow(g, y, "unsorted", "Unsorted", Store.Unsorted().Count, Store.S.Inbox, 0); if (Store.S.Hidden.Count > 0) y = SideRow(g, y, "hidden", "Hidden", Store.S.Hidden.Count(Store.Items.ContainsKey), null, 0);
        if (Store.RecentGames().Count > 0) y = SideRow(g, y, "recent", Store.S.Recent.Name, Store.RecentGames().Count, Store.S.Recent, 0);
        y += Ui.Px(14); int k = 1; foreach (var s in Store.S.Sets) { y = SideRow(g, y, s.Id, s.Name, Store.InSet(s).Count, s, k); k++; }
        sideMax = Math.Max(0, y + sideScroll - (c.Height - foot)); g.ResetClip();
        Chip(g, "Add apps", new RectangleF(Ui.Px(12), c.Height - Ui.Px(128), SideW - Ui.Px(24), Ui.Px(34)), () => App.AddApps(Current), null);
        Chip(g, "New set", new RectangleF(Ui.Px(12), c.Height - Ui.Px(88), SideW - Ui.Px(24), Ui.Px(34)), NewSet, null);
        Chip(g, "Settings", new RectangleF(Ui.Px(12), c.Height - Ui.Px(48), SideW - Ui.Px(24), Ui.Px(34)), () => App.Settings(), null);
    }
    float SideRow(Graphics g, float y, string id, string name, int n, SetDef s, int num) {
        var r = new RectangleF(Ui.Px(8), y, SideW - Ui.Px(16), Ui.Px(38)); var row = new Row { R = r, View = id, Set = s }; rows.Add(row); bool h = hotRow != null && hotRow.View == id, target = dragging && h && s != null && s != Store.S.Recent;
        if (id == view || target) Ui.Fill(g, r, 8, target ? Ui.Line : Ui.Raised); else if (h) Ui.Fill(g, r, 8, Ui.A(Ui.Raised, 130)); if (target) Ui.Stroke(g, r, 8, Ui.C(s.Color), 2);
        if (rowDrag && rowPress != null && h && s != null && id != rowPress.View && !Store.Auto(s)) using (var p = new Pen(Ui.Butter, Ui.Px(2))) { float ly = num - 1 > Store.S.Sets.IndexOf(rowPress.Set) ? r.Bottom : r.Y; g.DrawLine(p, r.X, ly, r.Right, ly); }
        if (s != null) Ui.Pin(g, r.X + Ui.Px(16), y + r.Height / 2, 6, Ui.C(s.Color)); bool live = !Store.S.Clear && s != null && Store.S.Active == s.Id;
        Ui.Text(g, name, new RectangleF(r.X + Ui.Px(s != null ? 28 : 10), y, r.Width - Ui.Px(s != null ? 70 : 52), r.Height), 15, Ui.Ink, true);
        Ui.Text(g, n.ToString(), new RectangleF(r.Right - Ui.Px(48), y, Ui.Px(42), r.Height), 13, live ? Ui.Butter : Ui.Soft, false, live, StringAlignment.Far); return y + Ui.Px(40);
    }

    bool finding;
    void FindGames() {
        if (finding) return; finding = true; c.Invalidate();
        Games.Find(n => { finding = false; if (!IsDisposed) Say(n < 0 ? "Game Hub's scan didn't finish. Try again, or run it from Game Hub." : n == 0 ? "No new games found" : n == 1 ? "Found 1 new game" : "Found " + n + " new games"); });
    }
    void NewSet() { string n = Ask.Text(this, "New set", "Name this set.", ""); if (string.IsNullOrEmpty(n)) return; var s = Store.NewSet(n); if (sel.Count > 0) MoveSel(s, false); else { view = s.Id; Store.Commit(); } }
    void SortMenu() { var m = Menus.New(); foreach (var o in new[] { new[] { "name", "Name" }, new[] { "type", "Type" }, new[] { "most", "Most played" }, new[] { "new", "Newest" } }) { string k = o[0]; Menus.Add(m.Items, o[1], () => { sort = k; Reload(); }, sort == k); } m.Show(c, mouse); }
    List<Item> Sel() { return items.Where(i => sel.Contains(i.Id)).ToList(); }
    void One(string id) { sel.Clear(); sel.Add(id); anchor = id; var s = spots.FirstOrDefault(x => x.I.Id == id); if (s != null) { float vis = c.Height - TopH - Ui.Px(62); if (s.R.Y - TopH < scroll) scroll = s.R.Y - TopH; if (s.R.Bottom - TopH > scroll + vis) scroll = s.R.Bottom - TopH - vis; } c.Invalidate(); }
    void MoveSel(SetDef to, bool add) {
        var ids = Sel().Select(i => i.Id).ToList(); if (ids.Count == 0) return; int at = items.FindIndex(i => i.Id == ids[0]); string nm = ids.Count == 1 ? Store.NameOf(Store.Items[ids[0]]) : ids.Count + " icons";
        Store.Put(ids, to, add); Say((add ? "Added " : "Moved ") + nm + " to " + to.Name);
        // When icons leave this view, land on the next one so a pile can be sorted with number keys alone.
        if (!items.Any(i => ids.Contains(i.Id)) && items.Count > 0) One(items[Math.Min(at, items.Count - 1)].Id);
    }
    Spot Hit(Point p) { if (p.X < SideW || p.Y < TopH || p.Y > c.Height - BotH) return null; return spots.FirstOrDefault(s => s.R.Contains(p.X, p.Y + scroll)); }
    Row RowAt(Point p) { if (p.X >= SideW || p.Y > c.Height - Ui.Px(140)) return null; return rows.FirstOrDefault(r => r.R.Contains(p)); }
    Rectangle Box() { return Rectangle.FromLTRB(Math.Min(down.X, mouse.X), Math.Min(down.Y, mouse.Y), Math.Max(down.X, mouse.X), Math.Max(down.Y, mouse.Y)); }

    void MDown(object o, MouseEventArgs e) {
        c.Focus(); down = mouse = e.Location; press = null; rowPress = null; narrowed = false; if (acts.Any(a => a.R.Contains(e.Location))) return;
        var r = RowAt(e.Location); if (r != null) { if (e.Button == MouseButtons.Left) rowPress = r; return; } if (e.X < SideW || e.Y < TopH || e.Y > c.Height - BotH) return;
        var h = Hit(e.Location); bool ctrl = (ModifierKeys & Keys.Control) != 0, shift = (ModifierKeys & Keys.Shift) != 0;
        if (h == null) { if (!ctrl) sel.Clear(); if (e.Button == MouseButtons.Left) { marquee = true; before = new HashSet<string>(sel); } c.Invalidate(); return; }
        string id = h.I.Id;
        if (shift && anchor != null) { int a = items.FindIndex(i => i.Id == anchor), b = items.FindIndex(i => i.Id == id); if (a >= 0) { if (!ctrl) sel.Clear(); for (int k = Math.Min(a, b); k <= Math.Max(a, b); k++) sel.Add(items[k].Id); } }
        else if (ctrl) { if (!sel.Remove(id)) sel.Add(id); anchor = id; } else if (!sel.Contains(id)) { sel.Clear(); sel.Add(id); anchor = id; } else narrowed = true;
        if (e.Button == MouseButtons.Left && sel.Contains(id)) press = id; c.Invalidate();
    }
    void MMove(object o, MouseEventArgs e) {
        mouse = e.Location; bool far = Math.Abs(e.X - down.X) > 5 || Math.Abs(e.Y - down.Y) > 5; if (press != null && far) dragging = true; if (rowPress != null && far && rowPress.Set != null && !Store.Auto(rowPress.Set)) rowDrag = true;
        if (marquee) { var b = Box(); b.Offset(0, (int)scroll); sel.Clear(); sel.UnionWith(before); foreach (var s in spots) if (s.R.IntersectsWith(b)) sel.Add(s.I.Id); c.Invalidate(); return; }
        var h = Hit(e.Location); string h1 = h == null ? null : h.I.Id; var r = RowAt(e.Location); var a = acts.FirstOrDefault(x => x.R.Contains(e.Location));
        bool ch = dragging || rowDrag || h1 != hot || (r == null ? null : r.View) != (hotRow == null ? null : hotRow.View) || (a == null ? null : a.Text) != (hotAct == null ? null : hotAct.Text); hot = h1; hotRow = r; hotAct = a; c.Cursor = a != null || r != null ? Cursors.Hand : Cursors.Default; if (ch) c.Invalidate();
    }
    void MUp(object o, MouseEventArgs e) {
        bool ctrl = (ModifierKeys & Keys.Control) != 0; string p = press; press = null; var rp = rowPress; rowPress = null;
        if (marquee) { marquee = false; c.Invalidate(); return; }
        if (dragging) { dragging = false; var t = RowAt(e.Location); if (t != null && t.Set != null && t.Set != Store.S.Recent && t.View != view) MoveSel(t.Set, ctrl && t.Set != Store.S.Inbox); c.Invalidate(); return; }
        if (rowDrag) { rowDrag = false; var t = RowAt(e.Location); if (t != null && t.Set != null && !Store.Auto(t.Set) && t.Set != rp.Set) { int to = Store.S.Sets.IndexOf(t.Set); Store.S.Sets.Remove(rp.Set); Store.S.Sets.Insert(to, rp.Set); Store.Commit(); } c.Invalidate(); return; }
        if (e.Button == MouseButtons.Right) {
            var r = RowAt(e.Location); if (r != null) { if (r.Set != null) Menus.ForSet(r.Set, this).Show(c, e.Location); return; } if (Hit(e.Location) != null && sel.Count > 0) Menus.ForIcons(Sel(), Current, this).Show(c, e.Location); return;
        }
        if (e.Button != MouseButtons.Left) return; var a = acts.FirstOrDefault(x => x.R.Contains(e.Location) && x.R.Contains(down)); if (a != null) { a.Do(); return; }
        if (rp != null) { view = rp.View; sel.Clear(); scroll = 0; Reload(); return; } if (p != null && narrowed && !ctrl) One(p);
    }
    void Keyed(object o, KeyEventArgs e) {
        int n = e.KeyCode >= Keys.D1 && e.KeyCode <= Keys.D9 ? e.KeyCode - Keys.D1 : e.KeyCode >= Keys.NumPad1 && e.KeyCode <= Keys.NumPad9 ? e.KeyCode - Keys.NumPad1 : -1;
        if (n >= 0 && !e.Alt) { if (n < Store.S.Sets.Count) MoveSel(Store.S.Sets[n], e.Control); e.Handled = true; return; }
        if (e.Control && e.KeyCode == Keys.Z) { if (Store.CanUndo) { Store.Undo(); Say("Undid the last change"); } } else if (e.Control && e.KeyCode == Keys.A) { foreach (var i in items) sel.Add(i.Id); c.Invalidate(); } else if (e.Control && e.KeyCode == Keys.F) find.Focus(); else if (e.KeyCode == Keys.Escape) { sel.Clear(); c.Invalidate(); }
        else if (e.KeyCode == Keys.Delete && sel.Count > 0 && Current != null && !Store.Auto(Current)) { var s = Current; int k = sel.Count; Store.TakeOut(sel, s); Say("Removed " + (k == 1 ? "1 icon" : k + " icons") + " from " + s.Name); }
        else if (e.KeyCode == Keys.Enter && sel.Count == 1) App.Launch(Sel()[0]);
        else if ((e.KeyCode == Keys.Left || e.KeyCode == Keys.Right || e.KeyCode == Keys.Up || e.KeyCode == Keys.Down) && items.Count > 0) {
            int per = Math.Max(1, spots.Count(s => s.R.Y == spots[0].R.Y)), at = items.FindIndex(i => sel.Contains(i.Id)); int to = at < 0 ? 0 : at + (e.KeyCode == Keys.Left ? -1 : e.KeyCode == Keys.Right ? 1 : e.KeyCode == Keys.Up ? -per : per); One(items[Math.Max(0, Math.Min(items.Count - 1, to))].Id);
        }
    }
}
}
