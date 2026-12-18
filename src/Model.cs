using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Web.Script.Serialization;

namespace Curio {
public class SetDef {
    public string Id = Guid.NewGuid().ToString("N").Substring(0, 8);
    public string Name = "", Color = "#f3c65b";
    public string Sort = "free";              // free | name | most | recent
    public List<string> Items = new List<string>();
    public List<FolderDef> Folders = new List<FolderDef>();
    public Dictionary<string, float[]> Pos = new Dictionary<string, float[]>();
}
public class Use { public int N; public long Last; }
public class State {
    public int V = 1;
    public bool Onboarded, WeHidIcons;
    public bool Clear = true;
    public string Active = "";
    public List<SetDef> Sets = new List<SetDef>();
    public SetDef Inbox = new SetDef { Id = "unsorted", Name = "Unsorted", Color = "#9fb2bd", Sort = "name" };
    public List<string> Hidden = new List<string>(), Extras = new List<string>();
    public Dictionary<string, string> Names = new Dictionary<string, string>();
    public Dictionary<string, Use> Uses = new Dictionary<string, Use>();
    public bool HideWindowsIcons = true, Labels = true, Snap = true, Align = true, SingleClick = false, Hotkeys = true, Handle = true;
    public int IconSize = 52;
    public bool Glass = true, Locked = false, DblClear = true, Grow = true, HoverFolders = true, Banner = true, OnlineArt = true; public int BannerStrength = 75; public int GlassTint = 30; public string Theme = "Petrol", Accent = "#f3c65b", Monitor = "";
    public Dictionary<string, string> Pics = new Dictionary<string, string>();
    public Dictionary<string, Track> Tracks = new Dictionary<string, Track>(); public int Badges = 0, BarStyle = 1, BarTint = 0, BarBack = 20; public bool OnlineGoals = true;      // Badges: 0 marks, % under the pointer; 1 both always; 2 off
    public bool BannerLogo = true; public Dictionary<string, string> Logos = new Dictionary<string, string>(), Heroes = new Dictionary<string, string>();
    public bool DeskMenu = true, TrackPlay = true, ShowRecent = true;
    public SetDef Recent = new SetDef { Id = "recent", Name = "Recently played", Color = "#8fd3d1", Sort = "recent" };
    public bool HubGames = true; public string GamesTo = "";             // set that receives newly found games, if any
    public List<string> KnownGames = new List<string>();
    public Dictionary<string, string> Twins = new Dictionary<string, string>(); // game id -> desktop shortcut for the same game
}
public class Item {
    public string Id, Name; public bool Shell; public DateTime Added; public string Target = "", Args = "", Exe = "", Icon = "", Folder = "", HubId = ""; public bool Game; public FolderDef Fold;
    public string Kind { get { return Fold != null ? "folder" : Game ? "game" : Shell ? "0" : Path.GetExtension(Id).ToLowerInvariant(); } }
}

static class Store {
    public static State S = new State();
    public static Dictionary<string, Item> Items = new Dictionary<string, Item>();
    public static event Action Changed;
    public static string Dir;
    static string FilePath { get { return Path.Combine(Dir, "curio.json"); } }
    static readonly JavaScriptSerializer Js = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 };

    public const string Bin = "::{645FF040-5081-101B-9F08-00AA002F954E}", ThisPC = "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}";
    public static string[] Roots() {
        string t = Environment.GetEnvironmentVariable("CURIO_TEST_DESKTOP");
        if (t != null) return new[] { t };
        return new[] { Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), Environment.GetFolderPath(Environment.SpecialFolder.CommonDesktopDirectory) }
            .Where(p => !string.IsNullOrEmpty(p) && Directory.Exists(p)).ToArray();
    }

    public static void Load() {
        Dir = Environment.GetEnvironmentVariable("CURIO_TEST_DATA") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "Curio");
        Directory.CreateDirectory(Dir);
        foreach (string f in new[] { FilePath, FilePath + ".bak" }) {
            try {
                if (!File.Exists(f)) continue;
                var s = Js.Deserialize<State>(File.ReadAllText(f, Encoding.UTF8));
                if (s != null && s.Sets != null) { S = s; Backups.Daily(f); break; }
            } catch (Exception) { try { File.Copy(f, f + ".damaged", true); } catch (Exception) { } }
        }
        Scan(); lastSets = Js.Serialize(S.Sets);
    }
    public static State Read(string f) { try { var s = Js.Deserialize<State>(File.ReadAllText(f, Encoding.UTF8)); return s != null && s.Sets != null && s.Onboarded ? s : null; } catch (Exception) { return null; } }
    public static void Replace(State s) { s.WeHidIcons = S.WeHidIcons; S = s; Trophy.Reset(); Scan(); Commit(); }

    // Every change to sets, folders or placement can be stepped back.
    static string lastSets; static readonly List<string> back = new List<string>();
    public static bool CanUndo { get { return back.Count > 0; } }
    static void Remember() { string now = Js.Serialize(S.Sets); if (lastSets != null && now != lastSets) { back.Add(lastSets); if (back.Count > 60) back.RemoveAt(0); } lastSets = now; }
    public static void Undo() { if (back.Count == 0) return; string s = back[back.Count - 1]; back.RemoveAt(back.Count - 1); S.Sets = Js.Deserialize<List<SetDef>>(s); lastSets = s; if (!S.Clear && Set(S.Active) == null) S.Clear = true; Commit(); }
    public static void Save() {
        try {
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, Js.Serialize(S), new UTF8Encoding(false));
            if (File.Exists(FilePath)) File.Replace(tmp, FilePath, FilePath + ".bak"); else File.Move(tmp, FilePath);
        } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
    public static void Commit() { Folders.Prune(); Remember(); Save(); if (Changed != null) Changed(); }

    static string Nice(string path) {
        string n = Path.GetFileName(path.TrimEnd('\\', '/')), e = Path.GetExtension(n).ToLowerInvariant();
        if (!Directory.Exists(path) && e.Length > 0) n = n.Substring(0, n.Length - e.Length);
        foreach (string suf in new[] { " - 바로 가기", " - Shortcut" }) if (n.EndsWith(suf, StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - suf.Length);
        if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4);
        return n;
    }
    public static bool Scan() {
        var d = new Dictionary<string, Item>();
        d[ThisPC] = new Item { Id = ThisPC, Name = "This PC", Shell = true };
        d[Bin] = new Item { Id = Bin, Name = "Recycle Bin", Shell = true };
        foreach (string root in Roots()) {
            string[] all; try { all = Directory.GetFileSystemEntries(root); } catch (Exception) { continue; }
            foreach (string p in all) Add(d, p, true);
        }
        foreach (string p in S.Extras) Add(d, p, false);
        if (S.HubGames) Games.Merge(d);
        bool diff = d.Count != Items.Count || d.Keys.Any(k => !Items.ContainsKey(k));
        Items = d; return diff;
    }
    static void Add(Dictionary<string, Item> d, string p, bool skipHidden) {
        try {
            if (!File.Exists(p) && !Directory.Exists(p)) return;
            if (skipHidden && ((File.GetAttributes(p) & (FileAttributes.Hidden | FileAttributes.System)) != 0 || Path.GetFileName(p).ToLowerInvariant() == "desktop.ini")) return;
            var it = new Item { Id = p, Name = Nice(p), Added = File.GetCreationTime(p) };
            if (it.Kind == ".url") foreach (string l in File.ReadAllLines(p)) if (l.StartsWith("URL=", StringComparison.OrdinalIgnoreCase)) it.Target = l.Substring(4);
            d[p] = it;
        } catch (Exception) { }
    }

    public static string NameOf(Item i) { string n; return S.Names.TryGetValue(i.Id, out n) && n.Length > 0 ? n : i.Name; }
    public static Use UseOf(string id) { Use u; return S.Uses.TryGetValue(id, out u) ? u : new Use(); }
    public static SetDef Set(string id) { return id == "unsorted" ? S.Inbox : id == "recent" ? S.Recent : S.Sets.FirstOrDefault(s => s.Id == id); }
    // Sets Curio fills by itself; icons can't be dropped into or removed from them.
    public static bool Auto(SetDef s) { return s == S.Inbox || s == S.Recent; }
    public static List<Item> RecentGames() { return !S.ShowRecent ? new List<Item>() : Visible().Where(i => Play.Of(i) != null && Play.Of(i).Last != null && !Play.Ignored(i)).OrderByDescending(Last).Take(12).ToList(); }
    static double Last(Item i) { var p = Play.Of(i); double o = UseOf(i.Id).Last, q = p == null || p.Last == null ? 0 : p.Last.Value.Ticks / 10000000.0; return Play.Playing(i) ? double.MaxValue : Math.Max(o, q); }
    static int Minutes(Item i) { var p = Play.Of(i); return p == null ? 0 : p.Minutes; }
    public static SetDef Active { get { return S.Clear ? null : Set(S.Active); } }
    public static List<SetDef> SetsOf(string id) { return S.Sets.Where(s => s.Items.Contains(id)).ToList(); }

    public static List<Item> Visible() { var h = new HashSet<string>(S.Hidden); return Items.Values.Where(i => !h.Contains(i.Id)).ToList(); }
    public static List<Item> Unsorted() {
        var used = new HashSet<string>(S.Sets.SelectMany(s => s.Items)); return Visible().Where(i => !used.Contains(i.Id)).ToList();
    }
    public static List<Item> InSet(SetDef s) {
        if (s == S.Recent) return RecentGames();
        if (s == S.Inbox) return Order(Unsorted(), s.Sort == "free" ? "name" : s.Sort);
        var h = new HashSet<string>(S.Hidden); var l = new List<Item>(); Item it;
        foreach (string id in s.Items) if (!h.Contains(id) && Items.TryGetValue(id, out it)) l.Add(it);
        return Order(l, s.Sort);
    }
    public static List<Item> Order(List<Item> l, string how) {
        switch (how) {
            case "name": return l.OrderBy(NameOf, StringComparer.CurrentCultureIgnoreCase).ToList();
            case "most": return l.OrderByDescending(Minutes).ThenByDescending(i => UseOf(i.Id).N).ThenBy(NameOf, StringComparer.CurrentCultureIgnoreCase).ToList();
            case "recent": return l.OrderByDescending(Last).ThenBy(NameOf, StringComparer.CurrentCultureIgnoreCase).ToList();
            case "new": return l.OrderByDescending(i => i.Added).ToList();
            case "type": return l.OrderBy(i => i.Kind).ThenBy(NameOf, StringComparer.CurrentCultureIgnoreCase).ToList();
        }
        return l;
    }

    // move: the icon ends up in this set only. add: it stays in its other sets too.
    public static void Put(IEnumerable<string> ids, SetDef to, bool add) {
        foreach (string id in ids.ToList()) {
            if (!add) foreach (var s in S.Sets) if (s != to) { s.Items.Remove(id); s.Pos.Remove(id); }
            if (to != null && !Auto(to) && !to.Items.Contains(id)) to.Items.Add(id);
            S.Hidden.Remove(id);
        }
        Commit();
    }
    public static void TakeOut(IEnumerable<string> ids, SetDef from) { foreach (string id in ids.ToList()) { from.Items.Remove(id); from.Pos.Remove(id); } Commit(); }
    public static void Show(string setId) { S.Clear = setId == null; if (setId != null) S.Active = setId; Commit(); }

    public static void AddFiles(string[] paths, SetDef to) {
        foreach (string p in paths) if (!Items.ContainsKey(p)) S.Extras.Add(p);
        Scan(); if (to != null && !Auto(to)) Put(paths, to, true); else Commit();
    }

    public static readonly string[] Palette = { "#f0806a", "#f3c65b", "#7fcfa5", "#77b7ea", "#b79ce8", "#ee8fb6", "#d9b48a", "#8fd3d1" };
    public static SetDef NewSet(string name) {
        var s = new SetDef { Name = name, Color = Palette.OrderBy(c => S.Sets.Count(x => x.Color == c)).First() };
        S.Sets.Add(s); return s;
    }

    // Starter sets. First matching rule wins; anything unrecognised stays in Unsorted.
    static readonly string[][] Rules = {
        new[]{"Everyday", "google chrome","zen","firefox","edge","spotify","vlc media player","discord","this pc","recycle bin","notion","obsidian"},
        new[]{"Create and AI", "roblox studio","obs studio","blender","antigravity","ollama","lm studio","poe","visual studio","cursor","photoshop","figma","unity","unreal"},
        new[]{"Launchers", "steam","ea","riot client","rockstar games launcher","artix game launcher","hydra","vortex","modrinth app","spiral launcher","playstation plus","epic games launcher","ubisoft connect","battle.net","gog galaxy","curseforge"},
        new[]{"PC tools", "amd ryzen master","hwmonitor","g hub","iot_driver","monsgeek","guiformat","gui formatter","speccy","scptoolkit","windhawk","windscribe","tunnelbear","urbanvpn","qbittorrent","modmii","open shop channel","gamemacroassistant","vpn","7-zip","driver"},
        new[]{"Games", "2xko","against the storm","neptunia","none shall intrude","hades","pokeforce","poképath","polytoria","launch roblox","rogold","teamfight tactics","valorant","slay the spire","pirate101","wizard101","minecraft","league of legends"},
    };
    public static void Suggest() {
        S.Sets.Clear();
        string[] order = { "Games", "Demos", "Launchers", "Create and AI", "Everyday", "PC tools" };
        var made = order.ToDictionary(n => n, n => NewSet(n));
        foreach (var i in Visible().OrderBy(x => x.Name, StringComparer.CurrentCultureIgnoreCase)) {
            string n = i.Name.ToLowerInvariant(), hit = null;
            if (System.Text.RegularExpressions.Regex.IsMatch(n, @"\b(demo|playtest|beta)\b")) hit = "Demos";
            if (hit == null) foreach (var r in Rules) {
                // Very short names must match exactly, longer ones from the start of a word, so "ea" doesn't catch "Left on Read".
                if (r.Skip(1).Any(k => k.Length <= 3 ? n == k : System.Text.RegularExpressions.Regex.IsMatch(n, @"(^|\W)" + System.Text.RegularExpressions.Regex.Escape(k)))) { hit = r[0]; break; }
            }
            if (hit == null && (i.Game || i.Target.StartsWith("steam:", StringComparison.OrdinalIgnoreCase) || i.Target.StartsWith("com.epicgames", StringComparison.OrdinalIgnoreCase))) hit = "Games";
            if (hit != null) made[hit].Items.Add(i.Id);
        }
        S.Sets.RemoveAll(s => s.Items.Count == 0);
    }
}

// Where each icon of a set sits on the desktop, in grid cells.
static class Placer {
    // area: how far an icon may sit from the grid, in cells, before it would leave the screen.
    public static Dictionary<string, float[]> Compute(SetDef s, List<Item> items, int cols, int rows, System.Drawing.RectangleF area) {
        var res = new Dictionary<string, float[]>(); var used = new HashSet<int>(); var rest = new List<Item>(items);
        cols = Math.Max(1, cols); rows = Math.Max(1, rows);
        if (s.Sort == "free") foreach (var i in items) {
            float[] p; if (!s.Pos.TryGetValue(i.Id, out p) || p == null || p.Length != 2) continue;
            if (p[0] < area.Left - .02f || p[1] < area.Top - .02f || p[0] > area.Right + .02f || p[1] > area.Bottom + .02f) continue;
            res[i.Id] = p; rest.Remove(i);
            for (int x = (int)Math.Floor(p[0] + .05f); x <= (int)Math.Ceiling(p[0] - .05f); x++) for (int y = (int)Math.Floor(p[1] + .05f); y <= (int)Math.Ceiling(p[1] - .05f); y++) used.Add(x * 10000 + y);
        }
        int k = 0;
        foreach (var i in rest) {
            while (used.Contains((k / rows) * 10000 + k % rows) && k < cols * rows) k++;
            if (k >= cols * rows) break;                 // more icons than the screen can hold
            res[i.Id] = new float[] { k / rows, k % rows }; k++;
        }
        return res;
    }
    public static void Drop(SetDef s, Dictionary<string, float[]> now, List<string> ids, float dx, float dy, int cols, int rows, bool snap, System.Drawing.RectangleF area) {
        s.Sort = "free"; var moving = new HashSet<string>(ids); var used = new HashSet<int>();
        foreach (var kv in now) { s.Pos[kv.Key] = kv.Value; if (!moving.Contains(kv.Key)) used.Add((int)Math.Round(kv.Value[0]) * 10000 + (int)Math.Round(kv.Value[1])); }
        if (!snap) {
            // Stop the whole group at the edge together, so its shape survives.
            var at = ids.Where(now.ContainsKey).Select(i => now[i]).ToList(); if (at.Count == 0) return;
            dx = Math.Min(Math.Max(dx, area.Left - at.Min(p => p[0])), area.Right - at.Max(p => p[0])); dy = Math.Min(Math.Max(dy, area.Top - at.Min(p => p[1])), area.Bottom - at.Max(p => p[1]));
        }
        foreach (string id in ids) {
            if (!now.ContainsKey(id)) continue; float x = now[id][0] + dx, y = now[id][1] + dy; if (snap) { x = Math.Max(0, Math.Min(cols - 1, x)); y = Math.Max(0, Math.Min(rows - 1, y)); }
            if (snap) {
                float bx = x, by = y, best = float.MaxValue;
                for (int c = 0; c < cols; c++) for (int r = 0; r < rows; r++) {
                    if (used.Contains(c * 10000 + r)) continue;
                    float d = (c - x) * (c - x) + (r - y) * (r - y); if (d < best) { best = d; bx = c; by = r; }
                }
                x = bx; y = by; used.Add((int)x * 10000 + (int)y);
            }
            s.Pos[id] = new[] { x, y };
        }
    }
}
}
