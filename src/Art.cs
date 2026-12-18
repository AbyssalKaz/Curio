using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using System.Net;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

namespace Curio {
// Game art. Looks in Game Hub's, Steam's and Hydra's folders on this PC first; goes online only for what none of them has.
static class Art {
    class Got { public string File = "", At = ""; }
    class Entry { public string App, Name; }
    static readonly JavaScriptSerializer Js = new JavaScriptSerializer { MaxJsonLength = 64 * 1024 * 1024 }; static readonly object gate = new object();
    static string Hub { get { return Path.Combine(Path.GetDirectoryName(Games.List), "Hub", "cache"); } }
    static string Mine(string sub) { string d = Path.Combine(Store.Dir, sub); Directory.CreateDirectory(d); return d; }
    static string Key(string n) { return Regex.Replace((n ?? "").ToLowerInvariant(), @"[^\p{L}\p{Nd}]", ""); }
    static string Hash(string s) { using (var m = MD5.Create()) return BitConverter.ToString(m.ComputeHash(Encoding.UTF8.GetBytes(s.ToLowerInvariant())), 0, 8).Replace("-", "").ToLowerInvariant(); }
    static Dictionary<string, object> Doc(string f) { try { using (var s = new FileStream(f, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete)) using (var r = new StreamReader(s, Encoding.UTF8)) return Js.DeserializeObject(r.ReadToEnd()) as Dictionary<string, object>; } catch (Exception) { return null; } }
    static object At(object d, params string[] path) { foreach (string p in path) { var m = d as Dictionary<string, object>; object o; if (m == null || !m.TryGetValue(p, out o)) return null; d = o; } return d; }
    static string Str(object d, params string[] path) { object o = At(d, path); return o == null ? "" : Convert.ToString(o, System.Globalization.CultureInfo.InvariantCulture); }
    static int Num(object d, string k) { int n; return int.TryParse(Str(d, k), out n) ? n : 0; }
    static List<Dictionary<string, object>> Rows(object o) { var a = o as object[]; return a == null ? new List<Dictionary<string, object>>() : a.OfType<Dictionary<string, object>>().ToList(); }

    // ---------- what Game Hub already knows ----------
    static Dictionary<string, object> index; static Dictionary<string, Entry> games = new Dictionary<string, Entry>(); static DateTime indexAt, gamesAt;
    static void Fresh() {
        lock (gate) {
            string f = Path.Combine(Hub, "art.json"); if (File.Exists(f)) { var t = File.GetLastWriteTimeUtc(f); if (t != indexAt) { var d = Doc(f); if (d != null) { index = d; indexAt = t; } } }
            if (File.Exists(Games.List)) { var t = File.GetLastWriteTimeUtc(Games.List); if (t != gamesAt) { var d = Doc(Games.List); if (d != null) { var n = new Dictionary<string, Entry>(); foreach (var g in Rows(At(d, "Games"))) n[Str(g, "Id")] = new Entry { App = Str(g, "SteamAppId"), Name = Str(g, "Name") }; games = n; gamesAt = t; } } }
        }
    }
    static string App(Item i) { Entry e; if (i.HubId == "" || !games.TryGetValue(i.HubId, out e)) return ""; return e.App != "" ? e.App : Str(index, "Lookups", Key(e.Name), "AppId"); }
    static string Title(Item i) { Entry e; return i.HubId != "" && games.TryGetValue(i.HubId, out e) ? e.Name : i.Name; }
    static string steam; public static string SteamRoot { get { return SteamArt == "" ? "" : Path.GetDirectoryName(Path.GetDirectoryName(SteamArt)); } } static string SteamArt { get { if (steam == null) { string r = Environment.GetEnvironmentVariable("CURIO_TEST_STEAM"); if (r == null && Native.Win) try { using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam")) r = k == null ? null : k.GetValue("SteamPath") as string; } catch (Exception) { } steam = string.IsNullOrEmpty(r) ? "" : Path.Combine(Path.Combine(r.Replace('/', Path.DirectorySeparatorChar), "appcache"), "librarycache"); } return steam; } }
    // Files that might hold this art, best first. The person's own choices in Game Hub always win.
    static IEnumerable<string> Local(Item i, string kind) {
        Fresh(); string mine = Own(i, kind); if (mine != "" && mine != "-") yield return mine; string art = Path.Combine(Path.Combine(Hub, "public"), "art"), app = App(i); var rel = new List<string>(); if (i.HubId == "") yield break;
        rel.Add(Str(index, "Overrides", i.HubId, kind.ToLowerInvariant())); if (app != "") rel.Add(Str(index, "Items", "steam:" + app, kind)); rel.Add(Str(index, "Items", i.HubId, kind));
        foreach (string r in rel) if (r != "") { string f = Path.Combine(art, r.Replace('\\', Path.DirectorySeparatorChar)); if (File.Exists(f)) yield return f; }
        if (app == "") yield break; string dir = SteamArt == "" ? "" : Path.Combine(SteamArt, app); string[] names = kind == "Hero" ? new[] { "library_hero_2x.jpg", "library_hero.jpg" } : kind == "Logo" ? new[] { "logo_2x.png", "logo.png" } : kind == "Cover" ? new[] { "library_600x900_2x.jpg", "library_600x900.jpg", "library_capsule.jpg" } : new[] { "header.jpg", "library_header.jpg" };
        if (dir != "" && Directory.Exists(dir)) { string[] all; try { all = Directory.GetFiles(dir, kind == "Logo" ? "*.png" : "*.jpg", SearchOption.AllDirectories); } catch (Exception) { all = new string[0]; } foreach (string n in names) foreach (string f in all) if (string.Equals(Path.GetFileName(f), n, StringComparison.OrdinalIgnoreCase)) yield return f; }
        string hy = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "hydralauncher", "Assets", "steam-" + app, kind == "Hero" ? "hero.jpg" : kind == "Logo" ? "logo.png" : kind == "Cover" ? "cover.jpg" : "library.jpg"); if (File.Exists(hy)) yield return hy;
    }
    static Bitmap Open(string f) { try { using (var m = new MemoryStream(File.ReadAllBytes(f))) using (var b = new Bitmap(m)) return b.Width < 16 || b.Height < 16 ? null : new Bitmap(b); } catch (Exception) { return null; } }
    static Bitmap First(IEnumerable<string> files) { foreach (string f in files) { var b = Open(f); if (b != null) return b; } return null; }

    // ---------- the banner ----------
    static readonly List<KeyValuePair<string, Bitmap>> recent = new List<KeyValuePair<string, Bitmap>>();
    public static void ForgetBanners() { lock (recent) recent.Clear(); }
    public static Bitmap Banner(Item i, int sw, int sh) {
        string key = i.Id + "|" + sw + "x" + sh + "|" + Store.S.BannerStrength + Store.S.BannerLogo; lock (recent) { int k = recent.FindIndex(x => x.Key == key); if (k >= 0) { var hit = recent[k]; recent.RemoveAt(k); recent.Add(hit); return hit.Value; } }
        int w = (int)(sw * .86f), h = Math.Min((int)(w / 2.1f), (int)(sh * .8f)); var src = First(Local(i, "Hero")); bool soft = false;
        if (src == null && i.HubId != "" && Store.S.OnlineArt) src = OnlineArt(i, "Hero"); if (src == null) src = First(Local(i, "Header")); if (src == null) { src = Icons.Copy(i.Id); soft = true; } if (src == null) return null;
        Bitmap b; using (src) b = Fade(soft ? Glow(src) : src, w, h, soft ? .75f : 1f); if (Store.S.BannerLogo) try { Title(b, i, sw, sh); } catch (ExternalException) { } lock (recent) { recent.Add(new KeyValuePair<string, Bitmap>(key, b)); if (recent.Count > 8) recent.RemoveAt(0); } return b;
    }
    // The person's own logo or background for this game. "-" means: no logo, please.
    public static string Own(Item i, string kind) { var d = kind == "Hero" ? Store.S.Heroes : kind == "Logo" ? Store.S.Logos : null; string f; return d != null && d.TryGetValue(Trophy.Key(i), out f) && (f == "-" || File.Exists(f)) ? f : ""; }
    public static void SetOwn(Item i, string kind, string file) { var n = new Dictionary<string, string>(kind == "Hero" ? Store.S.Heroes : Store.S.Logos); if (file == null) n.Remove(Trophy.Key(i)); else n[Trophy.Key(i)] = file; if (kind == "Hero") Store.S.Heroes = n; else Store.S.Logos = n; ForgetBanners(); Store.Commit(); }
    // Puts the game's logo, or its name when it has none, in the very corner. Its place is kept in Tag, so icons there can step back.
    static void Title(Bitmap b, Item i, int sw, int sh) {
        if (Own(i, "Logo") == "-") return; var logo = First(Local(i, "Logo")); if (logo == null && i.HubId != "" && Store.S.OnlineArt) logo = OnlineArt(i, "Logo"); if (logo == null && !Trophy.Is(i)) return; float k = Math.Min(sw / 1920f, sh / 1080f), x = 26 * k, y = 20 * k;
        using (var g = Graphics.FromImage(b)) {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.AntiAlias; RectangleF r; Rectangle cut = Rectangle.Empty; string name = Store.NameOf(i); Font f = null;
            try {
                if (logo != null) { cut = Icons.Content(logo); if (cut.Width < 4 || cut.Height < 4) cut = new Rectangle(0, 0, logo.Width, logo.Height); float z = Math.Min(430 * k / cut.Width, 170 * k / cut.Height); r = new RectangleF(x, y, cut.Width * z, cut.Height * z); }
                else { f = new Font(Ui.F(name, 20, true, true).FontFamily, Math.Max(8, 50 * k), FontStyle.Bold, GraphicsUnit.Pixel); var m = g.MeasureString(name, f, (int)(620 * k)); r = new RectangleF(x - 4 * k, y, Math.Min(m.Width, 620 * k), Math.Min(m.Height, 190 * k)); }
                // Shade behind it, so it reads on bright artwork too.
                using (var p = new GraphicsPath()) { var q = new RectangleF(r.X - r.Width * .75f, r.Y - r.Height * 1.1f, r.Width * 2.4f, r.Height * 3.2f); p.AddEllipse(q); using (var sh1 = new PathGradientBrush(p) { CenterPoint = new PointF(r.X + r.Width * .42f, r.Y + r.Height * .5f), CenterColor = Color.FromArgb(150, 0, 0, 0), SurroundColors = new[] { Color.FromArgb(0, 0, 0, 0) } }) g.FillPath(sh1, p); }
                if (logo != null) {
                    using (var ia = new ImageAttributes()) { var m = new ColorMatrix(new[] { new float[5], new float[5], new float[5], new[] { 0, 0, 0, .17f, 0 }, new float[] { 0, 0, 0, 0, 1 } }); ia.SetColorMatrix(m); float o = Math.Max(1, 2.2f * k); foreach (var d in new[] { new PointF(-o, 0), new PointF(o, 0), new PointF(0, -o), new PointF(0, o), new PointF(o, o * 1.6f), new PointF(-o, o * 1.6f) }) g.DrawImage(logo, new[] { new PointF(r.X + d.X, r.Y + d.Y), new PointF(r.Right + d.X, r.Y + d.Y), new PointF(r.X + d.X, r.Bottom + d.Y) }, cut, GraphicsUnit.Pixel, ia); }
                    g.DrawImage(logo, r, cut, GraphicsUnit.Pixel);
                } else using (var sf = new StringFormat { Trimming = StringTrimming.EllipsisWord }) { using (var br = new SolidBrush(Color.FromArgb(90, 0, 0, 0))) g.DrawString(name, f, br, new RectangleF(r.X + 2 * k, r.Y + 3 * k, 620 * k, 190 * k), sf); g.DrawString(name, f, Brushes.White, new RectangleF(r.X, r.Y, 620 * k, 190 * k), sf); }
                b.Tag = r;
            } finally { if (logo != null) logo.Dispose(); if (f != null) f.Dispose(); }
        }
    }
    // Apps without any banner get a soft wash of their own icon's colours.
    static Bitmap Glow(Bitmap icon) { var o = new Bitmap(250, 100, PixelFormat.Format32bppRgb); using (var g = Graphics.FromImage(o)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.Clear(Ui.Side); g.DrawImage(icon, new Rectangle(-30, -90, 270, 270)); } return Glass.Soften(o, 11); }
    // Strongest in the corner, gone by the far edge of the quarter-ellipse.
    static Bitmap Fade(Bitmap src, int w, int h, float most) {
        var o = new Bitmap(w, h, PixelFormat.Format32bppPArgb); float k = Math.Max(w / (float)src.Width, h / (float)src.Height), dw = src.Width * k, dh = src.Height * k;
        using (var g = Graphics.FromImage(o)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(src, new RectangleF((w - dw) * .6f, (h - dh) * .3f, dw, dh)); }
        var d = o.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadWrite, PixelFormat.Format32bppPArgb); var px = new int[w * h]; Marshal.Copy(d.Scan0, px, 0, px.Length); float top = most * (.3f + .7f * Store.S.BannerStrength / 100f);
        for (int y = 0; y < h; y++) { float fy = y / (float)h; fy *= fy; for (int x = 0; x < w; x++) { float fx = x / (float)w, t = ((float)Math.Sqrt(fx * fx + fy) - .5f) / .5f; t = t < 0 ? 0 : t > 1 ? 1 : t; float a = top * (1 - t * t * (3 - 2 * t)); int p = px[y * w + x]; float l = .3f * ((p >> 16) & 255) + .59f * ((p >> 8) & 255) + .11f * (p & 255), m = l > 165 ? (165 + (l - 165) * .35f) / l * a : a;      // pale art is toned down so icon names stay readable on it
                px[y * w + x] = (int)(((p >> 24) & 255) * a) << 24 | (int)(((p >> 16) & 255) * m) << 16 | (int)(((p >> 8) & 255) * m) << 8 | (int)((p & 255) * m); } }
        Marshal.Copy(px, 0, d.Scan0, px.Length); o.UnlockBits(d); return o;
    }

    // ---------- online ----------
    static readonly string Test = Environment.GetEnvironmentVariable("CURIO_TEST_NET");
    static readonly string Grid = Test != null ? Test + "grid/" : "https://www.steamgriddb.com/api/v2/", Shop = Test != null ? Test + "store/" : "https://store.steampowered.com/api/storesearch/", Cdn = Test != null ? Test + "cdn/" : "https://shared.akamai.steamstatic.com/store_item_assets/steam/apps/";
    static bool refused;
    // Game Hub's own SteamGridDB key, read when needed and kept nowhere else.
    static string GridKey { get { return refused ? "" : Str(Doc(Path.Combine(Hub, "state.json")), "SteamGridDbKey").Trim(); } }
    public static bool HasKey { get { return GridKey != ""; } }
    public static readonly string Community = Test != null ? Test + "community/" : "https://steamcommunity.com/", Api = Test != null ? Test + "api/" : "https://api.steampowered.com/", Pics = Test != null ? Test + "cdn/" : "https://cdn.akamai.steamstatic.com/steamcommunity/public/images/apps/";
    public static bool Testing { get { return Test != null; } }
    public static string Number(Item i) { Fresh(); return App(i); }
    public static string TitleOf(Item i) { Fresh(); return Title(i); }
    public static List<KeyValuePair<string, string>> Shops(string name) { return Rows(At(Ask(Shop + "?l=english&cc=US&term=" + Uri.EscapeDataString(name), null), "items")).Select(x => new KeyValuePair<string, string>(Str(x, "id"), Str(x, "name"))).ToList(); }
    [ThreadStatic] public static int Code;      // what the last site answered: 200, an error number, or 0
    public static byte[] Get(string url, string key) {
        Code = 0; var u = new Uri(url); string host = u.Host.ToLowerInvariant(); if (Test == null && (u.Scheme != "https" || !(host == "steamcommunity.com" || host == "steamgriddb.com" || host.EndsWith(".steamgriddb.com") || host.EndsWith(".steampowered.com") || host.EndsWith(".steamstatic.com")))) return null;
        ServicePointManager.SecurityProtocol |= (SecurityProtocolType)3072; var q = (HttpWebRequest)WebRequest.Create(u); q.Timeout = q.ReadWriteTimeout = 15000; q.UserAgent = "Curio/2.3"; q.AllowAutoRedirect = key == null; if (key != null) q.Headers["Authorization"] = "Bearer " + key;
        try { using (var r = (HttpWebResponse)q.GetResponse()) using (var s = Noted(r).GetResponseStream()) using (var m = new MemoryStream()) { var b = new byte[65536]; int n; while ((n = s.Read(b, 0, b.Length)) > 0) { m.Write(b, 0, n); if (m.Length > 15 * 1024 * 1024) return null; } return m.ToArray(); } }
        catch (WebException e) { var r = e.Response as HttpWebResponse; if (r == null) throw; using (r) { Code = (int)r.StatusCode; if (r.StatusCode == HttpStatusCode.Unauthorized && key != null) refused = true; return null; } }
    }
    static HttpWebResponse Noted(HttpWebResponse r) { Code = (int)r.StatusCode; return r; }
    static Dictionary<string, object> Ask(string url, string key) { var b = Get(url, key); return b == null ? null : Js.DeserializeObject(Encoding.UTF8.GetString(b)) as Dictionary<string, object>; }
    // Steam number when known, otherwise a name search. Automatic picks insist on an exact name so nothing gets a stranger's art.
    static List<Dictionary<string, object>> GridArt(string what, string app, string name, bool exact, string filter) {
        string k = GridKey; var none = new List<Dictionary<string, object>>(); if (k == "") return none;
        if (app != "") { var r = Rows(At(Ask(Grid + what + "/steam/" + app + "?types=static&nsfw=false" + filter, k), "data")); if (r.Count > 0) return r; }
        var hits = Rows(At(Ask(Grid + "search/autocomplete/" + Uri.EscapeDataString(name), k), "data")); if (exact) hits = hits.Where(x => Key(Str(x, "name")) == Key(name)).ToList(); var all = new List<Dictionary<string, object>>();
        foreach (var x in hits.Take(exact ? 1 : 2)) all.AddRange(Rows(At(Ask(Grid + what + "/game/" + Str(x, "id") + "?types=static&nsfw=false" + filter, k), "data"))); return all;
    }
    static bool Due(string f) { return !File.Exists(f) || DateTime.UtcNow - File.GetLastWriteTimeUtc(f) > TimeSpan.FromDays(7); }
    static Bitmap OnlineArt(Item i, string kind) {
        bool logo = kind == "Logo"; string f = Path.Combine(Mine("banners"), Hash(i.HubId) + (logo ? "-logo.img" : ".img")), miss = f + ".none"; if (File.Exists(f)) return Open(f); if (!Due(miss)) return null; string app = App(i);
        try {
            byte[] b = app == "" ? null : Get(Cdn + app + (logo ? "/logo.png" : "/library_hero.jpg"), null); if (b == null) { var h = GridArt(logo ? "logos" : "heroes", app, Title(i), true, logo ? "&mimes=image/png" : "&mimes=image/png,image/jpeg").FirstOrDefault(); if (h != null) b = Get(Str(h, "url"), null); }
            if (b != null) { File.WriteAllBytes(f, b); var o = Open(f); if (o != null) return o; File.Delete(f); } File.WriteAllText(miss, "");
        } catch (WebException) { } catch (IOException) { } catch (ArgumentException) { } catch (InvalidOperationException) { } return null;      // offline: try again next time
    }

    // ---------- better icons ----------
    static Dictionary<string, Got> found; static readonly Queue<Item> wanted = new Queue<Item>(); static readonly HashSet<string> asked = new HashSet<string>(); static Thread worker;
    static string FoundFile { get { return Path.Combine(Mine("icons"), "found.json"); } }
    static Dictionary<string, Got> Found { get { lock (gate) { if (found == null) { try { found = File.Exists(FoundFile) ? Js.Deserialize<Dictionary<string, Got>>(File.ReadAllText(FoundFile)) : null; } catch (Exception) { } if (found == null) found = new Dictionary<string, Got>(); } return found; } } }
    static void Note(string id, string file) { lock (gate) { Found[id] = new Got { File = file, At = DateTime.UtcNow.ToString("o") }; try { File.WriteAllText(FoundFile, Js.Serialize(found)); } catch (IOException) { } } }
    public static string Auto(Item i) { if (!Store.S.OnlineArt || i.HubId == "") return null; lock (gate) { Got g; return Found.TryGetValue(i.HubId, out g) && g.File.Length > 1 && File.Exists(g.File) ? g.File : null; } }
    public static bool Replaced(Item i) { return Auto(i) != null; }
    public static void Keep(Item i) { if (i.HubId != "") Note(i.HubId, "-"); Icons.Forget(k => k == i.Id); }      // the person prefers the original: don't offer again
    public static void Want(Item i) {
        if (!Store.S.OnlineArt || i.HubId == "" || Play.Ignored(i)) return;
        lock (gate) { Got g; DateTime t; if (Found.TryGetValue(i.HubId, out g) && (g.File == "-" || g.File == "" && DateTime.TryParse(g.At, null, System.Globalization.DateTimeStyles.AdjustToUniversal, out t) && DateTime.UtcNow - t < TimeSpan.FromDays(7))) return; if (!asked.Add(i.HubId)) return; wanted.Enqueue(i); if (worker == null) { worker = new Thread(Work) { IsBackground = true, Priority = ThreadPriority.BelowNormal }; worker.Start(); } }
    }
    static void Work() {
        while (true) {
            Item i = null; lock (gate) { if (wanted.Count > 0) i = wanted.Dequeue(); else { worker = null; return; } }
            try { Fresh(); string f = BestIcon(i); Note(i.HubId, f ?? ""); if (f != null) { Icons.Forget(k => k == i.Id); Icons.Poke(); } } catch (WebException) { lock (gate) asked.Remove(i.HubId); } catch (Exception) { }
            Thread.Sleep(Test != null ? 10 : 300);
        }
    }
    static string BestIcon(Item i) {
        foreach (var x in GridArt("icons", App(i), Title(i), true, "&mimes=image/png").Where(x => Num(x, "width") >= 96 && Num(x, "width") == Num(x, "height")).Take(3)) { string f = Save(Get(Str(x, "url"), null)); if (f != null) return f; }
        return null;
    }
    static string Save(byte[] b) { if (b == null) return null; string f = Path.Combine(Mine("icons"), Guid.NewGuid().ToString("N").Substring(0, 12) + ".png"); try { using (var m = new MemoryStream(b)) using (var p = new Bitmap(m)) p.Save(f, ImageFormat.Png); return f; } catch (ArgumentException) { return null; } catch (ExternalException) { return null; } }

    // ---------- choices for the picker ----------
    public class Choice { public Bitmap Thumb; public string Url, From, File; public Bitmap Full; }
    static Bitmap Square(Bitmap b) { int n = Math.Min(b.Width, b.Height); var o = new Bitmap(256, 256, PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(o)) using (var s = new Bitmap(256, 256, PixelFormat.Format32bppPArgb)) { using (var q = Graphics.FromImage(s)) { q.InterpolationMode = InterpolationMode.HighQualityBicubic; q.DrawImage(b, new Rectangle(0, 0, 256, 256), (b.Width - n) / 2, (int)((b.Height - n) * .35f), n, n, GraphicsUnit.Pixel); } g.SmoothingMode = SmoothingMode.AntiAlias; using (var t = new TextureBrush(s)) using (var p = new GraphicsPath()) { const int d = 104; p.AddArc(0, 0, d, d, 180, 90); p.AddArc(256 - d, 0, d, d, 270, 90); p.AddArc(256 - d, 256 - d, d, d, 0, 90); p.AddArc(0, 256 - d, d, d, 90, 90); p.CloseFigure(); g.FillPath(t, p); } } return o; }
    static Bitmap Thumb(byte[] b) { if (b == null) return null; try { using (var m = new MemoryStream(b)) using (var q = new Bitmap(m)) return Small(q, 420, 420); } catch (ArgumentException) { return null; } }
    static Bitmap Small(Bitmap q, int mw, int mh) { float k = Math.Min(1, Math.Min(mw / (float)q.Width, mh / (float)q.Height)); var o = new Bitmap(Math.Max(1, (int)(q.Width * k)), Math.Max(1, (int)(q.Height * k)), PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(o)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.PixelOffsetMode = PixelOffsetMode.HighQuality; g.DrawImage(q, 0, 0, o.Width, o.Height); } return o; }
    // Reports each choice as it arrives. Returns what to tell the person if the list ends up thin.
    public static string Search(Item i, string kind, string name, Action<Choice> add) {
        Fresh(); bool own = Key(name) == Key(Store.NameOf(i)) || Key(name) == Key(Title(i)); string note = ""; int n = 0; Action<Choice> put = c => { n++; add(c); };
        if (own && kind == "Icon") { var c = First(Local(i, "Cover")); if (c != null) using (c) { var s = Square(c); put(new Choice { Thumb = s, Full = s, From = "Cover art" }); } }
        if (own && kind != "Icon") foreach (string f in Local(i, kind).Distinct(StringComparer.OrdinalIgnoreCase).Take(4)) { if (f == Own(i, kind)) continue; var c = Open(f); if (c != null) using (c) put(new Choice { Thumb = Small(c, 420, 420), File = f, From = "On this PC" }); }
        string what = kind == "Icon" ? "icons" : kind == "Logo" ? "logos" : "heroes", type = kind == "Hero" ? "&mimes=image/png,image/jpeg" : "&mimes=image/png";
        try {
            if (HasKey) foreach (var x in GridArt(what, own ? App(i) : "", own ? Title(i) : name, false, type).Take(kind == "Hero" ? 18 : 24)) { string t = Str(x, "thumb"); var p = Thumb(Get(t != "" ? t : Str(x, "url"), null)); if (p != null) put(new Choice { Thumb = p, Url = Str(x, "url"), From = "SteamGridDB" }); }
            foreach (var x in Shops(name).Take(4)) { var b = Get(Cdn + x.Key + (kind == "Icon" ? "/library_600x900.jpg" : kind == "Logo" ? "/logo.png" : "/library_hero.jpg"), null); if (b == null) continue; if (kind != "Icon") { var p = Thumb(b); if (p != null) put(new Choice { Thumb = p, Url = Cdn + x.Key + (kind == "Logo" ? "/logo.png" : "/library_hero.jpg"), From = x.Value }); continue; } try { using (var m = new MemoryStream(b)) using (var q = new Bitmap(m)) { var s = Square(q); put(new Choice { Thumb = s, Full = s, From = x.Value }); } } catch (ArgumentException) { } }
        } catch (WebException) { note = "Steam and SteamGridDB can't be reached right now."; }
        if (note == "" && refused) note = "SteamGridDB didn't accept Game Hub's key, so only Steam's pictures are shown."; else if (note == "" && !HasKey) note = "Add a SteamGridDB key in Game Hub to see many more here."; return n == 0 && note == "" ? "Nothing found for that name. Try a shorter one." : note;
    }
    public static string Fetch(Choice c, string kind) {
        if (kind != "Icon") { try { return Store1(c.File != null ? System.IO.File.ReadAllBytes(c.File) : Get(c.Url, null), kind); } catch (WebException) { return null; } }
        string f = null; if (c.Full != null) { f = Path.Combine(Mine("icons"), Guid.NewGuid().ToString("N").Substring(0, 12) + ".png"); c.Full.Save(f, ImageFormat.Png); } else try { f = Save(Get(c.Url, null)); } catch (WebException) { } return f;
    }
    // Keeps a copy at a sensible size: logos as PNG with their transparency, backgrounds as JPEG.
    public static string Store1(byte[] b, string kind) {
        if (b == null) return null; string f = Path.Combine(Mine("banners"), (kind == "Logo" ? "my-logo-" : "my-back-") + Guid.NewGuid().ToString("N").Substring(0, 12) + (kind == "Logo" ? ".png" : ".jpg"));
        try { using (var m = new MemoryStream(b)) using (var q = new Bitmap(m)) { if (q.Width < 16 || q.Height < 16) return null; if (kind == "Logo") { using (var o = Small(q, 1000, 600)) o.Save(f, ImageFormat.Png); return f; } using (var o = Small(q, 2560, 1600)) using (var flat = new Bitmap(o.Width, o.Height, PixelFormat.Format24bppRgb)) { using (var g = Graphics.FromImage(flat)) { g.Clear(Color.Black); g.DrawImage(o, 0, 0, o.Width, o.Height); } var enc = ImageCodecInfo.GetImageEncoders().First(x => x.FormatID == ImageFormat.Jpeg.Guid); using (var pr = new EncoderParameters(1)) { pr.Param[0] = new EncoderParameter(System.Drawing.Imaging.Encoder.Quality, 92L); flat.Save(f, enc, pr); } } return f; } } catch (ArgumentException) { return null; } catch (ExternalException) { return null; }
    }
}

// Icon, logo and background of one app, with a live preview of how they look together.
class ArtPicker : Dialog {
    static readonly string[] Kinds = { "Icon", "Logo", "Hero" }, Tabs = { "Icon", "Logo", "Background" };
    readonly Item item; string kind; readonly TextBox q; readonly Btn go, none; readonly Btn[] tabs; readonly FlowLayoutPanel box; readonly Label note; readonly Canvas view; int run, seen; readonly ToolTip tip = new ToolTip(); Button picked; Bitmap shown; readonly Action again;
    public ArtPicker(Item i, string start) : base("Change how it looks", 700, 760) {
        item = i; kind = start; ShowInTaskbar = true; view = new Canvas { Location = new Point(Ui.Px(24), Ui.Px(20)), Size = new Size(Ui.Px(652), Ui.Px(210)), TabStop = false }; view.Paint += (s, e) => Preview(e.Graphics); Controls.Add(view);
        tabs = new Btn[3]; int x = Ui.Px(24); for (int k = 0; k < 3; k++) { string kd = Kinds[k]; var t = new Btn(Tabs[k], false) { Location = new Point(x, Ui.Px(244)) }; t.Click += (s, e) => { kind = kd; Look(); }; tabs[k] = t; Controls.Add(t); x += t.Width + Ui.Px(8); }
        q = new TextBox { Text = Store.NameOf(i), Location = new Point(Ui.Px(338), Ui.Px(249)), Width = Ui.Px(238), BackColor = Ui.Side, ForeColor = Ui.Ink, BorderStyle = BorderStyle.FixedSingle, Font = Ui.F("", 15, false, false), AccessibleName = "Name to search for" }; go = new Btn("Search", false) { Location = new Point(Ui.Px(588), Ui.Px(244)) };
        box = new FlowLayoutPanel { Location = new Point(Ui.Px(24), Ui.Px(292)), Size = new Size(Ui.Px(652), Ui.Px(366)), AutoScroll = true, BackColor = Ui.Side, Padding = new Padding(Ui.Px(6)) }; note = Say("", 26, 664, 640, 24, 13, Ui.Soft);
        var ok = new Btn("Done", true); ok.Click += (s, e) => Close(); var file = new Btn("From a file…", false); file.Click += (s, e) => FromFile(); var orig = new Btn("Use the original", false); orig.Click += (s, e) => { if (kind == "Icon") { Art.Keep(item); Pics.Set(item.Id, null); } else Art.SetOwn(item, kind, null); Told("Back to the original."); }; none = new Btn("No logo", false); none.Click += (s, e) => { Art.SetOwn(item, "Logo", "-"); Told("This one shows no logo."); };
        Buttons(ok, file, orig, none); CancelButton = ok; Controls.Add(q); Controls.Add(go); Controls.Add(box); AcceptButton = go; go.Click += (s, e) => Look(); again = view.Invalidate; Icons.Loaded += again; Shown += (s, e) => { Activate(); Look(); Render(); };
    }
    protected override void OnFormClosed(FormClosedEventArgs e) { run++; seen++; Icons.Loaded -= again; base.OnFormClosed(e); }
    void Ui2(Func<bool> live, Action a) { try { BeginInvoke((Action)(() => { if (live() && !IsDisposed) a(); })); } catch (InvalidOperationException) { } }
    void Told(string t) { if (picked != null) { picked.FlatAppearance.BorderSize = 0; picked = null; } note.Text = t; Render(); }
    // The same drawing code as the desktop, at a smaller size.
    void Render() { int r = ++seen, w = view.Width, h = view.Height; ThreadPool.QueueUserWorkItem(_ => { Bitmap b = null; try { b = Art.Banner(item, (int)(w / .86f), (int)(w / .86f * .5625f)); } catch (Exception) { } Ui2(() => r == seen, () => { shown = b; view.Invalidate(); }); }); }
    void Preview(Graphics g) { Ui.Setup(g); g.Clear(Ui.Base); Ui.Fill(g, new RectangleF(0, 0, view.Width, view.Height), 12, Ui.Side); if (shown != null) using (var p = Ui.Round(new RectangleF(0, 0, view.Width, view.Height), 12 * Ui.Scale)) using (var t = new TextureBrush(shown, WrapMode.Clamp)) g.FillPath(t, p); int ic = Ui.Px(62), x = view.Width - ic - Ui.Px(40), y = view.Height - ic - Ui.Px(44); Icons.Draw(g, item, x, y, ic); Ui.Shadowed(g, Store.NameOf(item), new RectangleF(x - Ui.Px(26), y + ic + Ui.Px(4), ic + Ui.Px(52), Ui.Px(34)), 12); }
    void Look() {
        int r = ++run; string name = q.Text.Trim(), kd = kind; picked = null; for (int k = 0; k < 3; k++) { tabs[k].Primary = Kinds[k] == kind; tabs[k].Invalidate(); } none.Visible = kind == "Logo"; foreach (Control c in box.Controls.Cast<Control>().ToList()) c.Dispose(); box.Controls.Clear(); if (name == "") return; note.Text = "Looking…";
        ThreadPool.QueueUserWorkItem(_ => { string end; try { end = Art.Search(item, kd, name, c => Ui2(() => r == run, () => Show(c, kd))); } catch (Exception) { end = "That search didn't work. Try again in a moment."; } Ui2(() => r == run, () => { if (picked == null) note.Text = end == "" ? "Click one to use it." : end; }); });
    }
    void Show(Art.Choice c, string kd) {
        int bw = Ui.Px(kd == "Icon" ? 98 : kd == "Logo" ? 196 : 298), bh = Ui.Px(kd == "Icon" ? 98 : kd == "Logo" ? 104 : 112), w = bw - Ui.Px(20), h = bh - Ui.Px(20); var b = new Button { Size = new Size(bw, bh), FlatStyle = FlatStyle.Flat, BackColor = kd == "Logo" ? Ui.C("#3a4650") : Ui.Side, Margin = new Padding(Ui.Px(5)), Cursor = Cursors.Hand, AccessibleName = "Use this one from " + c.From }; b.FlatAppearance.BorderSize = 0; b.FlatAppearance.BorderColor = Ui.Butter; b.FlatAppearance.MouseOverBackColor = Ui.Line;
        var t = new Bitmap(w, h, PixelFormat.Format32bppPArgb); using (var g = Graphics.FromImage(t)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; float k = Math.Min(w / (float)c.Thumb.Width, h / (float)c.Thumb.Height); if (kd == "Hero") k = Math.Max(w / (float)c.Thumb.Width, h / (float)c.Thumb.Height); g.DrawImage(c.Thumb, (w - c.Thumb.Width * k) / 2, (h - c.Thumb.Height * k) / 2, c.Thumb.Width * k, c.Thumb.Height * k); } b.Image = t; tip.SetToolTip(b, c.From); box.Controls.Add(b);
        b.Click += (s, e) => { int r = run; note.Text = "Getting it…"; ThreadPool.QueueUserWorkItem(_ => { string f = null; try { f = Art.Fetch(c, kd); } catch (Exception) { } Ui2(() => r == run, () => { if (f == null) { note.Text = "That one couldn't be downloaded. Try another."; return; } Use(kd, f); picked = b; b.FlatAppearance.BorderSize = Ui.Px(2); }); }); };
    }
    void Use(string kd, string f) { if (kd == "Icon") { Pics.Set(item.Id, f); Art.ForgetBanners(); } else Art.SetOwn(item, kd, f); Told(kd == "Icon" ? "Icon changed." : kd == "Logo" ? "Logo changed." : "Background changed."); }
    void FromFile() {
        if (kind == "Icon") { Pics.Choose(item, this); Art.ForgetBanners(); Render(); return; } string kd = kind;
        using (var d = new OpenFileDialog { Title = (kd == "Logo" ? "Choose a logo for " : "Choose a background for ") + Store.NameOf(item), Filter = "Pictures|*.png;*.jpg;*.jpeg;*.bmp;*.gif|All files|*.*" }) { if (d.ShowDialog(this) != DialogResult.OK) return; string f = null; try { if (new FileInfo(d.FileName).Length < 60000000) f = Art.Store1(File.ReadAllBytes(d.FileName), kd); } catch (IOException) { } catch (UnauthorizedAccessException) { } if (f == null) note.Text = "That file isn't a picture Curio can read. Try a PNG or JPG."; else Use(kd, f); }
    }
}
}
