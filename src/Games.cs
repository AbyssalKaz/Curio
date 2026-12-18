using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web.Script.Serialization;
using System.Windows.Forms;

namespace Curio {
// Reads the game list kept by Game Hub / Sync Game Shortcuts. Curio never writes to that folder.
static class Games {
    public class Entry { public string Id, Name, Status, Url, Exe, Arguments, Icon, InstallPath; }
    public class Library { public List<Entry> Games; }
    static List<Entry> last = new List<Entry>(); static DateTime stamp;

    static string Folder { get { return Environment.GetEnvironmentVariable("CURIO_TEST_HUB") ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "GameShortcutSync"); } }
    public static string List { get { return Path.Combine(Folder, "library.json"); } }
    static string Script { get { return Path.Combine(Folder, "GameShortcutSync.ps1"); } }
    public static bool Available { get { return File.Exists(List); } }

    static List<Entry> Read() {
        try {
            if (!Available) return new List<Entry>(); var t = File.GetLastWriteTimeUtc(List); if (t == stamp) return last;
            string s; using (var f = new FileStream(List, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(f, Encoding.UTF8)) s = r.ReadToEnd();
            var l = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 }.Deserialize<Library>(s);
            if (l != null && l.Games != null) { last = l.Games; stamp = t; }
        } catch (Exception) { }      // caught half-written: keep the previous list, the next change event retries
        return last;
    }

    // "Play Hades 2" and "Hades II" are the same game; so are "RV There Yet" and "RV There Yet?".
    public static string Key(string n) { return string.Concat(Words(n)); }
    public static List<string> Words(string n) {
        n = Regex.Replace(n.ToLowerInvariant(), @"[™®©]", ""); n = Regex.Replace(n, @"^play\s+", "");
        return Regex.Split(n, @"[^\p{L}\p{N}]+").Where(x => x != "").Select(x => { int k = Array.IndexOf(Roman, x); return k > 0 ? (k + 1).ToString() : x; }).ToList();
    }
    static readonly string[] Roman = { "i", "ii", "iii", "iv", "v", "vi", "vii", "viii", "ix", "x", "xi", "xii", "xiii", "xiv", "xv", "xvi" };

    public static void Merge(Dictionary<string, Item> d) {
        var S = Store.S; var list = Read(); var byUrl = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase); var byName = new Dictionary<string, string>();
        foreach (var i in d.Values) { if (i.Shell) continue; if (i.Target != "") byUrl[i.Target] = i.Id; string k = Key(i.Name); if (k != "" && !byName.ContainsKey(k)) byName[k] = i.Id; }
        var held = new HashSet<string>(S.Sets.SelectMany(s => s.Items)); var known = new HashSet<string>(S.KnownGames);
        foreach (var g in list) {
            if (string.IsNullOrEmpty(g.Id) || string.IsNullOrEmpty(g.Name) || g.Status != "installed") continue; string url = g.Url ?? "", exe = g.Exe ?? "", id = "game:" + g.Id, twin = null;
            if (url == "" && (exe == "" || (Native.Win && !File.Exists(exe)))) continue;
            if (url == "" || !byUrl.TryGetValue(url, out twin)) byName.TryGetValue(Key(g.Name), out twin);
            if (twin != null) {
                var tw = d[twin]; if (tw.HubId == "") { tw.HubId = g.Id; if (tw.Exe == "") tw.Exe = exe; if (tw.Folder == "") tw.Folder = g.InstallPath ?? ""; if (tw.Icon == "") tw.Icon = g.Icon ?? ""; }
                // Already on the desktop: show that one shortcut, and let it take over any place this game had.
                if (held.Contains(id)) { if (held.Contains(twin)) foreach (var s in S.Sets) { s.Items.Remove(id); s.Pos.Remove(id); } else App.Swap(id, twin); }
                S.Twins[id] = twin; if (known.Add(id)) S.KnownGames.Add(id); continue;
            }
            // The desktop shortcut was deleted but the game is still installed: keep its place in Curio.
            string was; if (S.Twins.TryGetValue(id, out was)) { if (!d.ContainsKey(was)) App.Swap(was, id); S.Twins.Remove(id); }
            var it = new Item { Id = id, Name = g.Name, Game = true, HubId = g.Id, Target = url, Exe = exe, Args = g.Arguments ?? "", Icon = g.Icon ?? "", Folder = g.InstallPath ?? "" };
            try { if (it.Folder != "" && Directory.Exists(it.Folder)) it.Added = Directory.GetCreationTime(it.Folder); } catch (Exception) { }
            d[id] = it;
            if (known.Add(id)) { S.KnownGames.Add(id); var to = S.Sets.FirstOrDefault(s => s.Id == S.GamesTo); if (to != null && !held.Contains(id)) to.Items.Add(id); }
        }
    }

    // Runs the sync script now, the same way its hourly task does, instead of waiting for the next hour.
    static Process running; 
    public static void Find(Action<int> done) {
        int before = Store.Items.Values.Count(i => i.Game);
        Action<bool> end = ok => { var old = new HashSet<string>(Store.Items.Keys); bool ch = Store.Scan(); int n = Store.Items.Values.Count(i => i.Game && !old.Contains(i.Id)); if (ch) Store.Commit(); if (done != null) done(ok ? Math.Max(n, Store.Items.Values.Count(i => i.Game) - before) : -1); };
        if (!Native.Win || !File.Exists(Script)) { end(!Native.Win); return; }
        if (running != null) { if (done != null) done(-1); return; }
        try {
            running = Process.Start(new ProcessStartInfo("powershell.exe", "-NoProfile -ExecutionPolicy Bypass -File \"" + Script + "\" -Quiet") { UseShellExecute = false, CreateNoWindow = true, WorkingDirectory = Folder });
        } catch (Exception) { running = null; end(false); return; }
        var t = new Timer { Interval = 400 }; var start = DateTime.Now;
        t.Tick += (s, e) => {
            bool over = running.HasExited; if (!over && (DateTime.Now - start).TotalSeconds < 120) return;
            t.Dispose(); bool ok = over && running.ExitCode == 0; running.Dispose(); running = null; end(ok);
        }; t.Start();
    }
}
}
