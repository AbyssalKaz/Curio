using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Curio {
// Notices every game Game Hub knows about, and keeps one shared play log with it.
// Game Hub records while it is open; Curio records the rest of the time, in the same file and format. Only one of them writes at once.
static class Play {
    public class Stat { public int Minutes; public DateTime? Last; }
    public struct Proc { public int Id; public string Path; public DateTime Started; }
    class Session { public string Id, Start, End; public int Minutes; }
    class Live { public DateTime Start, Seen; }
    class Root { public string Path, Id, Exe; }

    static volatile Dictionary<string, Stat> stats = new Dictionary<string, Stat>(); static volatile HashSet<string> now = new HashSet<string>();
    public static event Action Changed;
    static System.Threading.Timer timer; static Control ui; static int busy;

    public static Stat Of(Item i) { Stat s; return i != null && i.HubId != "" && Store.S.HubGames && stats.TryGetValue(i.HubId, out s) ? s : null; }
    public static bool Playing(Item i) { return i != null && i.HubId != "" && Store.S.HubGames && now.Contains(i.HubId); }
    public static bool Ignored(Item i) { return untracked.Contains(i.HubId); }
    public static string Say(Item i) {
        var s = Of(i); if (s == null) return Playing(i) ? "Playing now" : ""; string t = s.Minutes < 1 ? "" : s.Minutes < 60 ? "Played " + s.Minutes + " min" : s.Minutes < 600 && s.Minutes % 60 > 0 ? "Played " + s.Minutes / 60 + " h " + s.Minutes % 60 + " min" : "Played " + (s.Minutes / 60).ToString("N0") + " h";
        string w = ""; if (Playing(i)) w = "playing now"; else if (s.Last != null) { var d = s.Last.Value.ToLocalTime(); int k = (DateTime.Now.Date - d.Date).Days; w = "last played " + (k <= 0 ? "today" : k == 1 ? "yesterday" : k < 30 ? k + " days ago" : d.ToString("d MMM yyyy", CultureInfo.InvariantCulture)); }
        if (t == "") return w == "" ? "" : char.ToUpper(w[0]) + w.Substring(1); return w == "" ? t : t + ", " + w;
    }

    public static void Start(Control sync) { ui = sync; timer = new System.Threading.Timer(_ => Tick(), null, 1500, 5000); }
    public static void Stop() { if (timer == null) return; timer.Dispose(); timer = null; for (int k = 0; k < 20 && Interlocked.CompareExchange(ref busy, 1, 0) != 0; k++) Thread.Sleep(50); try { if (owned && !HubOpen()) { foreach (var l in running.Values) if (DateTime.UtcNow - l.Seen < TimeSpan.FromSeconds(15)) l.Seen = DateTime.UtcNow; WriteLog(); } } catch (Exception) { } }
    static void Tick() {
        if (Interlocked.Exchange(ref busy, 1) == 1) return;
        try {
            if (!Store.S.HubGames || !Games.Available) return;
            bool c = Step(DateTime.UtcNow, HubOpen(), Procs);
            if (c && ui != null && ui.IsHandleCreated) ui.BeginInvoke((Action)(() => { if (Changed != null) Changed(); }));
        } catch (Exception) { } finally { Interlocked.Exchange(ref busy, 0); }
    }
    static bool HubOpen() { try { Mutex m; if (!Mutex.TryOpenExisting("GameHub.SingleInstance", out m)) return false; m.Dispose(); return true; } catch (UnauthorizedAccessException) { return true; } }

    // ---------- the listener ----------
    static string Cache { get { return Path.Combine(Path.GetDirectoryName(Games.List), "Hub", "cache"); } }
    static string LogFile { get { return Path.Combine(Cache, "playlog.json"); } }
    static string PendingFile { get { return Path.Combine(Store.Dir, "play-pending.json"); } }
    static readonly JavaScriptSerializer Js = new JavaScriptSerializer { MaxJsonLength = 128 * 1024 * 1024 };
    static readonly Dictionary<string, Live> running = new Dictionary<string, Live>(); static List<Session> pending; static Dictionary<string, Live> restored; static bool owned; static DateTime lastStep, lastSave;
    static List<Root> roots = new List<Root>(); static string sign = "";

    public static bool Step(DateTime t, bool hub, Func<List<Proc>> list) {
        if (pending == null) pending = LoadPending();
        bool fresh = Sources(t); var found = new Dictionary<string, DateTime>();
        foreach (var p in list()) { string id = Match(p.Path); if (id == null) continue; DateTime s; if (!found.TryGetValue(id, out s) || p.Started < s) found[id] = p.Started; }
        bool wrote = false;
        if (hub || !Store.S.TrackPlay) { if (owned) { owned = false; running.Clear(); restored = null; } }     // Game Hub resumes our open sessions from the log by itself
        else {
            bool slept = owned && t - lastStep > TimeSpan.FromMinutes(2), changed = false;
            if (slept) { foreach (var kv in running.ToList()) { End(kv.Key, kv.Value); running.Remove(kv.Key); } changed = true; }     // the PC was asleep: don't count that time
            if (!owned) { owned = true; running.Clear(); restored = ReadActive(); changed = restored.Count > 0; }
            foreach (var f in found) {
                Live l; if (running.TryGetValue(f.Key, out l)) { l.Seen = t; continue; }
                DateTime s = slept || f.Value > t ? t : f.Value, e = LastEnd(f.Key); if (s < e) s = e; if (s > t) s = t;
                Live r; if (restored.TryGetValue(f.Key, out r)) { restored.Remove(f.Key); if (s <= r.Seen + TimeSpan.FromMinutes(2)) s = r.Start; else End(f.Key, r); }
                running[f.Key] = new Live { Start = s, Seen = t }; changed = true;
            }
            foreach (var kv in running.ToList()) if (!found.ContainsKey(kv.Key) && t - kv.Value.Seen >= TimeSpan.FromSeconds(12)) { running.Remove(kv.Key); End(kv.Key, kv.Value); changed = true; }
            foreach (var r in restored) if (!untracked.Contains(r.Key)) End(r.Key, r.Value); restored.Clear();
            if (changed || pending.Count > 0 && t - lastSave > TimeSpan.FromMinutes(1) || running.Count > 0 && t - lastSave > TimeSpan.FromMinutes(1)) { WriteLog(); lastSave = t; wrote = true; }
        }
        lastStep = t;
        if (fresh || wrote) Compute();
        string sg = string.Join("|", found.Keys.OrderBy(x => x, StringComparer.Ordinal).ToArray()); bool ch = sg != sign || dirty; sign = sg; dirty = false; now = new HashSet<string>(found.Keys); return ch;
    }
    static void End(string id, Live l) { int m = (int)Math.Round((l.Seen - l.Start).TotalMinutes); if (m >= 1) { pending.Add(new Session { Id = id, Start = Iso(l.Start), End = Iso(l.Seen), Minutes = m }); SavePending(); } }
    static DateTime LastEnd(string id) { DateTime d = DateTime.MinValue; foreach (var s in sessions.Concat(pending)) if (s.Id == id) { var e = Time(s.End); if (e != null && e.Value > d) d = e.Value; } return d; }
    static string Iso(DateTime d) { return d.ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture); }
    static DateTime? Time(string s) { DateTime d; return !string.IsNullOrEmpty(s) && DateTime.TryParse(s, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out d) ? d : (DateTime?)null; }

    // ---------- the shared log ----------
    static string ReadShared(string f) { using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(s, Encoding.UTF8)) return r.ReadToEnd(); }
    static Dictionary<string, object> Doc(string f) { return Js.DeserializeObject(ReadShared(f)) as Dictionary<string, object>; }
    static List<Dictionary<string, object>> Rows(Dictionary<string, object> d, string key) { object o; if (d == null || !d.TryGetValue(key, out o) || !(o is object[])) return new List<Dictionary<string, object>>(); return ((object[])o).OfType<Dictionary<string, object>>().ToList(); }
    static string Str(Dictionary<string, object> d, string k) { object o; return d.TryGetValue(k, out o) && o != null ? Convert.ToString(o, CultureInfo.InvariantCulture) : ""; }
    static int Num(Dictionary<string, object> d, string k) { int n; return int.TryParse(Str(d, k), NumberStyles.Any, CultureInfo.InvariantCulture, out n) ? n : 0; }
    static Dictionary<string, Live> ReadActive() {
        var r = new Dictionary<string, Live>(); if (!File.Exists(LogFile)) return r;
        foreach (var a in Rows(Doc(LogFile), "Active")) { var s = Time(Str(a, "Start")); var e = Time(Str(a, "LastSeen")); if (s != null && e != null) r[Str(a, "Id")] = new Live { Start = s.Value, Seen = e.Value }; } return r;
    }
    static void WriteLog() {
        if (!Directory.Exists(Cache)) return; Dictionary<string, object> d;
        try {
            // A log that can't be read is left alone; unsaved sessions wait in Curio's own folder.
            if (File.Exists(LogFile)) { d = Doc(LogFile); if (d == null) return; string b = LogFile + ".before-curio"; if (!File.Exists(b)) File.Copy(LogFile, b); } else d = new Dictionary<string, object>();
            var all = Rows(d, "Sessions"); var have = new HashSet<string>(all.Select(x => Str(x, "Id") + "@" + Str(x, "Start")));
            foreach (var s in pending) if (have.Add(s.Id + "@" + s.Start)) all.Add(new Dictionary<string, object> { { "Id", s.Id }, { "Start", s.Start }, { "End", s.End }, { "Minutes", s.Minutes } });
            d["Sessions"] = all.ToArray(); d["Active"] = running.Select(x => (object)new Dictionary<string, object> { { "Id", x.Key }, { "Start", Iso(x.Value.Start) }, { "LastSeen", Iso(x.Value.Seen) } }).ToArray();
            string tmp = LogFile + ".curio-tmp"; File.WriteAllText(tmp, Js.Serialize(d), new UTF8Encoding(false));
            if (Native.Win && HubOpen()) { File.Delete(tmp); return; }
            if (File.Exists(LogFile)) File.Replace(tmp, LogFile, null); else File.Move(tmp, LogFile);
            sessions = all.Select(ToSession).ToList(); logStamp = File.GetLastWriteTimeUtc(LogFile); dirty = true;
            if (pending.Count > 0) { pending.Clear(); SavePending(); }
        } catch (IOException) { } catch (UnauthorizedAccessException) { } catch (ArgumentException) { } catch (InvalidOperationException) { }
    }
    static Session ToSession(Dictionary<string, object> x) { return new Session { Id = Str(x, "Id"), Start = Str(x, "Start"), End = Str(x, "End"), Minutes = Num(x, "Minutes") }; }
    static List<Session> LoadPending() { try { if (File.Exists(PendingFile)) return Js.Deserialize<List<Session>>(File.ReadAllText(PendingFile)) ?? new List<Session>(); } catch (Exception) { } return new List<Session>(); }
    static void SavePending() { try { if (pending.Count == 0) File.Delete(PendingFile); else File.WriteAllText(PendingFile, Js.Serialize(pending)); } catch (IOException) { } catch (UnauthorizedAccessException) { } }

    // ---------- totals: the same sums Game Hub shows ----------
    static List<Session> sessions = new List<Session>(); static bool dirty; static DateTime libStamp, logStamp, stateStamp, userStamp, steamNext; static readonly Dictionary<string, DateTime> steamStamps = new Dictionary<string, DateTime>();
    static List<Dictionary<string, object>> lib = new List<Dictionary<string, object>>(); static Dictionary<string, string> launches = new Dictionary<string, string>(); static Dictionary<string, Dictionary<string, Stat>> steam = new Dictionary<string, Dictionary<string, Stat>>(); static HashSet<string> untracked = new HashSet<string>();
    static bool New(string f, ref DateTime stamp) { var t = File.Exists(f) ? File.GetLastWriteTimeUtc(f) : DateTime.MinValue; if (t == stamp) return false; stamp = t; return true; }
    static bool Sources(DateTime t) {
        bool any = false, map = false;
        any |= Try(Games.List, ref libStamp, () => { var l = Rows(Doc(Games.List), "Games"); if (l.Count > 0) { lib = l; map = true; } });
        any |= Try(LogFile, ref logStamp, () => sessions = stampGone(logStamp) ? new List<Session>() : Rows(Doc(LogFile), "Sessions").Select(ToSession).ToList());
        string st = Path.Combine(Cache, "state.json"), us = Path.Combine(Cache, "userdata.json");
        any |= Try(st, ref stateStamp, () => { object o; var r = new Dictionary<string, string>(); var d = File.Exists(st) ? Doc(st) : null; if (d != null && d.TryGetValue("Launches", out o) && o is Dictionary<string, object>) foreach (var k in (Dictionary<string, object>)o) r[k.Key] = Convert.ToString(k.Value, CultureInfo.InvariantCulture); launches = r; });
        if (New(us, ref userStamp)) map = any = true;
        if (map) BuildRoots(us);
        if (t >= steamNext) { steamNext = t.AddSeconds(60); try { any |= Steam(); } catch (Exception) { } }
        return any;
    }
    static bool stampGone(DateTime d) { return d == DateTime.MinValue; }
    static bool Try(string f, ref DateTime stamp, Action a) { var was = stamp; if (!New(f, ref stamp)) return false; try { a(); return true; } catch (Exception) { stamp = was; return false; } }
    static void Compute() {
        var log = new Dictionary<string, Stat>(); foreach (var s in sessions.Concat(pending)) { Stat x; if (!log.TryGetValue(s.Id, out x)) log[s.Id] = x = new Stat(); x.Minutes += Math.Max(0, s.Minutes); x.Last = Later(x.Last, Time(s.End) ?? Time(s.Start)); }
        var r = new Dictionary<string, Stat>();
        foreach (var g in lib) {
            string id = Str(g, "Id"), app = Str(g, "SteamAppId"); if (id == "") continue; var o = new Stat { Minutes = Num(g, "PlaytimeMinutes"), Last = Time(Str(g, "LastPlayed")) }; Stat x;
            if (Str(g, "Source") == "Steam" && app != "") { int sum = 0; foreach (var acc in steam.Values) if (acc.TryGetValue(app, out x)) { sum += x.Minutes; o.Last = Later(o.Last, x.Last); } if (sum > 0) o.Minutes = sum; }
            string l; if (launches.TryGetValue(id, out l)) o.Last = Later(o.Last, Time(l)); if (log.TryGetValue(id, out x)) { o.Minutes = Math.Max(o.Minutes, x.Minutes); o.Last = Later(o.Last, x.Last); }
            if (o.Minutes > 0 || o.Last != null) r[id] = o;
        }
        var since = DateTime.UtcNow.AddDays(-7); week = sessions.Concat(pending).Where(s => (Time(s.End) ?? DateTime.MinValue) >= since).GroupBy(s => s.Id).Select(g => new KeyValuePair<string, int>(g.Key, g.Sum(s => Math.Max(0, s.Minutes)))).OrderByDescending(g => g.Value).ToList();
        stats = r; dirty = true;
    }
    // Game id and minutes for everything played in the last seven days, most played first.
    static volatile List<KeyValuePair<string, int>> week = new List<KeyValuePair<string, int>>();
    public static string Week() {
        var w = week; int all = w.Sum(x => x.Value); if (all < 1 || !Store.S.HubGames) return ""; var top = Store.Items.Values.FirstOrDefault(i => i.HubId == w[0].Key);
        string t = all < 60 ? all + " min" : all < 600 && all % 60 > 0 ? all / 60 + " h " + all % 60 + " min" : (all / 60) + " h"; return t + " played in the last 7 days" + (top == null ? "" : w.Count == 1 ? ", all " + Store.NameOf(top) : ", mostly " + Store.NameOf(top));
    }
    static DateTime? Later(DateTime? a, DateTime? b) { return a == null ? b : b == null ? a : a.Value >= b.Value ? a : b; }

    static bool Steam() {
        string root = Environment.GetEnvironmentVariable("CURIO_TEST_STEAM"); if (root == null && Native.Win) using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) root = k == null ? null : k.GetValue("SteamPath") as string;
        string ud = string.IsNullOrEmpty(root) ? null : Path.Combine(root, "userdata"); if (ud == null || !Directory.Exists(ud)) return false; bool any = false;
        foreach (string a in Directory.GetDirectories(ud)) {
            string f = Path.Combine(Path.Combine(a, "config"), "localconfig.vdf"); if (!File.Exists(f)) continue; DateTime was; steamStamps.TryGetValue(f, out was); var t = File.GetLastWriteTimeUtc(f); if (t == was) continue;
            int p = 0; string text = ReadShared(f); var apps = Vdf(text, ref p); foreach (string key in new[] { "UserLocalConfigStore", "Software", "Valve", "Steam", "apps" }) { object o = null; if (apps == null || !apps.TryGetValue(key, out o)) { apps = null; break; } apps = o as Dictionary<string, object>; }
            steamStamps[f] = t; if (apps == null) continue; var m = new Dictionary<string, Stat>();
            foreach (var x in apps) { var v = x.Value as Dictionary<string, object>; if (v == null) continue; long sec; long.TryParse(Str(v, "LastPlayed"), out sec); m[x.Key] = new Stat { Minutes = Num(v, "Playtime"), Last = sec > 0 ? new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc).AddSeconds(sec) : (DateTime?)null }; }
            steam[f] = m; any = true;
        }
        return any;
    }
    static Dictionary<string, object> Vdf(string s, ref int p) {
        var r = new Dictionary<string, object>(StringComparer.OrdinalIgnoreCase);
        while (true) { string k = Tok(s, ref p); if (k == null || k == "}") return r; string v = Tok(s, ref p); if (v == null) return r; if (v == "{") r[k.Substring(1)] = Vdf(s, ref p); else r[k.Substring(1)] = v.Substring(1); }
    }
    // Braces come back bare, everything else with a leading marker so a quoted "{" can't be mistaken for one.
    static string Tok(string s, ref int p) {
        while (p < s.Length) { if (char.IsWhiteSpace(s[p])) p++; else if (s[p] == '/' && p + 1 < s.Length && s[p + 1] == '/') while (p < s.Length && s[p] != '\n') p++; else break; }
        if (p >= s.Length) return null; if (s[p] == '{' || s[p] == '}') return s[p++].ToString(); var b = new StringBuilder("="); bool quoted = s[p] == '"'; if (quoted) p++;
        while (p < s.Length && (quoted ? s[p] != '"' : !char.IsWhiteSpace(s[p]) && s[p] != '{' && s[p] != '}')) { if (quoted && s[p] == '\\' && p + 1 < s.Length) p++; b.Append(s[p++]); } if (quoted) p++; return b.ToString();
    }

    // ---------- which game does a running program belong to? ----------
    static readonly HashSet<string> Never = new HashSet<string>(StringComparer.OrdinalIgnoreCase) {
        "steam.exe","steamwebhelper.exe","steamservice.exe","steamerrorreporter.exe","steamerrorreporter64.exe","gameoverlayui.exe","gameoverlayui64.exe","steamsysinfo.exe","epicgameslauncher.exe","epicwebhelper.exe","eosoverlayrenderer-win64-shipping.exe","eosoverlayrenderer-win32-shipping.exe","unitycrashhandler64.exe","unitycrashhandler32.exe","crashpad_handler.exe","crashsender.exe","bugsplat.exe","bssndrpt.exe","bssndrpt64.exe","werfault.exe","unrealcefsubprocess.exe","cefsharp.browsersubprocess.exe","qtwebengineprocess.exe","cefprocess.exe","vgc.exe","vgtray.exe","xigncode.exe","nprotect.exe","riotclientservices.exe","riotclientux.exe","riotclientuxrender.exe","riotclientcrashhandler.exe","hydra.exe","hydralauncher.exe","eadesktop.exe","eabackgroundservice.exe","ealocalhostsvc.exe","link2ea.exe","rockstarservice.exe","socialclubhelper.exe","rockstarerrorhandler.exe","hoyoplay.exe","hyp.exe","gamehub.exe","curio.exe","conhost.exe","cmd.exe","powershell.exe","explorer.exe","uninstall.exe","uninst.exe","redist.exe","oalinst.exe","ue4prereqsetup_x64.exe","ueprereqsetup_x64.exe" };
    static readonly string[] NeverStart = { "unins0", "vc_redist", "vcredist", "crashreport", "crashhandler", "easyanticheat", "beservice", "battleye", "epiconlineservices", "dotnetfx", "ndp4", "physx", "directx", "dxsetup", "dxwebsetup" };
    public static bool Skip(string exe) { if (string.IsNullOrEmpty(exe) || Never.Contains(exe)) return true; string l = exe.ToLowerInvariant(); return NeverStart.Any(x => l.StartsWith(x, StringComparison.Ordinal)); }
    static string Norm(string f) { if (string.IsNullOrEmpty(f)) return null; f = f.Trim().Replace('/', '\\').TrimEnd('\\'); return f.Length < 2 ? null : f + "\\"; }
    static void BuildRoots(string userFile) {
        var no = new HashSet<string>(); Dictionary<string, object> ud = null; try { if (File.Exists(userFile)) ud = Doc(userFile); } catch (Exception) { }
        var broad = new HashSet<string>(StringComparer.OrdinalIgnoreCase); if (Native.Win) foreach (var sf in new[] { Environment.SpecialFolder.UserProfile, Environment.SpecialFolder.Desktop, Environment.SpecialFolder.MyDocuments, Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.Windows, Environment.SpecialFolder.System, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ApplicationData, Environment.SpecialFolder.CommonApplicationData }) { string b = Norm(Environment.GetFolderPath(sf)); if (b != null) { broad.Add(b); if (sf == Environment.SpecialFolder.UserProfile) broad.Add(b + "Downloads\\"); } }
        try { object o; var cfg = Doc(Path.Combine(Path.GetDirectoryName(Games.List), "config.json")); foreach (string key in new[] { "LibraryFolders", "SearchFolders" }) if (cfg != null && cfg.TryGetValue(key, out o) && o is object[]) foreach (var x in (object[])o) { string b = Norm(Environment.ExpandEnvironmentVariables(Convert.ToString(x))); if (b != null) broad.Add(b); } } catch (Exception) { }
        var c = new List<Root>();
        foreach (var g in lib) {
            string id = Str(g, "Id"), exe = Str(g, "Exe"), app = Str(g, "SteamAppId"); if (id == "" || Str(g, "Status") != "installed") continue; object o; bool? on = null;
            if (ud != null && ud.TryGetValue(id, out o) && o is Dictionary<string, object>) { object v; if (((Dictionary<string, object>)o).TryGetValue("play.tracked", out v) && v is bool) on = (bool)v; }
            if (!(on ?? !(app == "431960" || app == "1070560" || app == "228980"))) { no.Add(id); continue; }
            var f = new List<string>(); if (Str(g, "InstallPath") != "") f.Add(Str(g, "InstallPath")); foreach (var p in Rows(g, "Parts")) if (Str(p, "Path") != "") f.Add(Str(p, "Path"));
            if (f.Count == 0 && exe != "" && !Skip(Name(exe))) f.Add(exe.Substring(0, exe.LastIndexOf('\\')));
            foreach (string x in f) { string n = Norm(x); if (n != null && !broad.Contains(n) && n.Split('\\').Length > 2) c.Add(new Root { Path = n, Id = id, Exe = exe }); }
        }
        // A folder holding several other games says nothing about which one is running.
        var hold = new HashSet<string>(c.Where(a => c.Where(b => b.Id != a.Id && b.Path.Length > a.Path.Length && b.Path.StartsWith(a.Path, StringComparison.OrdinalIgnoreCase)).Select(b => b.Id).Distinct().Count() >= 2).Select(a => a.Path), StringComparer.OrdinalIgnoreCase);
        roots = c.Where(a => !hold.Contains(a.Path)).OrderByDescending(a => a.Path.Length).ToList(); untracked = no; matched.Clear();
    }
    static string Name(string p) { return p.Substring(p.LastIndexOf('\\') + 1); }
    static readonly Dictionary<string, string> matched = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
    static string Match(string path) {
        if (string.IsNullOrEmpty(path)) return null; string hit; if (matched.TryGetValue(path, out hit)) return hit; Root best = null;
        if (!Skip(Name(path))) foreach (var r in roots) { if (best != null && r.Path.Length < best.Path.Length) break; if (!path.StartsWith(r.Path, StringComparison.OrdinalIgnoreCase)) continue; if (best == null || !Same(best.Exe, path) && Same(r.Exe, path)) best = r; }
        if (matched.Count > 3000) matched.Clear(); return matched[path] = best == null ? null : best.Id;
    }
    static bool Same(string a, string b) { return a != "" && string.Equals(a, b, StringComparison.OrdinalIgnoreCase); }

    // ---------- running programs ----------
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct PE { public uint Size, Usage, Id; public IntPtr Heap; public uint Module, Threads, Parent; public int Pri; public uint Flags; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string Exe; }
    [DllImport("kernel32", SetLastError = true)] static extern IntPtr CreateToolhelp32Snapshot(uint f, uint id);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool Process32FirstW(IntPtr s, ref PE e);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool Process32NextW(IntPtr s, ref PE e);
    [DllImport("kernel32")] static extern IntPtr OpenProcess(uint a, bool i, int id);
    [DllImport("kernel32", CharSet = CharSet.Unicode)] static extern bool QueryFullProcessImageNameW(IntPtr p, int f, StringBuilder s, ref int n);
    [DllImport("kernel32")] static extern bool GetProcessTimes(IntPtr p, out long c, out long e, out long k, out long u);
    [DllImport("kernel32")] static extern bool CloseHandle(IntPtr h);
    class Seen { public string Exe; public Proc P; }
    static readonly Dictionary<int, Seen> seen = new Dictionary<int, Seen>();
    // Only programs that are new since last time get opened and looked at, so a steady PC costs one short list every five seconds.
    static List<Proc> Procs() {
        var r = new List<Proc>(); if (!Native.Win) return r; IntPtr s = CreateToolhelp32Snapshot(2, 0); if (s == new IntPtr(-1) || s == IntPtr.Zero) return r; var live = new HashSet<int>();
        try {
            var e = new PE { Size = (uint)Marshal.SizeOf(typeof(PE)) }; if (!Process32FirstW(s, ref e)) return r;
            do {
                int id = (int)e.Id; if (id <= 4) continue; live.Add(id); Seen c;
                if (!seen.TryGetValue(id, out c) || c.Exe != e.Exe) {
                    c = new Seen { Exe = e.Exe }; seen[id] = c; if (Skip(e.Exe)) continue; IntPtr h = OpenProcess(0x1000, false, id); if (h == IntPtr.Zero) continue;
                    try { var b = new StringBuilder(1024); int n = 1024; if (QueryFullProcessImageNameW(h, 0, b, ref n)) { long cr, x, k, u; c.P = new Proc { Id = id, Path = b.ToString(), Started = GetProcessTimes(h, out cr, out x, out k, out u) && cr > 0 ? DateTime.FromFileTimeUtc(cr) : DateTime.UtcNow }; } } finally { CloseHandle(h); }
                }
                if (c.P.Path != null) r.Add(c.P);
            } while (Process32NextW(s, ref e));
        } finally { CloseHandle(s); }
        foreach (int d in seen.Keys.Where(x => !live.Contains(x)).ToList()) seen.Remove(d); return r;
    }
}
}
