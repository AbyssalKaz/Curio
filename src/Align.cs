using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Linq;
namespace Curio {
// Loose placement with a light magnet: a moved icon lines up with the ones near it, and keeps the same gap they have.
// Everything is in grid cells, like SetDef.Pos; w and h are the cell size in pixels.
static class Align {
    public class Guide { public bool Row; public float At; public float From, To; public List<float[]> Gaps = new List<float[]>(); }     // Row: At is a height, From/To run across. Otherwise the reverse.
    public class Hit { public float Dx, Dy; public List<Guide> Guides = new List<Guide>(); }
    const float Near = 4.2f, Same = .06f, Wide = 4f;         // how far away an icon still counts as a neighbour, what counts as level, widest gap worth copying

    public static Hit Find(Dictionary<string, float[]> pos, ICollection<string> ids, string lead, float dx, float dy, float w, float h, float pic, float reach, RectangleF area) {
        var mine = ids.Where(pos.ContainsKey).Select(i => pos[i]).ToList(); var res = new Hit { Dx = dx, Dy = dy }; if (mine.Count == 0) return res;
        // The screen edge stops the whole group, exactly as dropping it will.
        Func<float, float, float, float> clamp = (v, lo, hi) => Math.Min(Math.Max(v, lo), hi);
        dx = res.Dx = clamp(dx, area.Left - mine.Min(p => p[0]), area.Right - mine.Max(p => p[0])); dy = res.Dy = clamp(dy, area.Top - mine.Min(p => p[1]), area.Bottom - mine.Max(p => p[1]));
        var rest = pos.Where(k => !ids.Contains(k.Key)).Select(k => k.Value).ToList(); if (rest.Count == 0) return res;
        var first = lead != null && pos.ContainsKey(lead) ? pos[lead] : mine[0]; var from = mine.Count > 40 ? new List<float[]> { first } : mine;
        float? ay = Level(from, rest, dx, dy, 1, w, h, reach), ax = Level(from, rest, dx, dy, 0, h, w, reach);
        // Once level with a row, look along it for an even gap; failing that, the same down a column.
        float? gx = ay == null ? null : Even(mine, rest, ay.Value, dx, 0, w, pic / w, reach); if (gx != null && ax != null && Math.Abs(ax.Value - dx) + .02f < Math.Abs(gx.Value - dx)) gx = null;
        float? gy = ax == null || gx != null && Math.Abs(gx.Value - ax.Value) > .004f ? null : Even(mine, rest, ax.Value, dy, 1, h, pic / h, reach); if (gy != null && ay != null && (gx != null || Math.Abs(ay.Value - dy) <= Math.Abs(gy.Value - dy) + .02f)) gy = null;
        float nx = gx ?? ax ?? dx, ny = gy ?? ay ?? dy;
        if (nx < area.Left - .001f - mine.Min(p => p[0]) || nx > area.Right + .001f - mine.Max(p => p[0])) nx = dx; if (ny < area.Top - .001f - mine.Min(p => p[1]) || ny > area.Bottom + .001f - mine.Max(p => p[1])) ny = dy;
        res.Dx = nx; res.Dy = ny; if (ny != dy || ay != null && ay.Value == ny) Mark(res, mine, rest, 1); if (nx != dx || ax != null && ax.Value == nx) Mark(res, mine, rest, 0); return res;
    }
    // Shift along axis k that makes a moving icon level with a nearby one. Closer neighbours win over slightly better fits far away.
    static float? Level(List<float[]> mine, List<float[]> rest, float dx, float dy, int k, float along, float across, float reach) {
        float best = float.MaxValue; float? r = null; float mv = k == 0 ? dx : dy, ov = k == 0 ? dy : dx;
        foreach (var m in mine) foreach (var o in rest) {
            float off = o[k] - m[k] - mv, d = Math.Abs(off) * across, far = Math.Abs(o[1 - k] - m[1 - k] - ov); if (d > reach || far > Near || far < .3f) continue;
            float s = d + far * reach * .2f; if (s < best) { best = s; r = o[k] - m[k]; }
        }
        return r;
    }
    static List<float> Line(IEnumerable<float[]> all, int level, float at) { return all.Where(p => Math.Abs(p[level] - at) < Same).Select(p => p[1 - level]).OrderBy(v => v).ToList(); }
    // The gap used most between neighbours in existing rows (axis 0) or columns (axis 1); one full cell if there is none yet.
    public static float Usual(List<float[]> rest, int axis, float min) {
        var c = new Dictionary<int, int>();
        foreach (var line in rest.GroupBy(p => (int)Math.Round(p[1 - axis] / Same))) { var v = line.Select(p => p[axis]).OrderBy(x => x).ToList(); for (int i = 1; i < v.Count; i++) { float g = v[i] - v[i - 1]; if (g < min || g > 2.5f) continue; int q = (int)Math.Round(g * 100); int n; c.TryGetValue(q, out n); c[q] = n + 1; } }
        return c.Count == 0 ? 1 : c.OrderByDescending(x => x.Value).ThenBy(x => Math.Abs(x.Key - 100)).First().Key / 100f;
    }
    // axis: the direction the row runs in. shift: the sideways move that makes it level. v: where the pointer has it along the row.
    static float? Even(List<float[]> mine, List<float[]> rest, float shift, float v, int axis, float px, float size, float reach) {
        float min = size + 4 / px, usual = Usual(rest, axis, min), best = reach / px; float? r = null;
        foreach (var m in mine) {
            float me = m[axis] + v; var line = Line(rest, 1 - axis, m[1 - axis] + shift); if (line.Count == 0) continue;
            var own = mine.Where(o => o != m && Math.Abs(o[1 - axis] - m[1 - axis]) < Same).Select(o => o[axis] + v).ToList();
            var lo = line.Where(x => x <= me).ToList(); var hi = line.Where(x => x > me).ToList(); float L = lo.Count > 0 ? lo.Last() : float.NaN, R = hi.Count > 0 ? hi[0] : float.NaN;
            if (own.Any(o => o < me && !(o < L))) L = float.NaN; if (own.Any(o => o > me && !(o > R))) R = float.NaN;       // another moving icon is in between
            var want = new List<float>();
            if (!float.IsNaN(L) && !float.IsNaN(R) && own.Count == 0) want.Add((L + R) / 2);
            if (!float.IsNaN(L)) { if (lo.Count > 1) want.Add(L + L - lo[lo.Count - 2]); want.Add(L + usual); }
            if (!float.IsNaN(R)) { if (hi.Count > 1) want.Add(R + R - hi[1]); want.Add(R - usual); }
            foreach (float t in want) {
                if (!float.IsNaN(L) && (t - L < min || t - L > Wide && float.IsNaN(R)) || !float.IsNaN(R) && (R - t < min || R - t > Wide && float.IsNaN(L))) continue;
                float d = Math.Abs(t - me); if (d < best) { best = d; r = t - m[axis]; }
            }
        }
        return r;
    }
    // What to draw: the line the icons share, plus every neighbouring gap that now matches.
    static void Mark(Hit res, List<float[]> mine, List<float[]> rest, int k) {
        float mv = k == 0 ? res.Dx : res.Dy, ov = k == 0 ? res.Dy : res.Dx;
        foreach (float at in mine.Select(m => (float)Math.Round(m[k] + mv, 3)).Distinct().Take(12).ToList()) {
            var me = mine.Where(m => Math.Abs(m[k] + mv - at) < .004f).Select(m => m[1 - k] + ov).OrderBy(v => v).ToList(); if (me.Count == 0) continue;
            var line = rest.Where(p => Math.Abs(p[k] - at) < .012f && me.Any(v => Math.Abs(p[1 - k] - v) <= Near)).Select(p => p[1 - k]).ToList(); if (line.Count == 0) continue;
            var all = line.Concat(me).OrderBy(v => v).ToList(); var g = new Guide { Row = k == 1, At = at, From = all[0], To = all[all.Count - 1] };
            for (int i = 1; i < all.Count; i++) if (me.Contains(all[i]) || me.Contains(all[i - 1])) { float gap = all[i] - all[i - 1]; if (gap < .3f) continue; for (int j = 1; j < all.Count; j++) if (j != i && Math.Abs(all[j] - all[j - 1] - gap) < .012f) { foreach (int q in new[] { i, j }) if (!g.Gaps.Any(x => x[0] == all[q - 1])) g.Gaps.Add(new[] { all[q - 1], all[q] }); } }
            res.Guides.Add(g);
        }
    }

    // ---- evening out icons that are already placed ----
    // The unbroken run of roughly level icons that this one belongs to.
    public static List<string> Run(Dictionary<string, float[]> pos, string id, int axis) {
        float[] me; if (!pos.TryGetValue(id, out me)) return new List<string>(); var l = pos.Where(p => Math.Abs(p.Value[1 - axis] - me[1 - axis]) <= .3f).OrderBy(p => p.Value[axis]).ToList(); int a = l.FindIndex(p => p.Key == id), b = a;
        while (a > 0 && l[a].Value[axis] - l[a - 1].Value[axis] <= 2.6f) a--; while (b < l.Count - 1 && l[b + 1].Value[axis] - l[b].Value[axis] <= 2.6f) b++; return l.Skip(a).Take(b - a + 1).Select(p => p.Key).ToList();
    }
    // Same height, same gaps, between the first and last icon. Icons that were bunched up get one cell each. False if they can't fit in one line.
    public static bool Straighten(Dictionary<string, float[]> pos, List<string> ids, int axis, float min, RectangleF area) {
        var l = ids.Where(pos.ContainsKey).OrderBy(i => pos[i][axis]).ThenBy(i => pos[i][1 - axis]).ToList(); if (l.Count < 2) return false; float lo = axis == 0 ? area.Left : area.Top, hi = axis == 0 ? area.Right : area.Bottom;
        var level = l.Select(i => pos[i][1 - axis]).OrderBy(v => v).ToList(); float at = level[level.Count / 2], start = pos[l[0]][axis], gap = (pos[l[l.Count - 1]][axis] - start) / (l.Count - 1);
        if (gap < min) gap = 1; float room = (hi - lo) / (l.Count - 1); if (gap > room) gap = room; if (gap < min) return false; start = Math.Max(lo, Math.Min(start, hi - gap * (l.Count - 1)));
        for (int i = 0; i < l.Count; i++) { var p = new float[2]; p[axis] = start + gap * i; p[1 - axis] = at; pos[l[i]] = p; } return true;
    }
    // Full rows of one cell each, in reading order, starting where the group's top left corner is.
    public static void Block(Dictionary<string, float[]> pos, List<string> ids, int cols, int rows, RectangleF area) {
        var l = ids.Where(pos.ContainsKey).OrderBy(i => Math.Round(pos[i][1])).ThenBy(i => pos[i][0]).ToList(); int n = l.Count; if (n == 0) return; int wide = Math.Min(Math.Max(1, cols), (int)Math.Ceiling(Math.Sqrt(n * 1.6))); while ((n + wide - 1) / wide > rows && wide < cols) wide++;
        int tall = (n + wide - 1) / wide; float x = Math.Max(area.Left, Math.Min(l.Min(i => pos[i][0]), area.Right - (wide - 1))), y = Math.Max(area.Top, Math.Min(l.Min(i => pos[i][1]), area.Bottom - (tall - 1)));
        for (int i = 0; i < n; i++) pos[l[i]] = new[] { x + i % wide, y + i / wide };
    }

    public static void Draw(Graphics g, Hit h, Func<float[], RectangleF> pic) {
        using (var shade = new Pen(Color.FromArgb(80, 0, 0, 0), Ui.Px(4))) using (var ln = new Pen(Color.FromArgb(230, Ui.Butter), Ui.Px(2))) foreach (var q in h.Guides) {
            Func<float, RectangleF> at = v => pic(q.Row ? new[] { v, q.At } : new[] { q.At, v }); var a = at(q.From); var b = at(q.To); float mid = q.Row ? a.Y + a.Height / 2 : a.X + a.Width / 2, o = Ui.Px(16);
            Action<float, float> run = (s, e) => { if (q.Row) { g.DrawLine(shade, s, mid, e, mid); g.DrawLine(ln, s, mid, e, mid); } else { g.DrawLine(shade, mid, s, mid, e); g.DrawLine(ln, mid, s, mid, e); } };
            if (q.Row) run(a.X - o, b.Right + o); else run(a.Y - o, b.Bottom + o);
            foreach (var gap in q.Gaps) {       // a bar with end stops in each matching gap
                var s = at(gap[0]); var e = at(gap[1]); float s0 = (q.Row ? s.Right : s.Bottom) + Ui.Px(3), e0 = (q.Row ? e.X : e.Y) - Ui.Px(3), t = Ui.Px(6); if (e0 - s0 < Ui.Px(4)) continue;
                using (var dark = new Pen(Color.FromArgb(120, 0, 0, 0), Ui.Px(5))) using (var p = new Pen(Ui.Butter, Ui.Px(3))) foreach (var pen in new[] { dark, p }) { if (q.Row) { g.DrawLine(pen, s0, mid, e0, mid); g.DrawLine(pen, s0, mid - t, s0, mid + t); g.DrawLine(pen, e0, mid - t, e0, mid + t); } else { g.DrawLine(pen, mid, s0, mid, e0); g.DrawLine(pen, mid - t, s0, mid + t, s0); g.DrawLine(pen, mid - t, e0, mid + t, e0); } }
            }
        }
    }
}
}
