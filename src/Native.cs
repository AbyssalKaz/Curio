using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using System.Text;

namespace Curio {
static class Native {
    public static readonly bool Win = Environment.OSVersion.Platform == PlatformID.Win32NT;

    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int W, H; }
    [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLEND { public byte Op, Flags, Alpha, Format; }
    [StructLayout(LayoutKind.Sequential)] public struct BMIH {
        public int biSize, biWidth, biHeight; public short biPlanes, biBitCount;
        public int biCompression, biSizeImage, biXPels, biYPels, biClrUsed, biClrImportant; }
    [StructLayout(LayoutKind.Sequential)] public struct WINDOWPOS { public IntPtr hwnd, after; public int x, y, cx, cy, flags; }
    [StructLayout(LayoutKind.Sequential)] public struct BITMAPS { public int type, w, h, stride; public short planes, bpp; public IntPtr bits; }

    public delegate bool EnumProc(IntPtr h, IntPtr l);
    [DllImport("user32")] public static extern bool EnumWindows(EnumProc p, IntPtr l);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr FindWindowEx(IntPtr parent, IntPtr after, string cls, string win);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr h, StringBuilder s, int n);
    [DllImport("user32")] public static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32")] public static extern IntPtr GetWindow(IntPtr h, int cmd);
    [DllImport("user32")] public static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] public static extern bool SetForegroundWindow(IntPtr h);
    [DllImport("user32")] public static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, int flags);
    [DllImport("user32")] public static extern IntPtr SendMessageTimeout(IntPtr h, int m, IntPtr w, IntPtr l, int flags, int ms, out IntPtr res);
    [DllImport("user32")] public static extern bool PostMessage(IntPtr h, int m, IntPtr w, IntPtr l);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern int RegisterWindowMessage(string s);
    [DllImport("user32", SetLastError = true)] public static extern bool RegisterHotKey(IntPtr h, int id, int mod, int vk);
    [DllImport("user32")] public static extern bool UnregisterHotKey(IntPtr h, int id);
    [DllImport("user32")] public static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32")] public static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("user32")] public static extern bool UpdateLayeredWindow(IntPtr h, IntPtr dst, ref POINT pd, ref SIZE s, IntPtr src, ref POINT ps, int key, ref BLEND b, int flags);
    [DllImport("gdi32")] public static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32")] public static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32")] public static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32")] public static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32")] public static extern IntPtr CreateDIBSection(IntPtr dc, ref BMIH bi, int usage, out IntPtr bits, IntPtr sec, int off);
    [DllImport("gdi32")] public static extern int GetDIBits(IntPtr dc, IntPtr bmp, int start, int lines, IntPtr bits, ref BMIH bi, int usage);
    [DllImport("gdi32", EntryPoint = "GetObjectW")] public static extern int GetObject(IntPtr h, int n, ref BITMAPS b);
    [DllImport("dwmapi")] public static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int n);
    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, string l);

    [ComImport, Guid("bcc18b79-ba16-442f-80c4-8a59c30c463b"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IShellItemImageFactory { [PreserveSig] int GetImage(SIZE size, int flags, out IntPtr hbmp); }
    [DllImport("shell32", CharSet = CharSet.Unicode, PreserveSig = true)]
    public static extern int SHCreateItemFromParsingName(string path, IntPtr bc, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IShellItemImageFactory o);

    public const int NOSIZE = 1, NOMOVE = 2, NOZORDER = 4, NOACTIVATE = 16;
    static readonly IntPtr BOTTOM = new IntPtr(1), TOPMOST = new IntPtr(-1);

    [DllImport("user32", CharSet = CharSet.Unicode)] public static extern bool SetProp(IntPtr h, string name, IntPtr v);
    [DllImport("shell32", CharSet = CharSet.Unicode, EntryPoint = "ExtractIconExW")] public static extern int ExtractIconEx(string f, int index, IntPtr large, IntPtr small, int n);
    public static string ClassOf(IntPtr h) { var s = new StringBuilder(128); GetClassName(h, s, 128); return s.ToString(); }

    // The window that hosts Windows' own desktop icons, plus the icon view inside it.
    static bool FindDesktop(out IntPtr host, out IntPtr view) {
        IntPtr hh = IntPtr.Zero, vv = IntPtr.Zero;
        EnumWindows((h, l) => {
            IntPtr v = FindWindowEx(h, IntPtr.Zero, "SHELLDLL_DefView", null);
            if (v == IntPtr.Zero) return true;
            string c = ClassOf(h);
            if (c != "Progman" && c != "WorkerW") return true;
            hh = h; vv = v; return false;
        }, IntPtr.Zero);
        host = hh; view = vv; return vv != IntPtr.Zero;
    }

    // What a click on bare wallpaper normally does: the desktop takes over from whatever window was active.
    public static void FocusDesktop() { IntPtr host, view; if (Win && FindDesktop(out host, out view)) SetForegroundWindow(host); }
    public static void WindowsDesktopMenu(int x, int y) { IntPtr host, view; if (!Win || !FindDesktop(out host, out view)) return; SetForegroundWindow(host); PostMessage(view, 0x7B, view, new IntPtr((y << 16) | (x & 0xFFFF))); }

    public static bool WindowsIconsVisible() {
        if (!Win) return false;
        IntPtr host, view; if (!FindDesktop(out host, out view)) return false;
        IntPtr list = FindWindowEx(view, IntPtr.Zero, "SysListView32", null);
        return list != IntPtr.Zero && IsWindowVisible(list);
    }
    // Same switch as right-click desktop > View > Show desktop icons. Returns true if it changed anything.
    public static bool ShowWindowsIcons(bool show) {
        if (!Win || WindowsIconsVisible() == show) return false;
        IntPtr host, view, r; if (!FindDesktop(out host, out view)) return false;
        SendMessageTimeout(view, 0x111, new IntPtr(0x7402), IntPtr.Zero, 2, 2000, out r);
        return true;
    }

    public static bool DesktopIsAbove(IntPtr me) {
        IntPtr host, view; if (!FindDesktop(out host, out view)) return false;
        IntPtr h = me; int guard = 0;
        while ((h = GetWindow(h, 2)) != IntPtr.Zero && guard++ < 5000) if (h == host) return false;
        return true;
    }
    public static void ToBottom(IntPtr h) { SetWindowPos(h, new IntPtr(-2), 0, 0, 0, 0, NOSIZE | NOMOVE | NOACTIVATE); SetWindowPos(h, BOTTOM, 0, 0, 0, 0, NOSIZE | NOMOVE | NOACTIVATE); }
    public static void ToTop(IntPtr h) { SetWindowPos(h, TOPMOST, 0, 0, 0, 0, NOSIZE | NOMOVE | NOACTIVATE); }

    public static BMIH Header(int w, int h) {
        var b = new BMIH(); b.biSize = Marshal.SizeOf(typeof(BMIH)); b.biWidth = w; b.biHeight = -h; b.biPlanes = 1; b.biBitCount = 32; return b;
    }

    public static Bitmap ShellIcon(string path, int size, bool iconOnly) {
        Guid iid = typeof(IShellItemImageFactory).GUID; IShellItemImageFactory f;
        if (SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out f) != 0 || f == null) return null;
        IntPtr hb = IntPtr.Zero;
        try {
            SIZE s; s.W = size; s.H = size;
            if (f.GetImage(s, iconOnly ? 4 : 0, out hb) != 0 || hb == IntPtr.Zero) return null;
            var info = new BITMAPS(); GetObject(hb, Marshal.SizeOf(typeof(BITMAPS)), ref info);
            int w = info.w, h = Math.Abs(info.h); if (w <= 0 || h <= 0) return null;
            var bmp = new Bitmap(w, h, PixelFormat.Format32bppPArgb);
            var d = bmp.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
            var bi = Header(w, h); IntPtr dc = GetDC(IntPtr.Zero);
            GetDIBits(dc, hb, 0, h, d.Scan0, ref bi, 0); ReleaseDC(IntPtr.Zero, dc);
            var px = new int[w * h]; Marshal.Copy(d.Scan0, px, 0, px.Length);
            bool any = false; foreach (int p in px) if ((p & unchecked((int)0xFF000000)) != 0) { any = true; break; }
            if (!any) { for (int i = 0; i < px.Length; i++) px[i] |= unchecked((int)0xFF000000); Marshal.Copy(px, 0, d.Scan0, px.Length); }
            bmp.UnlockBits(d);
            return bmp;
        } finally { if (hb != IntPtr.Zero) DeleteObject(hb); Marshal.ReleaseComObject(f); }
    }
}
}
