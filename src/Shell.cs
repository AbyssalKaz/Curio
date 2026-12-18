using System;
using System.Collections.Specialized;
using System.Diagnostics;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace Curio {
// The parts of Windows' own right-click menus that Curio passes through.
static class WinShell {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] struct ExecInfo { public int Size; public uint Mask; public IntPtr Hwnd; public string Verb, File, Params, Dir; public int Show; public IntPtr Inst, IdList; public string Class; public IntPtr Key; public uint HotKey; public IntPtr Icon, Proc; }
    [DllImport("shell32", CharSet = CharSet.Unicode, EntryPoint = "ShellExecuteExW", SetLastError = true)] static extern bool ShellExecuteEx(ref ExecInfo i);
    [DllImport("shell32", CharSet = CharSet.Unicode)] static extern int SHParseDisplayName(string n, IntPtr bc, out IntPtr pidl, uint inn, out uint o);
    [DllImport("shell32")] static extern int SHBindToParent(IntPtr pidl, ref Guid iid, out IntPtr folder, out IntPtr child);
    [DllImport("user32")] static extern IntPtr CreatePopupMenu();
    [DllImport("user32")] static extern bool DestroyMenu(IntPtr m);
    [DllImport("user32")] static extern int TrackPopupMenuEx(IntPtr m, uint f, int x, int y, IntPtr h, IntPtr p);

    [ComImport, Guid("000214E6-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IShellFolder {
        void _ParseDisplayName(); void _EnumObjects(); void _BindToObject(); void _BindToStorage(); void _CompareIDs(); void _CreateViewObject(); void _GetAttributesOf();
        [PreserveSig] int GetUIObjectOf(IntPtr hwnd, uint n, [In, MarshalAs(UnmanagedType.LPArray, SizeParamIndex = 1)] IntPtr[] pidls, ref Guid iid, IntPtr res, out IntPtr o); }
    [ComImport, Guid("000214E4-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IContextMenu {
        [PreserveSig] int QueryContextMenu(IntPtr m, uint index, uint first, uint last, uint flags); [PreserveSig] int InvokeCommand(ref Invoke i); [PreserveSig] int GetCommandString(IntPtr id, uint f, IntPtr r, IntPtr s, uint n); }
    [ComImport, Guid("000214F4-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IContextMenu2 {
        [PreserveSig] int QueryContextMenu(IntPtr m, uint index, uint first, uint last, uint flags); [PreserveSig] int InvokeCommand(ref Invoke i); [PreserveSig] int GetCommandString(IntPtr id, uint f, IntPtr r, IntPtr s, uint n); [PreserveSig] int HandleMenuMsg(uint msg, IntPtr w, IntPtr l); }
    [ComImport, Guid("BCFCE0A0-EC17-11D0-8D10-00A0C90F2719"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)] interface IContextMenu3 {
        [PreserveSig] int QueryContextMenu(IntPtr m, uint index, uint first, uint last, uint flags); [PreserveSig] int InvokeCommand(ref Invoke i); [PreserveSig] int GetCommandString(IntPtr id, uint f, IntPtr r, IntPtr s, uint n); [PreserveSig] int HandleMenuMsg(uint msg, IntPtr w, IntPtr l); [PreserveSig] int HandleMenuMsg2(uint msg, IntPtr w, IntPtr l, out IntPtr res); }
    [StructLayout(LayoutKind.Sequential)] struct Invoke { public int Size, Mask; public IntPtr Hwnd, Verb, Params, Dir; public int Show, HotKey; public IntPtr Icon; }

    class Host : NativeWindow {
        public IContextMenu2 M2; public IContextMenu3 M3;
        public Host() { CreateHandle(new CreateParams { Caption = "Curio menu", Style = unchecked((int)0x80000000), ExStyle = 0x80 }); }
        protected override void WndProc(ref Message m) {
            // Submenus such as "Send to" and "Open with" are filled and drawn by Windows through these messages.
            if (m.Msg == 0x117 || m.Msg == 0x2B || m.Msg == 0x2C || m.Msg == 0x120) try {
                IntPtr r; if (M3 != null && M3.HandleMenuMsg2((uint)m.Msg, m.WParam, m.LParam, out r) == 0) { m.Result = r; return; } if (M2 != null && M2.HandleMenuMsg((uint)m.Msg, m.WParam, m.LParam) == 0) { m.Result = m.Msg == 0x117 ? IntPtr.Zero : new IntPtr(1); return; }
            } catch (COMException) { }
            base.WndProc(ref m);
        }
    }
    // Windows' full menu for one file, shortcut or shell item.
    public static void FullMenu(string path, int x, int y) {
        if (!Native.Win) return; IntPtr pidl = IntPtr.Zero, menu = IntPtr.Zero, pf = IntPtr.Zero, pm = IntPtr.Zero; object fo = null, mo = null; var host = new Host();
        try {
            uint a; if (SHParseDisplayName(path, IntPtr.Zero, out pidl, 0, out a) != 0) return; Guid f = typeof(IShellFolder).GUID, c = typeof(IContextMenu).GUID; IntPtr child;
            if (SHBindToParent(pidl, ref f, out pf, out child) != 0) return; fo = Marshal.GetObjectForIUnknown(pf); if (((IShellFolder)fo).GetUIObjectOf(host.Handle, 1, new[] { child }, ref c, IntPtr.Zero, out pm) != 0) return;
            mo = Marshal.GetObjectForIUnknown(pm); var cm = (IContextMenu)mo; host.M2 = mo as IContextMenu2; host.M3 = mo as IContextMenu3; menu = CreatePopupMenu();
            if (cm.QueryContextMenu(menu, 0, 1, 0x7FFF, (Control.ModifierKeys & Keys.Shift) != 0 ? 0x100u : 0u) < 0) return;
            Native.SetForegroundWindow(host.Handle); int id = TrackPopupMenuEx(menu, 0x100 | 2, x, y, host.Handle, IntPtr.Zero); Native.PostMessage(host.Handle, 0, IntPtr.Zero, IntPtr.Zero);
            if (id > 0) { var i = new Invoke { Hwnd = host.Handle, Verb = new IntPtr(id - 1), Show = 1 }; i.Size = Marshal.SizeOf(typeof(Invoke)); cm.InvokeCommand(ref i); }
        } finally {
            host.M2 = null; host.M3 = null; if (menu != IntPtr.Zero) DestroyMenu(menu); if (mo != null) Marshal.ReleaseComObject(mo); if (pm != IntPtr.Zero) Marshal.Release(pm); if (fo != null) Marshal.ReleaseComObject(fo); if (pf != IntPtr.Zero) Marshal.Release(pf); if (pidl != IntPtr.Zero) Marshal.FreeCoTaskMem(pidl);
            // Some commands, such as delete, finish after the menu closes and still need their window.
            var t = new Timer { Interval = 60000 }; t.Tick += (s, e) => { t.Dispose(); host.DestroyHandle(); }; t.Start();
        }
    }
    public static void Properties(string path) { if (!Native.Win) return; var i = new ExecInfo { Mask = 0xC, Verb = "properties", File = path, Show = 1 }; i.Size = Marshal.SizeOf(typeof(ExecInfo)); ShellExecuteEx(ref i); }
    public static void Admin(Item i) {
        string f = i.Game ? i.Exe : i.Id; try { Process.Start(new ProcessStartInfo(f, i.Game ? i.Args : "") { UseShellExecute = true, Verb = "runas", WorkingDirectory = Path.GetDirectoryName(f) }); } catch (System.ComponentModel.Win32Exception e) { if (e.NativeErrorCode != 1223) MessageBox.Show(Store.NameOf(i) + " couldn't be opened as administrator.\n\nWindows says: " + e.Message, "Curio"); }
    }
    public static void Copy(string[] files) { var c = new StringCollection(); c.AddRange(files); try { Clipboard.SetFileDropList(c); } catch (ExternalException) { } }
    public static string Target(string lnk) {
        try { var t = Type.GetTypeFromProgID("WScript.Shell"); object sh = Activator.CreateInstance(t), l = t.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, sh, new object[] { lnk }); string s = l.GetType().InvokeMember("TargetPath", BindingFlags.GetProperty, null, l, null) as string; return s != null && (File.Exists(s) || Directory.Exists(s)) ? s : null; } catch (Exception) { return null; }
    }
    public static void Settings(string page) { if (Native.Win) Process.Start(new ProcessStartInfo("ms-settings:" + page) { UseShellExecute = true }); }
}
}
