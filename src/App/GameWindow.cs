using System.Runtime.InteropServices;

namespace CurrencyScanner.App;

/// <summary>Everything that touches the game: taking its picture, and turning the mouse wheel. Nothing else is ever sent.</summary>
static class GameWindow
{
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int L, T, R, B; }
    [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; }
    [StructLayout(LayoutKind.Sequential)] struct MOUSEINPUT { public int dx, dy, data; public uint flags, time; public IntPtr extra; }
    [StructLayout(LayoutKind.Sequential)] struct INPUT { public uint type; public MOUSEINPUT mi; }
    [StructLayout(LayoutKind.Sequential)] struct BITMAPINFO { public int size, w, h; public short planes, bits; public int comp, img, xp, yp, used, imp, pad; }

    [DllImport("user32", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string? c, string? t);
    [DllImport("user32")] static extern IntPtr GetForegroundWindow();
    [DllImport("user32")] static extern bool GetClientRect(IntPtr h, out RECT r);
    [DllImport("user32")] static extern bool ClientToScreen(IntPtr h, ref POINT p);
    [DllImport("user32")] static extern bool ScreenToClient(IntPtr h, ref POINT p);
    [DllImport("user32")] static extern bool GetCursorPos(out POINT p);
    [DllImport("user32")] static extern uint SendInput(uint n, INPUT[] i, int size);
    [DllImport("user32")] static extern IntPtr GetDC(IntPtr h);
    [DllImport("user32")] static extern int ReleaseDC(IntPtr h, IntPtr dc);
    [DllImport("gdi32")] static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32")] static extern IntPtr CreateDIBSection(IntPtr dc, ref BITMAPINFO bi, uint use, out IntPtr bits, IntPtr sec, uint off);
    [DllImport("gdi32")] static extern IntPtr SelectObject(IntPtr dc, IntPtr o);
    [DllImport("gdi32")] static extern bool DeleteObject(IntPtr o);
    [DllImport("gdi32")] static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32")] static extern bool BitBlt(IntPtr d, int x, int y, int w, int h, IntPtr s, int sx, int sy, uint rop);

    static IntPtr Handle => FindWindow(null, "Path of Exile 2");
    public static bool Found => Handle != IntPtr.Zero;
    public static bool InFront => Found && GetForegroundWindow() == Handle;
    public static (int W, int H) Size { get { GetClientRect(Handle, out var r); return (r.R, r.B); } }

    public static Frame Capture()
    {
        var (w, h) = Size; var o = new POINT(); ClientToScreen(Handle, ref o);
        IntPtr screen = GetDC(IntPtr.Zero), mem = CreateCompatibleDC(screen);
        var bi = new BITMAPINFO { size = 40, w = w, h = -h, planes = 1, bits = 32 };
        IntPtr bmp = CreateDIBSection(mem, ref bi, 0, out var bits, IntPtr.Zero, 0), prev = SelectObject(mem, bmp);
        try
        {
            if (!BitBlt(mem, 0, 0, w, h, screen, o.X, o.Y, 0x00CC0020)) throw new InvalidOperationException("จับภาพหน้าจอไม่ได้");
            var px = new byte[w * h * 4];
            Marshal.Copy(bits, px, 0, px.Length);
            return new Frame(px, w, h);
        }
        finally { SelectObject(mem, prev); DeleteObject(bmp); DeleteDC(mem); ReleaseDC(IntPtr.Zero, screen); }
    }

    public static bool CursorOverList()
    {
        GetCursorPos(out var p); ScreenToClient(Handle, ref p);
        return p.X is > PanelReader.ListLeft and < PanelReader.ListRight && p.Y is > PanelReader.ListTop and < PanelReader.ListBottom;
    }

    /// <summary>One wheel notch down, only while the game is in front and the player's own cursor is on the list.</summary>
    public static bool WheelDown() => InFront && CursorOverList() &&
        SendInput(1, new[] { new INPUT { mi = new MOUSEINPUT { data = -120, flags = 0x0800 } } }, Marshal.SizeOf<INPUT>()) == 1;
}
