using System; using System.Collections.Generic; using System.Drawing; using System.Drawing.Drawing2D; using System.Drawing.Imaging; using System.Globalization; using System.IO; using System.Linq; using System.Net; using System.Text; using System.Text.RegularExpressions; using System.Threading; using System.Web.Script.Serialization; using System.Windows.Forms;
namespace Curio {
public class Goal { public string Text = ""; public bool Done; }
// What the person has said about one game. Kept in curio.json, so backups cover it.
public class Track { public string Mark = "", App = ""; public List<string> Ticked = new List<string>(); public List<Goal> Own = new List<Goal>(); }

// Completion. Reads the unlock files that Steam and other games already keep on this PC, never writes to them, and adds the person's own ticks and goals.
static class Trophy {
    public class Ach { public string Id = "", Name = "", Desc = "", Pic = ""; public bool Hidden; public float Rare = -1; }
    public class Found { public string App = "", From = ""; public List<Ach> List = new List<Ach>(); public Dictionary<string, long> Got = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase); public bool Steam, Saves; }
    static bool Digits(string s) { return s != "" && s.All(char.IsDigit); }
    public class Sum { public int Got, Total, Extra; public string Mark = ""; public int Pct { get { return Total == 0 ? -1 : Got >= Total ? 100 : Math.Min(99, (int)(100L * Got / Total)); } } }
    class Job { public string Key, App, Name, Folder, Root, Exe; public bool Look, Steam; }
    class Cached { public int V; public bool Sure; public string At = "", From = ""; public List<Ach> List = new List<Ach>(); }
    class Known { public string App = "", Defs = "", At = ""; public bool Walked; public int V; public List<string> Earned = new List<string>(); }

    public static event Action Changed;
    static volatile Dictionary<string, Found> found = new Dictionary<string, Found>(); static readonly Dictionary<string, Sum> sums = new Dictionary<string, Sum>(); static int busy; static Control ui; static System.Windows.Forms.Timer beat; static string sign = "";
    static readonly JavaScriptSerializer Js = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 };
    static string Home(string f) { string d = Path.Combine(Store.Dir, "achievements"); Directory.CreateDirectory(d); return Path.Combine(d, f); }

    public static string Key(Item i) { return i.HubId != "" ? i.HubId : i.Id; }
    public static Track Of(Item i) { Track t; return Store.S.Tracks.TryGetValue(Key(i), out t) || Store.S.Tracks.TryGetValue(i.Id, out t) ? t : null; }
    public static Track Make(Item i) { var t = Of(i); if (t == null) Store.S.Tracks[Key(i)] = t = new Track(); return t; }
    public static Found Data(Item i) { Found f; return found.TryGetValue(Key(i), out f) ? f : null; }
    public static bool Is(Item i) {
        if (i == null || i.Fold != null || i.Shell) return false; if (i.HubId != "") return !Play.Ignored(i); if (Of(i) != null || i.Target.StartsWith("steam:", StringComparison.OrdinalIgnoreCase) || i.Target.StartsWith("com.epicgames", StringComparison.OrdinalIgnoreCase)) return true;
        return Store.S.Sets.Any(s => s.Items.Contains(i.Id) && s.Items.Count(x => { Item y; return Store.Items.TryGetValue(x, out y) && y.HubId != ""; }) * 2 > s.Items.Count);       // sits among games
    }
    public static List<Item> All() { return Store.Items.Values.Where(i => !Store.S.Hidden.Contains(i.Id) && Is(i)).GroupBy(Key).Select(g => g.First()).ToList(); }
    public static bool Ticked(Item i, Ach a) { var t = Of(i); return t != null && t.Ticked.Contains(Name(a)); }
    static string Name(Ach a) { return a.Id != "" ? a.Id : a.Name; }
    public static bool Auto(Found f, Ach a) { return f != null && a.Id != "" && f.Got.ContainsKey(a.Id); }
    public static void Tick(Item i, Ach a) { var t = Make(i); string n = Name(a); if (!t.Ticked.Remove(n)) t.Ticked.Add(n); Touch(); }
    public static void Mark(IEnumerable<Item> l, string m) { foreach (var i in l) Make(i).Mark = m; Touch(); }
    public static void Touch() { sums.Clear(); Store.Commit(); }
    public static void Reset() { sums.Clear(); }

    public static Sum Get(Item i) {
        string k = Key(i); Sum s; if (sums.TryGetValue(k, out s)) return s; s = new Sum(); Found f = Data(i); var t = Of(i);
        if (f != null) { int known = f.List.Count(a => Auto(f, a)), hand = f.List.Count(a => !Auto(f, a) && !f.Steam && Ticked(i, a)); s.Total = f.List.Count; int strange = f.Got.Keys.Count(x => !f.List.Any(a => string.Equals(a.Id, x, StringComparison.OrdinalIgnoreCase))); s.Extra = strange; int blind = f.Steam ? 0 : f.List.Count(a => a.Id == "" && Ticked(i, a)); s.Got = s.Total == 0 ? 0 : Math.Min(s.Total, known + hand - blind + Math.Max(blind, Math.Min(strange, f.List.Count(a => a.Id == "")))); }
        if (t != null) { s.Total += t.Own.Count; s.Got += t.Own.Count(g => g.Done); s.Mark = t.Mark; if (t.Mark == "full") s.Got = s.Total; } if (s.Total > 0 && s.Got >= s.Total) s.Mark = "full"; sums[k] = s; return s;
    }
    public static string Say(Item i) {
        if (!Is(i)) return ""; var s = Get(i); string m = s.Mark == "full" ? "100% complete" : s.Mark == "done" ? "Finished" : s.Mark == "playing" ? "In progress" : "";
        string n = s.Total > 0 ? s.Got + " of " + s.Total + " done" + (s.Pct < 100 && s.Got > 0 ? ", " + s.Pct + "%" : "") : ""; return m == "" ? (s.Got > 0 ? n : "") : n == "" ? m : m + ", " + n;
    }

    // ---------- keeping up to date ----------
    public static void Start(Control c) {
        ui = c; beat = new System.Windows.Forms.Timer { Interval = 2500 }; beat.Tick += (s, e) => { beat.Interval = 180000; Refresh(); }; beat.Start();
        Play.Changed += () => { beat.Stop(); beat.Interval = 6000; beat.Start(); };       // a game started or stopped
    }
    public static void Refresh() {
        if (Interlocked.Exchange(ref busy, 1) == 1) return; var jobs = new List<Job>();
        foreach (var i in All()) { var t = Of(i); bool loose = i.HubId.StartsWith("hydra:") || i.HubId.StartsWith("local:"); string own = t == null || t.App.StartsWith("exo:") ? "" : t.App; jobs.Add(new Job { Key = Key(i), Steam = i.HubId.StartsWith("steam:"), App = own != "" ? own : Number(i), Name = Art.TitleOf(i), Folder = loose ? i.Folder : "", Root = i.Folder, Exe = i.HubId.StartsWith("riot:") ? "" : i.Exe, Look = i.HubId != "" }); }
        jobs = jobs.OrderBy(j => j.Steam).ToList(); bool net = Store.S.OnlineGoals; var th = new Thread(() => { try { Work(jobs, net); } catch (Exception) { } finally { Interlocked.Exchange(ref busy, 0); } }) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; th.Start();
    }
    static string Number(Item i) { var m = Regex.Match(i.Target, @"^steam://(?:run|rungameid)/(\d{2,8})\b", RegexOptions.IgnoreCase); string a = Art.Number(i); return a != "" ? a : m.Success ? m.Groups[1].Value : ""; }
    static void Work(List<Job> jobs, bool net) {
        var r = new Dictionary<string, Found>(); foreach (var j in jobs) { if (j.App == "") j.App = FromFolder(j); r[j.Key] = Local(j); } Publish(r); if (!net) return; int n = 0, fails = 0;
        foreach (var j in jobs) {
            if (fails >= 3) return; try {
                var f = r[j.Key]; if (j.App == "" && j.Look && !j.Steam && !Lists.Has(Lists.Clean(j.Name))) { j.App = Lookup(j, ref n); if (j.App != "") f = r[j.Key] = Local(j); }
                if (Digits(j.App) && f.List.Count == 0 && Fetch(j.App, ref n)) f = r[j.Key] = Local(j);
                if (n > 0 && n % 4 == 0) Publish(new Dictionary<string, Found>(r));
            } catch (WebException) { fails++; } catch (IOException) { }
        } Publish(r);
    }
    static void Publish(Dictionary<string, Found> r) {
        var c = new Dictionary<string, Found>(r); string s = string.Join(";", c.OrderBy(x => x.Key, StringComparer.Ordinal).Select(x => x.Key + x.Value.App + "," + x.Value.List.Count + "," + x.Value.Got.Count + x.Value.Steam).ToArray()); if (s == sign) return; sign = s;
        if (ui != null && ui.IsHandleCreated) try { ui.BeginInvoke((Action)(() => { found = c; sums.Clear(); if (Changed != null) Changed(); })); } catch (InvalidOperationException) { } else { found = c; sums.Clear(); }
    }

    // ---------- files on this PC ----------
    static readonly Dictionary<string, KeyValuePair<string, Found>> seen = new Dictionary<string, KeyValuePair<string, Found>>();
    static string Saves { get { return Environment.GetEnvironmentVariable("CURIO_TEST_SAVES"); } }
    static List<string> SaveFiles(string app) {
        var l = new List<string>(); if (app == "") return l; string ad = Saves != null ? Path.Combine(Saves, "AppData") : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), pd = Saves != null ? Path.Combine(Saves, "Documents") : Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments);
        foreach (string n in new[] { "GSE Saves", "Goldberg SteamEmu Saves" }) l.Add(Path.Combine(ad, n, app, "achievements.json")); l.Add(Path.Combine(pd, "OnlineFix", app, "Stats", "Achievements.ini"));
        foreach (string root in new[] { Path.Combine(pd, "Steam"), Path.Combine(ad, "Steam") }) if (Directory.Exists(root)) foreach (string d in Directory.GetDirectories(root)) l.Add(Path.Combine(d, app, "achievements.ini")); return l.Where(File.Exists).ToList();
    }
    static Found Local(Job j) {
        Known k; Knows.TryGetValue(j.Key, out k); string st = Art.SteamRoot == "" ? "" : Path.Combine(Art.SteamRoot, "appcache", "stats"), schema = j.App == "" || st == "" ? "" : Path.Combine(st, "UserGameStatsSchema_" + j.App + ".bin"), defs = k == null ? "" : k.Defs, web = !Digits(j.App) ? "" : Home(j.App + ".json"); string plain = Lists.Clean(j.Name);
        var mine = !Digits(j.App) || st == "" || !Directory.Exists(st) ? new string[0] : Directory.GetFiles(st, "UserGameStats_*_" + j.App + ".bin"); var saves = SaveFiles(j.App);
        string mark = j.App + "|" + Lists.Stamp(plain) + "|" + string.Join("|", new[] { schema, defs, web }.Concat(mine).Concat(saves).Where(x => x != "" && File.Exists(x)).Select(x => x + File.GetLastWriteTimeUtc(x).Ticks).ToArray()); KeyValuePair<string, Found> old; if (seen.TryGetValue(j.Key, out old) && old.Key == mark) return old.Value;
        var f = new Found { App = j.App }; bool clean = true; Dictionary<string, object> sc = null; Action<Action> safe = a => { try { a(); } catch (Exception) { clean = false; } };     // caught mid-write: read it again next time
        if (schema != "" && File.Exists(schema)) safe(() => { sc = First(Binary(schema)); f.List = Steam(sc); }); if (f.List.Count == 0 && defs != "" && File.Exists(defs)) safe(() => f.List = Own(defs));
        if (f.List.Count == 0 && web != "" && File.Exists(web)) safe(() => f.List = Js.Deserialize<Cached>(Text(web)).List ?? new List<Ach>());
        if (f.List.Count == 0) safe(() => {      // a new game resets these saves, so a night once finished stays finished
            if (!Lists.Fill(plain, f) || f.From == "Minecraft" || !f.Saves) return; if (k == null) Knows[j.Key] = k = new Known { V = 3 }; foreach (string e in k.Earned) if (!f.Got.ContainsKey(e)) f.Got[e] = 0; if (f.Got.Count > k.Earned.Count) { k.Earned = f.Got.Keys.ToList(); Keep(); } });
        if (sc != null && f.List.Count > 0) foreach (string m in mine) safe(() => { Unlocked(sc, First(Binary(m)), f.Got); f.Steam = true; }); foreach (string s in saves) safe(() => { if (s.EndsWith(".json")) Json(Text(s), f.Got); else Ini(Text(s), f.Got); f.Saves = true; });
        if (clean) seen[j.Key] = new KeyValuePair<string, Found>(mark, f); else if (old.Value != null && old.Value.App == j.App) return old.Value; return f;
    }
    static string Text(string f) { using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd(); }
    static void Put(Dictionary<string, long> g, string id, long t) { long o; if (id != "" && (!g.TryGetValue(id, out o) || o == 0 || t > 0 && t < o)) g[id] = t; }
    static long Long(object o) { long n; return o != null && long.TryParse(Convert.ToString(o, CultureInfo.InvariantCulture), NumberStyles.Any, CultureInfo.InvariantCulture, out n) ? n : 0; }
    public static void Ini(string text, Dictionary<string, long> g) {
        string sec = ""; bool got = false; long at = 0; Action end = () => { if (got && !sec.Equals("SteamAchievements", StringComparison.OrdinalIgnoreCase)) Put(g, sec, at); got = false; at = 0; };
        foreach (string raw in text.Split('\n')) { string l = raw.Trim().TrimStart('﻿'); if (l.StartsWith("[") && l.EndsWith("]")) { end(); sec = l.Substring(1, l.Length - 2); continue; } int e = l.IndexOf('='); if (e < 1) continue; string k = l.Substring(0, e).Trim().ToLowerInvariant(), v = l.Substring(e + 1).Trim().ToLowerInvariant(); if (k == "achieved") got = v == "1" || v == "true"; else if (k == "unlocktime" || k == "timestamp") at = Long(v); } end();
    }
    public static void Json(string text, Dictionary<string, long> g) { var d = Js.DeserializeObject(text) as Dictionary<string, object>; if (d == null) return; foreach (var x in d) { var v = x.Value as Dictionary<string, object>; object o; if (v != null && v.TryGetValue("earned", out o) && (o is bool ? (bool)o : Long(o) != 0)) { object t; v.TryGetValue("earned_time", out t); Put(g, x.Key, Long(t)); } } }
    static string Words(object o) { var d = o as Dictionary<string, object>; if (d == null) return o as string ?? ""; object v; if (d.TryGetValue("english", out v)) return v as string ?? ""; return d.Where(x => x.Key != "token").Select(x => x.Value as string).FirstOrDefault(x => !string.IsNullOrEmpty(x)) ?? ""; }
    // The achievement list some games ship beside their program.
    static List<Ach> Own(string f) { var r = new List<Ach>(); var a = Js.DeserializeObject(Text(f)) as object[]; if (a == null) return r; foreach (var d in a.OfType<Dictionary<string, object>>()) { object n, t, e, h; d.TryGetValue("name", out n); d.TryGetValue("displayName", out t); d.TryGetValue("description", out e); d.TryGetValue("hidden", out h); string id = Convert.ToString(n); if (id == "") continue; string nm = Words(t); r.Add(new Ach { Id = id, Name = nm == "" ? id : nm, Desc = Words(e), Hidden = Long(h) != 0 }); } return r; }

    // Steam's own files: nested key-values in a small binary format.
    static Dictionary<string, object> Binary(string f) { byte[] b; using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var m = new MemoryStream()) { s.CopyTo(m); b = m.ToArray(); } int p = 0; return Node(b, ref p, 0); }
    static string Z(byte[] b, ref int p) { int e = Array.IndexOf(b, (byte)0, p); if (e < 0) throw new InvalidDataException(); string s = Encoding.UTF8.GetString(b, p, e - p); p = e + 1; return s; }
    static Dictionary<string, object> Node(byte[] b, ref int p, int deep) {
        var d = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase); if (deep > 24) throw new InvalidDataException();
        while (p < b.Length) { int t = b[p++]; if (t == 8 || t == 11) return d; string k = Z(b, ref p); switch (t) { case 0: d[k] = Node(b, ref p, deep + 1); break; case 1: d[k] = Z(b, ref p); break; case 2: case 4: case 6: d[k] = BitConverter.ToInt32(b, p); p += 4; break; case 3: d[k] = BitConverter.ToSingle(b, p); p += 4; break; case 7: case 10: d[k] = BitConverter.ToInt64(b, p); p += 8; break; default: throw new InvalidDataException(); } } return d;
    }
    static Dictionary<string, object> First(Dictionary<string, object> d) { return d.Values.OfType<Dictionary<string, object>>().FirstOrDefault() ?? d; }
    static Dictionary<string, object> Sub(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) ? o as Dictionary<string, object> : null; }
    static object Val(Dictionary<string, object> d, string k) { object o; return d != null && d.TryGetValue(k, out o) ? o : null; }
    static IEnumerable<KeyValuePair<string, KeyValuePair<int, Dictionary<string, object>>>> Bits(Dictionary<string, object> sc) { var st = Sub(sc, "stats"); if (st != null) foreach (var s in st) { var bits = Sub(s.Value as Dictionary<string, object>, "bits"); if (bits == null) continue; foreach (var x in bits) { var v = x.Value as Dictionary<string, object>; int n; if (v != null && (int.TryParse(Convert.ToString(Val(v, "bit")), out n) || int.TryParse(x.Key, out n)) && n >= 0 && n < 32) yield return new KeyValuePair<string, KeyValuePair<int, Dictionary<string, object>>>(s.Key, new KeyValuePair<int, Dictionary<string, object>>(n, v)); } } }
    static List<Ach> Steam(Dictionary<string, object> sc) { var r = new List<Ach>(); foreach (var b in Bits(sc)) { var v = b.Value.Value; var d = Sub(v, "display"); string id = Convert.ToString(Val(v, "name")); if (string.IsNullOrEmpty(id)) continue; string n = Words(Val(d, "name")); r.Add(new Ach { Id = id, Name = n == "" ? id : n, Desc = Words(Val(d, "desc")), Hidden = Long(Val(d, "hidden")) != 0, Pic = Convert.ToString(Val(d, "icon")) }); } return r; }
    static void Unlocked(Dictionary<string, object> sc, Dictionary<string, object> me, Dictionary<string, long> g) { foreach (var b in Bits(sc)) { var s = Sub(me, b.Key); object o = Val(s, "data"); if (!(o is int) || (((int)o >> b.Value.Key) & 1) == 0) continue; Put(g, Convert.ToString(Val(b.Value.Value, "name")), Long(Val(Sub(s, "AchievementTimes"), b.Value.Key.ToString()))); } }

    // ---------- which Steam game is this? ----------
    static Dictionary<string, Known> knows; static Dictionary<string, Known> Knows { get { if (knows == null) { try { knows = Js.Deserialize<Dictionary<string, Known>>(Text(Home("games.json"))); } catch (Exception) { } if (knows == null) knows = new Dictionary<string, Known>(); } return knows; } }
    static void Keep() { try { File.WriteAllText(Home("games.json"), Js.Serialize(knows)); } catch (IOException) { } }
    static string FromFolder(Job j) {
        Known k; if (Knows.TryGetValue(j.Key, out k) && k.Walked) return k.App; if (j.Folder == "" || !Directory.Exists(j.Folder)) return k == null ? "" : k.App; if (k == null) knows[j.Key] = k = new Known(); int left = 400; Walk(j.Folder, 0, k, ref left); k.Walked = true; Keep(); return k.App;
    }
    static void Walk(string d, int deep, Known k, ref int left) {
        if (deep > 4 || left-- <= 0 || k.App != "" && k.Defs != "") return; string[] f, s; try { f = Directory.GetFiles(d); s = Directory.GetDirectories(d); } catch (Exception) { return; }
        foreach (string x in f) { string n = Path.GetFileName(x).ToLowerInvariant(); if (n == "achievements.json" && Path.GetFileName(d).Equals("steam_settings", StringComparison.OrdinalIgnoreCase)) k.Defs = x; if (k.App != "" || n != "steam_appid.txt" && n != "onlinefix.ini") continue; try { if (new FileInfo(x).Length > 65536) continue; var m = Regex.Match(File.ReadAllText(x), n.EndsWith(".txt") ? @"^\s*(\d{2,8})\s*$" : @"(?im)^\s*RealAppId\s*=\s*(\d{2,8})"); if (m.Success && m.Groups[1].Value != "480") k.App = m.Groups[1].Value; } catch (Exception) { } }
        foreach (string x in s) Walk(x, deep + 1, k, ref left);
    }
    static bool Stale(string at, double days) { DateTime t; return !DateTime.TryParse(at, null, DateTimeStyles.AdjustToUniversal, out t) || DateTime.UtcNow - t > TimeSpan.FromDays(days); }
    static string Now { get { return DateTime.UtcNow.ToString("o"); } }
    static string Lookup(Job j, ref int n) {
        Known k; if (Knows.TryGetValue(j.Key, out k) && (k.App != "" || k.V == 3 && !Stale(k.At, 7))) return k.App; if (k == null) knows[j.Key] = k = new Known(); string app = Lists.Sure(Lists.Clean(j.Name)), by = ""; var names = Lists.Names(j.Name, j.Root, j.Exe);
        foreach (string q in names) {
            if (app != "") break; Pause(ref n); var hits = Art.Shops(q).Select(x => new { x.Key, x.Value, S = names.Max(w => Lists.Same(w, x.Value)) }).Where(x => x.S > 0).OrderByDescending(x => x.S).ToList(); if (hits.Count > 0) { app = hits[0].Key; by = hits[0].Value; }
        } Note("match " + string.Join(" / ", names.ToArray()) + ": " + (app == "" ? "none" : app + " " + by)); k.App = app; k.At = Now; k.V = 3; Keep(); return k.App;
    }
    static void Pause(ref int n) { if (n++ > 0) Thread.Sleep(Art.Testing ? 5 : 1500); }
    public static string Clean(string s) { return WebUtility.HtmlDecode(Regex.Replace(s, "<[^>]+>", "")).Trim(); }
    static void Note(string what) { try { string f = Home("log.txt"); if (File.Exists(f) && new FileInfo(f).Length > 100000) File.Delete(f); File.AppendAllText(f, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + " " + what + "\r\n"); } catch (IOException) { } catch (UnauthorizedAccessException) { } }
    // A site that refused or sent something unreadable is asked again after some hours; "this game has none" holds for two weeks.
    static bool Fresh(string f) { if (!File.Exists(f)) return false; try { var c = Js.Deserialize<Cached>(Text(f)); return c.V == 2 && !Stale(c.At, c.List.Count > 0 || c.Sure ? 14 : .25); } catch (Exception) { return false; } }
    // The public list for games that don't keep one on this PC. Only the game's Steam number is sent.
    static bool Fetch(string app, ref int n) {
        string f = Home(app + ".json"); if (Fresh(f)) return false; Pause(ref n); var c = new Cached { At = Now, V = 2 };
        var b = Art.Get(Art.Api + "IPlayerService/GetGameAchievements/v1/?language=english&appid=" + app, null); int code = Art.Code; if (b != null) try { var d = Js.DeserializeObject(Encoding.UTF8.GetString(b)) as Dictionary<string, object>; var r = Sub(d, "response"); if (r != null) { c.List = Listed(r); c.Sure = true; } } catch (ArgumentException) { } Note("steam " + app + ": " + code + ", " + c.List.Count);
        if (c.List.Count == 0 && !c.Sure) {
            b = Art.Get(Art.Community + "stats/" + app + "/achievements/?l=english", null); if (b != null) c.List = Page(Encoding.UTF8.GetString(b)); Note("steam page " + app + ": " + Art.Code + ", " + c.List.Count);
            if (c.List.Count > 0) { var p = Art.Get(Art.Api + "ISteamUserStats/GetGlobalAchievementPercentagesForApp/v2/?gameid=" + app, null); if (p != null) Ids(c.List, Encoding.UTF8.GetString(p)); }
        }
        File.WriteAllText(f, Js.Serialize(c)); return true;
    }
    public static List<Ach> Listed(Dictionary<string, object> r) {
        var l = new List<Ach>(); var a = Val(r, "achievements") as object[]; if (a == null) return l; foreach (var x in a.OfType<Dictionary<string, object>>()) { string id = Convert.ToString(Val(x, "internal_name")), nm = Convert.ToString(Val(x, "localized_name")).Trim(), ic = Convert.ToString(Val(x, "icon")); float v; if (id == "" && nm == "") continue; object h = Val(x, "hidden"); l.Add(new Ach { Id = id, Name = nm == "" ? id : nm, Desc = Convert.ToString(Val(x, "localized_desc")).Trim(), Hidden = h is bool ? (bool)h : Long(h) != 0, Pic = ic, Rare = float.TryParse(Convert.ToString(Val(x, "player_percent_unlocked"), CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : -1 }); } return l;
    }

    public static List<Ach> Page(string h) {
        var r = new List<Ach>(); foreach (string x in Regex.Split(h, "class=\"achieveRow").Skip(1)) { var n = Regex.Match(x, @"<h3[^>]*>(.*?)</h3>", RegexOptions.Singleline); if (!n.Success) continue; var d = Regex.Match(x, @"<h5[^>]*>(.*?)</h5>", RegexOptions.Singleline); var p = Regex.Match(x, @"achievePercent""[^>]*>\s*([\d.]+)\s*%"); var i = Regex.Match(x, @"<img[^>]+src=""([^""]+)"""); float v; string ds = Clean(d.Groups[1].Value); r.Add(new Ach { Name = Clean(n.Groups[1].Value), Desc = ds, Hidden = ds == "", Rare = p.Success && float.TryParse(p.Groups[1].Value, NumberStyles.Float, CultureInfo.InvariantCulture, out v) ? v : -1, Pic = i.Success ? WebUtility.HtmlDecode(i.Groups[1].Value) : "" }); } return r;
    }
    // The page has names, the other list has the ids that unlock files use. They share the percentage, so an id is taken only where that is unmistakable.
    public static void Ids(List<Ach> l, string json) {
        var d = Js.DeserializeObject(json) as Dictionary<string, object>; var a = Val(Sub(d, "achievementpercentages"), "achievements") as object[]; if (a == null) return; var by = new Dictionary<string, List<string>>();
        foreach (var x in a.OfType<Dictionary<string, object>>()) { float v; if (!float.TryParse(Convert.ToString(Val(x, "percent"), CultureInfo.InvariantCulture), NumberStyles.Float, CultureInfo.InvariantCulture, out v)) continue; string k = v.ToString("0.0", CultureInfo.InvariantCulture); if (!by.ContainsKey(k)) by[k] = new List<string>(); by[k].Add(Convert.ToString(Val(x, "name"))); }
        foreach (var g in l.Where(x => x.Rare >= 0).GroupBy(x => x.Rare.ToString("0.0", CultureInfo.InvariantCulture))) { List<string> ids; if (g.Count() == 1 && by.TryGetValue(g.Key, out ids) && ids.Count == 1) g.First().Id = ids[0]; }
    }
    public static void Match(Item i, string app) { Make(i).App = app; Touch(); Refresh(); }

    // ---------- pictures for the list ----------
    static readonly Dictionary<string, Bitmap> pics = new Dictionary<string, Bitmap>(); static readonly Queue<string[]> wanted = new Queue<string[]>(); static bool loading;
    public static Bitmap Pic(string app, string p) {
        if (string.IsNullOrEmpty(p)) return null; string key = app + "|" + p; Bitmap b; lock (pics) { if (pics.TryGetValue(key, out b)) return b; pics[key] = null; wanted.Enqueue(new[] { key, app, p }); if (!loading) { loading = true; ThreadPool.QueueUserWorkItem(_ => Load()); } } return null;
    }
    static void Load() {
        while (true) {
            string[] w; lock (pics) { if (wanted.Count == 0) { loading = false; return; } w = wanted.Dequeue(); }
            try { string n = Regex.Replace(w[2].Substring(w[2].LastIndexOf('/') + 1), @"[^\w.]", ""), dir = Home("pics"); Directory.CreateDirectory(dir); string f = Path.Combine(dir, (w[2].StartsWith("http") ? w[2].GetHashCode().ToString("x8") : w[1]) + "_" + n); byte[] b = File.Exists(f) ? File.ReadAllBytes(f) : null; if (b == null && Store.S.OnlineGoals) { b = Art.Get(w[2].StartsWith("http") ? w[2] : Art.Pics + w[1] + "/" + w[2], null); if (b != null) File.WriteAllBytes(f, b); } if (b != null) { Bitmap o; using (var m = new MemoryStream(b)) using (var q = new Bitmap(m)) o = new Bitmap(q, 64, 64); lock (pics) pics[w[0]] = o; Icons.Poke(); } } catch (Exception) { }
        }
    }

    // ---------- marks on icons ----------
    static Color Mint { get { return Ui.C("#7fcfa5"); } }
    static void Star(Graphics g, float cx, float cy, float r, Color c) { var p = new PointF[10]; for (int k = 0; k < 10; k++) { double a = -Math.PI / 2 + k * Math.PI / 5, q = k % 2 == 0 ? r : r * .45f; p[k] = new PointF(cx + (float)(Math.Cos(a) * q), cy + (float)(Math.Sin(a) * q)); } using (var b = new SolidBrush(c)) g.FillPolygon(b, p); }
    public static void Glyph(Graphics g, Sum s, float cx, float cy, float r) {
        if (s.Mark == "") return; using (var b = new SolidBrush(Color.FromArgb(150, 0, 0, 0))) g.FillEllipse(b, cx - r - Ui.Px(1.5f), cy - r - Ui.Px(1), (r + Ui.Px(1.5f)) * 2, (r + Ui.Px(1.5f)) * 2);
        using (var b = new SolidBrush(s.Mark == "full" ? Ui.C("#f3c65b") : s.Mark == "done" ? Mint : Ui.C("#22303a"))) g.FillEllipse(b, cx - r, cy - r, r * 2, r * 2); var ink = Ui.C("#15232b");
        if (s.Mark == "full") Star(g, cx, cy + r * .05f, r * .72f, ink);
        else if (s.Mark == "done") using (var p = new Pen(ink, Math.Max(1.6f, r * .26f)) { StartCap = LineCap.Round, EndCap = LineCap.Round, LineJoin = LineJoin.Round }) g.DrawLines(p, new[] { new PointF(cx - r * .45f, cy + r * .03f), new PointF(cx - r * .1f, cy + r * .38f), new PointF(cx + r * .48f, cy - r * .34f) });
        else { float q = r * .62f; using (var p = new Pen(Color.FromArgb(90, 255, 255, 255), r * .3f)) g.DrawEllipse(p, cx - q, cy - q, q * 2, q * 2); using (var p = new Pen(Ui.C("#77b7ea"), r * .3f)) g.DrawArc(p, cx - q, cy - q, q * 2, q * 2, -90, s.Pct > 0 ? Math.Max(20, 3.6f * s.Pct) : 120); }
    }
    // On an icon whose picture fills pic. The running dot has the top right corner, so this takes the bottom edge.
    public static void Badge(Graphics g, Item i, RectangleF pic, bool hover) {
        int how = Store.S.Badges; if (how == 2 || !Is(i)) return; var s = Get(i); bool pill = s.Pct >= 0 && (hover || how == 1 && s.Got > 0);
        if (pill) { Bars.OnIcon(g, s, pic); return; }
        Glyph(g, s, pic.Right - Ui.Px(7), pic.Bottom - Ui.Px(7), Math.Max(Ui.Px(8), Math.Min(Ui.Px(11), pic.Width * .16f)));
    }
    public static void Menu(ToolStripItemCollection c, List<Item> items) {
        var l = items.Where(Is).ToList(); if (l.Count == 0) return; var m = Menus.Add(c, "Completion", null); Func<string, bool> on = x => l.TrueForAll(i => { var t = Of(i); return (t == null ? "" : t.Mark) == x; });
        foreach (var o in new[] { new[] { "", "No mark" }, new[] { "playing", "In progress" }, new[] { "done", "Finished" }, new[] { "full", "100% complete" } }) { string k = o[0]; Menus.Add(m.DropDownItems, o[1], () => Mark(l, k), on(k)); }
        if (l.Count == 1) { m.DropDownItems.Add(new ToolStripSeparator()); Menus.Add(m.DropDownItems, "Achievements and goals…", () => App.Tracker(l[0])); }
    }
}
}
