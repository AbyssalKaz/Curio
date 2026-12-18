using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.5.2")] [assembly: AssemblyTitle("Curio")] [assembly: AssemblyProduct("Curio")] [assembly: AssemblyVersion("2.3.0.0")] [assembly: AssemblyFileVersion("2.3.0.0")]

namespace Curio {
static class App {
    public static Icon Ico; static DesktopForm desk; static SorterForm sorter; static GlanceForm glance; static SettingsForm settings; static NotifyIcon tray; static Mutex one;
    static readonly List<FileSystemWatcher> eyes = new List<FileSystemWatcher>(); static System.Windows.Forms.Timer rescan;
    const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    static string Home { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Curio"); } }
    static string HomeExe { get { return Path.Combine(Home, "Curio.exe"); } }
    static string StartLink { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "Curio.lnk"); } }

    [STAThread] static void Main(string[] args) {
        if (Update()) return;
        bool first; one = new Mutex(true, "Curio.OneInstance", out first);
        if (!first && args.Contains("--replace")) { try { first = one.WaitOne(8000); } catch (AbandonedMutexException) { first = true; } }
        if (!first) { if (Native.Win) Native.PostMessage(new IntPtr(0xffff), Native.RegisterWindowMessage("CurioShowSorter"), IntPtr.Zero, IntPtr.Zero); return; }
        Application.EnableVisualStyles(); Application.SetCompatibleTextRenderingDefault(false);
        Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException); Application.ThreadException += (s, e) => Log(e.Exception); AppDomain.CurrentDomain.UnhandledException += (s, e) => { var x = e.ExceptionObject as Exception; Log(x); if (Native.Win) { if (Store.S.WeHidIcons) Native.ShowWindowsIcons(true); MessageBox.Show("Curio hit a problem and has to close.\n\n" + (x == null ? "" : x.Message) + "\n\nDetails are in " + Path.Combine(Store.Dir ?? Path.GetTempPath(), "errors.txt"), "Curio"); } };
        using (var g = Graphics.FromHwnd(IntPtr.Zero)) Ui.Scale = Native.Win ? g.DpiX / 96f : 1f;
        string ts = Environment.GetEnvironmentVariable("CURIO_TEST_SCALE"); if (ts != null) Ui.Scale = float.Parse(ts, System.Globalization.CultureInfo.InvariantCulture);
        using (var st = Assembly.GetExecutingAssembly().GetManifestResourceStream("curio.ico")) Ico = new Icon(st);
        Store.Load(); Theme.Apply(); desk = new DesktopForm(); var force = desk.Handle; Icons.Start(desk);
        if (!Store.S.Onboarded) using (var w = new WelcomeForm()) if (w.ShowDialog() != DialogResult.OK) return;
        desk.Show(); Tray(); ApplyWindowsIcons(); Watch(); Play.Start(desk); Trophy.Start(desk);
        if (args.Contains("--sorter")) Sorter();
        Application.ApplicationExit += (s, e) => { if (tray != null) tray.Visible = false; }; Application.Run();
        GC.KeepAlive(one);
    }
    // The installed file was swapped by hand while an older copy under another name is running: that copy makes way, and its file is cleared.
    static void Settle() {
        int self = Process.GetCurrentProcess().Id; var mine = Assembly.GetExecutingAssembly().GetName().Version;
        foreach (string f in Directory.GetFiles(Home, "Curio *.exe")) {
            if (!System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f), @"^Curio \d+\.\d+\.exe$")) continue; try { if (AssemblyName.GetAssemblyName(f).Version > mine) continue;
                foreach (var p in Process.GetProcesses()) try { if (p.Id != self && p.ProcessName.Equals(Path.GetFileNameWithoutExtension(f), StringComparison.OrdinalIgnoreCase) && string.Equals(p.MainModule.FileName, f, StringComparison.OrdinalIgnoreCase)) { p.Kill(); p.WaitForExit(5000); } } catch (Exception) { }
                File.Delete(f); } catch (Exception) { }
        }
    }
    // Opening a newer Curio replaces the installed one and restarts it. Sets and settings live elsewhere and are kept.
    static bool Update() {
        if (!Native.Win) return false; string me = Assembly.GetExecutingAssembly().Location;
        try {
            if (string.Equals(me, HomeExe, StringComparison.OrdinalIgnoreCase)) { Settle(); return false; }
            if (!File.Exists(HomeExe) || AssemblyName.GetAssemblyName(HomeExe).Version >= Assembly.GetExecutingAssembly().GetName().Version) return false;
            int self = Process.GetCurrentProcess().Id;
            foreach (var p in Process.GetProcesses()) try { if (p.Id != self && p.ProcessName.StartsWith("Curio", StringComparison.OrdinalIgnoreCase) && p.MainModule.FileVersionInfo.ProductName == "Curio") { p.Kill(); p.WaitForExit(5000); } } catch (Exception) { }
            for (int k = 0; ; k++) try { File.Copy(me, HomeExe, true); break; } catch (IOException) { if (k > 10) throw; Thread.Sleep(300); }
            Process.Start(new ProcessStartInfo(HomeExe, "--replace --sorter") { UseShellExecute = false }); return true;
        } catch (Exception e) { MessageBox.Show("Curio couldn't update itself. Quit it from the icon near the clock, then open this file again.\n\n" + e.Message, "Curio"); return true; }
    }
    static void Log(Exception e) { try { string f = Path.Combine(Store.Dir ?? Path.GetTempPath(), "errors.txt"); if (File.Exists(f) && new FileInfo(f).Length > 500000) File.Delete(f); File.AppendAllText(f, DateTime.Now + "\r\n" + e + "\r\n\r\n"); } catch (Exception) { } }

    static void Watch() {
        rescan = new System.Windows.Forms.Timer { Interval = 900 }; rescan.Tick += (s, e) => { rescan.Stop(); if (Store.Scan()) { Icons.Forget(k => !Store.Items.ContainsKey(k)); Store.Commit(); } };
        if (Games.Available) try {
            var g = new FileSystemWatcher(Path.GetDirectoryName(Games.List), Path.GetFileName(Games.List)) { NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size, SynchronizingObject = desk };
            FileSystemEventHandler k = (s, e) => { rescan.Stop(); rescan.Start(); }; g.Changed += k; g.Created += k; g.Renamed += (s, e) => k(s, e); g.EnableRaisingEvents = true; eyes.Add(g);
        } catch (Exception e) { Log(e); }
        foreach (string r in Store.Roots()) try {
            var w = new FileSystemWatcher(r) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName, SynchronizingObject = desk }; FileSystemEventHandler h = (s, e) => { rescan.Stop(); rescan.Start(); };
            w.Created += h; w.Deleted += h; w.Renamed += (s, e) => { Renamed(e.OldFullPath, e.FullPath); rescan.Stop(); rescan.Start(); }; w.EnableRaisingEvents = true; eyes.Add(w);
        } catch (Exception e) { Log(e); }
    }
    // A shortcut renamed in Windows keeps its sets and its place.
    static void Renamed(string a, string b) { if (Store.Items.ContainsKey(a)) Swap(a, b); }
    public static void Swap(string a, string b) {
        var S = Store.S; foreach (var s in S.Sets) { foreach (var f in s.Folders) { int j = f.Items.IndexOf(a); if (j >= 0) { if (f.Items.Contains(b)) f.Items.RemoveAt(j); else f.Items[j] = b; } } int i = s.Items.IndexOf(a); if (i >= 0) { if (s.Items.Contains(b)) s.Items.RemoveAt(i); else s.Items[i] = b; } float[] p; if (s.Pos.TryGetValue(a, out p)) { s.Pos.Remove(a); s.Pos[b] = p; } }
        Use u; if (S.Uses.TryGetValue(a, out u)) { S.Uses.Remove(a); S.Uses[b] = u; } string n; if (S.Names.TryGetValue(a, out n)) { S.Names.Remove(a); S.Names[b] = n; } if (S.Hidden.Remove(a)) S.Hidden.Add(b); Track tr; if (S.Tracks.TryGetValue(a, out tr)) { S.Tracks.Remove(a); if (!S.Tracks.ContainsKey(b)) S.Tracks[b] = tr; } foreach (var d in new[] { S.Logos, S.Heroes }) { string lf; if (d.TryGetValue(a, out lf)) { d.Remove(a); d[b] = lf; } } Trophy.Reset(); string pc; if (S.Pics.TryGetValue(a, out pc)) { var np = new Dictionary<string, string>(S.Pics); np.Remove(a); np[b] = pc; S.Pics = np; }
    }
    public static void ApplyWindowsIcons() {
        var S = Store.S; if (S.HideWindowsIcons) { if (Native.ShowWindowsIcons(false)) { S.WeHidIcons = true; Store.Save(); } } else if (S.WeHidIcons) { Native.ShowWindowsIcons(true); S.WeHidIcons = false; Store.Save(); }
    }
    static void Tray() {
        tray = new NotifyIcon { Icon = new Icon(Ico, SystemInformation.SmallIconSize), Text = "Curio", Visible = true }; tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) Glance(); };
        var m = Menus.New(); m.Items.Add("…"); m.Opening += (s, e) => {
            m.Items.Clear(); Menus.Add(m.Items, "See all", Glance); Menus.Add(m.Items, "Open sorter", Sorter); Menus.Add(m.Items, "Game completion", () => Tracker(null)); if (Games.Available && Store.S.HubGames) Menus.Add(m.Items, "Find new games", () => Games.Find(null)); m.Items.Add(new ToolStripSeparator());
            Menus.Add(m.Items, "Clear desktop", () => Store.Show(null), Store.S.Clear); foreach (var x in Store.S.Sets) { var t = x; Menus.Add(m.Items, x.Name, () => Store.Show(t.Id), !Store.S.Clear && Store.S.Active == x.Id); }
            m.Items.Add(new ToolStripSeparator()); Menus.Add(m.Items, "Settings", Settings); Menus.Add(m.Items, "Quit Curio", Quit); e.Cancel = false;
        }; tray.ContextMenuStrip = m;
    }
    public static void Key(int k) {
        if (k == 10) { if (glance != null) glance.Close(); else Glance(); return; } if (k == 0) { Store.Show(null); return; }
        if (k <= Store.S.Sets.Count) { var s = Store.S.Sets[k - 1]; Store.Show(!Store.S.Clear && Store.S.Active == s.Id ? null : s.Id); }
    }
    public static void Glance() { if (glance != null) { glance.Activate(); return; } glance = new GlanceForm(); glance.FormClosed += (s, e) => { var g = glance; glance = null; if (g != null) g.Dispose(); }; glance.Show(); }
    public static void Sorter() { if (sorter == null) { sorter = new SorterForm(); sorter.FormClosed += (s, e) => sorter = null; sorter.Show(); } if (sorter.WindowState == FormWindowState.Minimized) sorter.WindowState = FormWindowState.Normal; sorter.Activate(); if (Native.Win) Native.SetForegroundWindow(sorter.Handle); }
    static BarStyleForm bars; public static void BarStyles() { if (bars == null) { bars = new BarStyleForm(); bars.FormClosed += (s, e) => bars = null; bars.Show(); } bars.Activate(); }
    static TrackerForm tracker;
    public static void Tracker(Item i) { if (tracker == null) { tracker = new TrackerForm(); tracker.FormClosed += (s, e) => tracker = null; tracker.Show(); } if (tracker.WindowState == FormWindowState.Minimized) tracker.WindowState = FormWindowState.Normal; if (i != null) tracker.Pick(i); tracker.Activate(); if (Native.Win) Native.SetForegroundWindow(tracker.Handle); }
    public static void Settings() { if (settings == null) { settings = new SettingsForm(desk.TakenKeys); settings.FormClosed += (s, e) => settings = null; settings.Show(); } settings.Activate(); }
    public static Screen Scr { get { return Screen.AllScreens.FirstOrDefault(s => s.DeviceName == Store.S.Monitor) ?? Screen.PrimaryScreen; } }
    public static void Restyle() { Theme.Apply(); desk.Refresh2(); if (sorter != null) sorter.Restyle(); if (tracker != null) tracker.Restyle(); Store.Commit(); }
    public static void AddApps(SetDef to) { using (var f = new AddAppsForm(to)) f.Run(); }
    public static void KeysChanged() { desk.Keys2(); }

    public static void Launch(Item i) {
        if (!Native.Win) { Console.WriteLine("LAUNCH " + i.Name); Count(i); return; }
        try {
            if (i.Shell) Process.Start("explorer.exe", i.Id == Store.Bin ? "shell:RecycleBinFolder" : "shell:MyComputerFolder");
            else if (i.Game && i.Target.StartsWith("shell:", StringComparison.OrdinalIgnoreCase)) Process.Start("explorer.exe", i.Target);
            else if (i.Game && i.Target != "") Process.Start(new ProcessStartInfo(i.Target) { UseShellExecute = true });
            else if (i.Game) Process.Start(new ProcessStartInfo(i.Exe, i.Args) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(i.Exe) });
            else if (i.Kind == ".exe") Process.Start(new ProcessStartInfo(i.Id) { UseShellExecute = true, WorkingDirectory = Path.GetDirectoryName(i.Id) }); else Process.Start(new ProcessStartInfo(i.Id) { UseShellExecute = true });
            Count(i);
        } catch (System.ComponentModel.Win32Exception e) { if (e.NativeErrorCode != 1223) MessageBox.Show(Store.NameOf(i) + " couldn't be opened.\n\nWindows says: " + e.Message, "Curio"); } catch (Exception e) { MessageBox.Show(Store.NameOf(i) + " couldn't be opened.\n\n" + e.Message, "Curio"); }
    }
    static void Count(Item i) { Use u; if (!Store.S.Uses.TryGetValue(i.Id, out u)) Store.S.Uses[i.Id] = u = new Use(); u.N++; u.Last = DateTimeOffset.UtcNow.Ticks / 10000000; Store.Commit(); }
    public static void Reveal(Item i) { if (!Native.Win) return; string f = i.Exe != "" ? i.Exe : i.Game || i.Kind == ".url" && i.Folder != "" ? "" : i.Kind == ".lnk" ? WinShell.Target(i.Id) ?? i.Id : i.Id; if (f != "") Process.Start("explorer.exe", "/select,\"" + f + "\""); else Process.Start("explorer.exe", "\"" + i.Folder + "\""); }

    public static bool StartsWithWindows { get { if (!Native.Win) return false; using (var k = Registry.CurrentUser.OpenSubKey(RunKey)) return k != null && k.GetValue("Curio") != null; } }
    static void SetStart(bool on) { if (!Native.Win) return; using (var k = Registry.CurrentUser.CreateSubKey(RunKey)) { if (on) k.SetValue("Curio", "\"" + HomeExe + "\""); else k.DeleteValue("Curio", false); } }
    // Keeps a copy in the user's own Programs folder so it still starts if the downloaded file is deleted.
    public static void Install(bool start) {
        if (!Native.Win) return; string me = Assembly.GetExecutingAssembly().Location;
        try {
            Directory.CreateDirectory(Home); if (!string.Equals(me, HomeExe, StringComparison.OrdinalIgnoreCase)) File.Copy(me, HomeExe, true);
            Type t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t); object l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { StartLink });
            l.GetType().InvokeMember("TargetPath", BindingFlags.SetProperty, null, l, new object[] { HomeExe }); l.GetType().InvokeMember("Save", BindingFlags.InvokeMethod, null, l, null);
        } catch (Exception e) { Log(e); if (!File.Exists(HomeExe)) { MessageBox.Show("Curio couldn't copy itself to " + Home + ", so it won't start with Windows.\n\n" + e.Message, "Curio"); return; } }
        SetStart(start);
    }
    public static void Quit() { Play.Stop(); if (Store.S.WeHidIcons) { Native.ShowWindowsIcons(true); Store.S.WeHidIcons = false; } Store.Save(); tray.Visible = false; Application.Exit(); }
    public static void Remove() {
        try { SetStart(false); if (File.Exists(StartLink)) File.Delete(StartLink); } catch (Exception e) { Log(e); }
        Quit();
    }
}

class WelcomeForm : Dialog {
    public WelcomeForm() : base("Curio", 560, 356) {
        ShowInTaskbar = true; int n = Store.Visible().Count; Say("Your desktop has " + n + " icons", 28, 24, 500, 40, 26, Ui.Ink, true);
        Say("Curio shows them one set at a time, or none at all. Your shortcuts stay exactly where they are: Curio never moves, renames or deletes files.", 28, 68, 500, 46, 14, Ui.Soft);
        var a = Check("Hide Windows' own desktop icons while Curio is running", true, 136); var b = Check("Start Curio when I sign in to Windows", true, 170);
        Say("Suggested sets are a first guess at sorting things like games, launchers and PC tools. You can rename, refill or delete any of them.", 28, 220, 500, 46, 14, Ui.Soft);
        var go = new Btn("Start with suggested sets", true); var no = new Btn("Start with no sets", false); Buttons(go, no); AcceptButton = go;
        EventHandler f = (s, e) => { if (s == go) Store.Suggest(); Store.S.HideWindowsIcons = a.Checked; Store.S.Onboarded = true; if (Store.S.Sets.Count > 0) { Store.S.Active = (Store.S.Sets.FirstOrDefault(x => x.Name == "Everyday") ?? Store.S.Sets[0]).Id; Store.S.Clear = false; } App.Install(b.Checked); Store.Commit(); DialogResult = DialogResult.OK; };
        go.Click += f; no.Click += f;
    }
    CheckBox Check(string t, bool v, int y) { var c = new CheckBox { Text = t, UseMnemonic = false, Checked = v, Location = new Point(Ui.Px(30), Ui.Px(y)), Size = new Size(Ui.Px(500), Ui.Px(28)), Font = Ui.F("", 15, false, false), ForeColor = Ui.Ink }; Controls.Add(c); return c; }
}
}
