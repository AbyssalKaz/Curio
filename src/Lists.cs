using System; using System.Collections.Generic; using System.Globalization; using System.IO; using System.IO.Compression; using System.Linq; using System.Text.RegularExpressions; using System.Web.Script.Serialization;
namespace Curio {
// Games that Steam has no achievements for. Goals of their Xbox or PlayStation versions, plus what the games' own saves say has been done.
static class Lists {
    // id | name | what to do | % of players who have it
    const string Val = @"a|Who's next?|Get a kill|99.7
b|And that's how it gets done!|Win a game|90
c|Right between the eyes.|300 headshots|27.7
d|They're super dead!|1,000 headshots|14.4
e|That's going to leave a scar.|Deal 250,000 damage|17.5
f|Looks like I got a little carried away.|Deal 500,000 damage|11.2
g|Time for a field test.|Use 2,000 abilities|13.1
h|Take control.|Use 4,000 abilities|8.1
i|Here comes the party!|Use 125 ultimates|14.7
j|You want to play? Let's play.|Use 300 ultimates|7.9
k|Must I do everything?|Get an ace|27.7
l|Five in, five out.|Win a flawless round|75.9
m|Beep beep beep, enough of that.|Defuse with under a second left|19.6
n|I'm built different.|Win a clutch|58.3
o|I know exactly where you are.|10 kills through walls|34.9
p|Next time we'll use wooden sticks!|Win a thrifty round|23.9";
    const string Xko = @"a|Gotta start somewhere|Win a round in matchmaking|87.1
b|The streak begins|Win a game in matchmaking|81.5
c|Go big or go home|5 ultimates in matchmaking|26.3
d|I can ult all day!|100 ultimates in matchmaking|9
e|Barely broke a sweat|Perfect KO in matchmaking|20.9
f|By the skin of your teeth|Use Break 25 times in matchmaking|41.5
g|Two down, none to go|Double KO in matchmaking|28.6
h|Not a scratch on us|Win 50 rounds with both champions standing|20.1
i|Last one standing|Win 50 rounds with one champion left|22.6
j|Team player|50 assists in matchmaking|52.4
k|Expert of hurt|10 champion mastery levels in total|19.4
l|Black belt, all the stripes|25 champion mastery levels in total|11.1
m|Avert your gaze, puny mortals|50 champion mastery levels in total|7.9
n|Secret star|10 games in private lobbies|29.1
o|Hot new prospect|Get your first rank|26.2
p|Locked in|Win 50 ranked games|10.1
q|The pupil leaves the school|Finish every Basics lesson|44.4";
    const string Pony = @"a|Welcome Fluttershy|Finish the quest of that name|100
b|A Trek To The Woods|Reach the Everfree Forest|46.5
c|Shiny, Shiny Bits|10,000 bits from the Crystal Mine|33.9
d|Botanist|Find the Tree of Harmony|33.1
e|Tirek-Bane|Face Tirek in the Everfree Forest|25.2
f|A Canterlot Outing|Reach Canterlot|40.9
g|The Crown Jewel|Open the Crystal Empire|33.1
h|Crystalline Rescue|Free the pony in the crystal trap|26
i|Challenging a Changeling|Beat Queen Chrysalis in Canterlot|21.3
j|To Where And Back Again|Reach the Changeling Kingdom|35.4
k|Edge of Equestria|Open Klugetown|26.8
l|Full Stable|Own 100 ponies|24.4";
    const string F1 = @"n1|One Night at Freddy's|Finish night 1|95.3
n2|Two Nights at Freddy's|Finish night 2|72.2
n3|Three Nights at Freddy's|Finish night 3|62.3
n4|Four Nights at Freddy's|Finish night 4|45.9
n5|Five Nights at Freddy's|Finish night 5|31.4
n6|Overtime|Finish night 6|23
n7|No Tampering|Custom night at full difficulty|12.4
x|No Running|Foxy never gets out on night 4|23
y|No Laughing|Freddy never reaches cameras 4A or 4B on night 5|21.4
z|No Hiding|Get jumpscared|91";
    const string F2 = @"n1|One Night at Freddy's|Finish night 1|84.5
n2|Two Nights at Freddy's|Finish night 2|51.4
n3|Three Nights at Freddy's|Finish night 3|41
n4|Four Nights at Freddy's|Finish night 4|35.8
n5|Five Nights at Freddy's|Finish night 5|32.2
n6|You Stayed|Finish night 6|26.9
n7|You Tampered|Custom night at full difficulty|22.6
x|You Tried|Try to save them|19.5
y|You Soothed|Music box above half for all of night 4|26
z|You Failed|Get jumpscared|88";
    const string F3 = @"n1|One Night at Freddy's|Finish night 1|99.8
n2|Two Nights at Freddy's|Finish night 2|46.5
n3|Three Nights at Freddy's|Finish night 3|23.1
n4|Four Nights at Freddy's|Finish night 4|15.3
n5|Five Nights at Freddy's|Finish night 5|11
n6|Nightmare|Finish Nightmare|5.6
n8|Aggressive Nightmare|Finish Nightmare in aggressive mode|2.2
x|Trapped|Get caught by Springtrap|77.8
y|The End|See the bad ending|9.7
n7|True End|Free the souls|5.9";
    const string F4 = @"n1|One Night at Freddy's|Finish night 1|100
n2|Two Nights at Freddy's|Finish night 2|24.5
n3|Three Nights at Freddy's|Finish night 3|13.5
n4|Four Nights at Freddy's|Finish night 4|10.4
n5|Five Nights at Freddy's|Finish night 5|8.8
n6|6th Night|Finish night 6|6.6
n7|Nightmare|Finish Nightmare|4.1
n8|20/20/20/20|Finish 20/20/20/20 mode|2.4
x|""Fun""|Win every minigame|2.3
z|Too Bad|Fail to listen carefully|2.3";
    const string Sl = @"n1|Controlled Shock|Finish night 1|100
n2|Breaker Room|Finish night 2|64.5
n3|Parts and Service|Finish night 3|42.1
n4|Spring Lock Maintenance|Finish night 4|14.6
v|Look Like You|Follow the instructions too closely|13.1
w|Exotic Butters|Survive until morning|5.9
x|Ice Cream|Last only a moment|11.6
y|You Won't Die|Don't die|4.2
z|Fazbear's Fright|Reach ""I'm going to come find you""|2.9
q|Meet The Cast|Meet the whole cast|3.5";
    static readonly string[][] All = { new[] { "valorant", "Xbox", Val, "" }, new[] { "2xko", "Xbox", Xko, "" }, new[] { "mylittleponymagicprincess", "Windows", Pony, "" }, new[] { "fivenightsatfreddys", "PlayStation", F1, "freddy" }, new[] { "fivenightsatfreddys2", "Xbox", F2, "freddy2" }, new[] { "fivenightsatfreddys3", "Xbox", F3, "freddy3" }, new[] { "fivenightsatfreddys4", "Xbox", F4, "fn4" }, new[] { "fivenightsatfreddyssisterlocation", "Xbox", Sl, "sl" } };
    static string[] Of(string name) { string k = Games.Key(name); return All.FirstOrDefault(x => x[0] == k); }
    public static bool Has(string name) { return Of(name) != null || Craft(name); }
    static bool Craft(string name) { return Games.Key(name) == "minecraft"; }
    // Everything whose change should make the game be read again.
    public static string Stamp(string name) { var o = Of(name); if (o != null) { string f = o[3] == "" ? "" : Path.Combine(AppData, "MMFApplications", o[3]); return o[0] + (f != "" && File.Exists(f) ? File.GetLastWriteTimeUtc(f).Ticks.ToString() : ""); } return Craft(name) ? string.Join("|", Worlds().Select(w => w + File.GetLastWriteTimeUtc(w).Ticks).ToArray()) + Jar() : ""; }
    public static bool Fill(string name, Trophy.Found f) {
        var o = Of(name); if (o != null) { f.List = Parse(o[2]); f.From = o[1]; if (o[3] != "") { string s = Path.Combine(AppData, "MMFApplications", o[3]); if (File.Exists(s)) { Nights(o[3], File.ReadAllText(s), f.Got); f.Saves = true; } } return true; }
        if (!Craft(name)) return false; f.List = Advancements(); if (f.List.Count == 0) return false; foreach (string w in Worlds()) foreach (var d in Done(w)) { long t; if (!f.Got.TryGetValue(d.Key, out t) || d.Value > 0 && d.Value < t) f.Got[d.Key] = d.Value; } foreach (string id in f.Got.Keys.Where(k => !f.List.Any(a => a.Id == k)).ToList()) f.Got.Remove(id); f.From = "Minecraft"; f.Saves = true; return true;
    }
    static List<Trophy.Ach> Parse(string t) { return t.Split('\n').Select(l => l.Trim().Split('|')).Select(p => new Trophy.Ach { Id = p[0], Name = p[1], Desc = p[2], Rare = float.Parse(p[3], CultureInfo.InvariantCulture) }).ToList(); }
    static string Root { get { return Environment.GetEnvironmentVariable("CURIO_TEST_SAVES"); } }
    static string AppData { get { return Root != null ? Path.Combine(Root, "AppData") : Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData); } }
    static string Profile { get { return Root != null ? Path.Combine(Root, "Profile") : Environment.GetFolderPath(Environment.SpecialFolder.UserProfile); } }

    // These saves hold the night to play next, and a flag for each big finish.
    public static void Nights(string file, string text, Dictionary<string, long> got) {
        var v = new Dictionary<string, int>(); foreach (Match m in Regex.Matches(text, @"(?m)^\s*(\w+)\s*=\s*(\d+)")) v[m.Groups[1].Value.ToLowerInvariant()] = int.Parse(m.Groups[2].Value.Substring(0, Math.Min(6, m.Groups[2].Value.Length))); Func<string, int> n = k => { int x; return v.TryGetValue(k, out x) ? x : 0; };
        int next = n(file == "fn4" ? "night" : file == "sl" ? "current" : "level"), most = file == "sl" ? 4 : 5; if (n(file == "fn4" ? "beat5" : "beatgame") == 1) next = 6; for (int k = 1; k <= Math.Min(most, next - 1); k++) got["n" + k] = 0; if (file == "sl") return;
        if (n("beat6") == 1) got["n6"] = 0; if (file == "freddy3") { if (n("goodend") == 1) got["n7"] = 0; if (n("4thstar") == 1) got["n8"] = 0; } else { if (n("beat7") == 1) got["n7"] = 0; if (file == "fn4" && n("beat8") == 1) got["n8"] = 0; }
    }

    // ---------- Minecraft: the list comes out of the installed game, progress out of every world in every launcher ----------
    static readonly JavaScriptSerializer Js = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 };
    static string[] Dirs(string d) { try { return Directory.Exists(d) ? Directory.GetDirectories(d) : new string[0]; } catch (Exception) { return new string[0]; } }
    static string Jar() {
        var l = new List<FileInfo>(); foreach (string r in new[] { Path.Combine(AppData, ".minecraft", "versions"), Path.Combine(AppData, "ModrinthApp", "meta", "versions"), Path.Combine(Profile, "curseforge", "minecraft", "Install", "versions") }) foreach (string d in Dirs(r)) { string f = Path.Combine(d, Path.GetFileName(d) + ".jar"); if (File.Exists(f)) l.Add(new FileInfo(f)); }
        var b = l.Where(f => f.Length > (Root != null ? 0 : 5000000)).OrderByDescending(f => Regex.IsMatch(f.Name, @"^\d+\.\d+(\.\d+)?\.jar$")).ThenByDescending(f => f.LastWriteTimeUtc).FirstOrDefault(); return b == null ? "" : b.FullName;
    }
    static string jarRead; static List<Trophy.Ach> jarList = new List<Trophy.Ach>();
    static string Said(object o, Dictionary<string, object> lang) { if (o is string) return (string)o; var d = o as Dictionary<string, object>; object k, v; if (d == null) return ""; if (d.TryGetValue("translate", out k) && k is string) return lang.TryGetValue((string)k, out v) ? Convert.ToString(v) : d.TryGetValue("fallback", out v) ? Convert.ToString(v) : ""; return d.TryGetValue("text", out v) ? Convert.ToString(v) : ""; }
    static List<Trophy.Ach> Advancements() {
        string j = Jar(); if (j == "") return new List<Trophy.Ach>(); if (j == jarRead) return jarList; var l = new List<Trophy.Ach>();
        using (var s = new FileStream(j, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var z = new ZipArchive(s, ZipArchiveMode.Read)) {
            Func<ZipArchiveEntry, Dictionary<string, object>> read = e => { using (var r = new StreamReader(e.Open(), System.Text.Encoding.UTF8)) return Js.DeserializeObject(r.ReadToEnd()) as Dictionary<string, object>; }; var le = z.GetEntry("assets/minecraft/lang/en_us.json"); var lang = le == null ? new Dictionary<string, object>() : read(le);
            foreach (var e in z.Entries) { var m = Regex.Match(e.FullName, @"^data/minecraft/advancements?/((?!recipes/).+)\.json$"); if (!m.Success) continue; object dp; var d = read(e); if (d == null || !d.TryGetValue("display", out dp)) continue; var q = dp as Dictionary<string, object>; object t, ds, h; if (q == null || !q.TryGetValue("title", out t)) continue; q.TryGetValue("description", out ds); q.TryGetValue("hidden", out h); string nm = Said(t, lang); l.Add(new Trophy.Ach { Id = "minecraft:" + m.Groups[1].Value, Name = nm == "" ? m.Groups[1].Value : nm, Desc = Said(ds, lang), Hidden = h is bool && (bool)h }); }
        } jarRead = j; return jarList = l;
    }
    static DateTime worldsAt; static List<string> worlds = new List<string>();
    static List<string> Worlds() {
        if (DateTime.UtcNow - worldsAt < TimeSpan.FromSeconds(20)) return worlds; var l = new List<string>(); var homes = new List<string> { Path.Combine(AppData, ".minecraft") }; homes.AddRange(Dirs(Path.Combine(AppData, "ModrinthApp", "profiles"))); homes.AddRange(Dirs(Path.Combine(Profile, "curseforge", "minecraft", "Instances")));
        foreach (string h in homes) foreach (string w in Dirs(Path.Combine(h, "saves"))) foreach (string a in new[] { Path.Combine(w, "advancements"), Path.Combine(w, "players", "advancements") }) try { if (Directory.Exists(a)) l.AddRange(Directory.GetFiles(a, "*.json")); } catch (Exception) { } worldsAt = DateTime.UtcNow; return worlds = l;
    }
    static readonly Dictionary<string, KeyValuePair<long, Dictionary<string, long>>> doneIn = new Dictionary<string, KeyValuePair<long, Dictionary<string, long>>>();
    static Dictionary<string, long> Done(string f) {
        KeyValuePair<long, Dictionary<string, long>> c; long t = File.GetLastWriteTimeUtc(f).Ticks; if (doneIn.TryGetValue(f, out c) && c.Key == t) return c.Value; var r = new Dictionary<string, long>(); if (new FileInfo(f).Length > 12000000) return r;
        try { string s; using (var fs = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var sr = new StreamReader(fs)) s = sr.ReadToEnd(); var d = Js.DeserializeObject(s) as Dictionary<string, object>; if (d != null) foreach (var x in d) { if (!x.Key.StartsWith("minecraft:") || x.Key.StartsWith("minecraft:recipes/")) continue; var v = x.Value as Dictionary<string, object>; object o, cr; if (v == null || !v.TryGetValue("done", out o) || !(o is bool) || !(bool)o) continue; long at = 0; DateTime w; if (v.TryGetValue("criteria", out cr) && cr is Dictionary<string, object>) foreach (var q in ((Dictionary<string, object>)cr).Values) if (DateTime.TryParse(Convert.ToString(q), CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal, out w)) at = Math.Max(at, (long)(w - new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc)).TotalSeconds); r[x.Key] = at; } doneIn[f] = new KeyValuePair<long, Dictionary<string, long>>(t, r); } catch (Exception) { if (c.Value != null) return c.Value; } return r;
    }

    // ---------- is this the same game? ----------
    static readonly HashSet<string> Noise = new HashSet<string>("td hd edition deluxe complete definitive ultimate gold goty game of the year legacy enhanced remastered remaster pc a an special standard digital directors cut online".Split(' ')), Not = new HashSet<string>("demo playtest soundtrack ost pack dlc bundle beta artbook trailer server prologue teaser sdk editor".Split(' '));
    // 2: same name. 1: same name apart from words like "TD" or "Enhanced", or a number in the middle. A number on the end is a sequel, so it never passes.
    public static int Same(string want, string cand) {
        if (Games.Key(want) == Games.Key(cand)) return 2; var w = Games.Words(want); var c = Games.Words(cand); if (w.Count == 0 || c.Any(x => Not.Contains(x) && !w.Contains(x)) || w.Any(x => Not.Contains(x) && !c.Contains(x))) return 0;
        return Within(w, c) || Within(c, w) && c.Count > 1 ? 1 : 0;
    }
    static bool Within(List<string> small, List<string> big) { int k = 0; foreach (string x in big) { if (k < small.Count && x == small[k]) { k++; continue; } bool mid = k > 0 && k < small.Count; if (Noise.Contains(x) || mid && Regex.IsMatch(x, @"^\d{1,2}$")) continue; return false; } return k == small.Count; }
    public static string Clean(string n) {
        n = Regex.Replace(n, @"\[[^\]]*\]|\((?:19|20)\d\d\)", " "); n = Regex.Replace(n, @"(?i)[-_. ]*(steamrip(\.com)?|fitgirl( repack)?|dodi( repack)?|elamigos|onlinefix|online-fix(\.me)?|p2p|repack)\b", " "); n = Regex.Replace(n, @"(?i)[-_. ]+(build[-_. ]*\d+|v?\d+(\.\d+)+\w*|v\d+\w*).*$", " "); n = Regex.Replace(n, @"[-_.]", " ");
        n = Regex.Replace(n, @"(?<=[a-z])(?=[A-Z])|(?<=[A-Za-z]{3})(?=\d)|(?<=\d)(?=[A-Z][a-z])", " "); n = Regex.Replace(n, @"(?i)\bfnaf\b", "Five Nights at Freddy's"); n = Regex.Replace(n, @"(?i)\bsotm\b", "Secret of the Mimic"); n = Regex.Replace(n, @"(?i)\s+(version|launcher)\s*$", ""); return Regex.Replace(Regex.Replace(n, "[™®©]", ""), @"\s+", " ").Trim();
    }
    static readonly HashSet<string> Dull = new HashSet<string>("game games bin binaries win64 win32 windows x64 x86 ship content live downloads pirate rpg launcher app release build data".Split(' '));
    // Names to try, best first: the title, then the folders it sits in, then the program file.
    public static List<string> Names(string title, string folder, string exe) {
        var l = new List<string> { Clean(title) }; string root = (folder ?? "").Replace('/', '\\').TrimEnd('\\'), e = (exe ?? "").Replace('/', '\\'); if (root != "") { if (e.StartsWith(root + "\\", StringComparison.OrdinalIgnoreCase)) { var p = e.Substring(root.Length + 1).Split('\\'); for (int k = 0; k < p.Length - 1 && k < 3; k++) l.Add(Clean(p[k])); } l.Add(Clean(root.Substring(root.LastIndexOf('\\') + 1))); } if (e != "") l.Add(Clean(Regex.Replace(e.Substring(e.LastIndexOf('\\') + 1), @"(?i)\.exe$", "")));
        return l.Where(x => x.Length > 3 && !Dull.Contains(x.ToLowerInvariant().Replace(" ", ""))).GroupBy(Games.Key).Select(g => g.First()).Where((x, k) => k == 0 || x.Contains(" ") || Games.Key(x).Length > 6).Take(4).ToList();
    }
    public static string Sure(string title) { return Games.Key(title) == "rocketleague" ? "252950" : ""; }      // left Steam's shop, so a search no longer finds it
}
}
