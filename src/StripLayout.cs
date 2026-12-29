using System;
using System.Text;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Automation;
using System.Linq;
using System.Windows.Interop;
using System.Windows.Media;
using Rectangle = System.Drawing.Rectangle;

static class StripLayout
{
    [StructLayout(LayoutKind.Sequential)]
    struct R
    {
        public int left, top, right, bottom;
    }

    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern IntPtr FindWindow(string name, string title);
    [DllImport("user32.dll")]
    static extern bool GetWindowRect(IntPtr w, out R r);
    [DllImport("user32.dll")]
    static extern bool IsWindowVisible(IntPtr w);
    [DllImport("user32.dll")]
    internal static extern uint GetDpiForWindow(IntPtr w);
    [DllImport("user32.dll")]
    static extern uint GetWindowThreadProcessId(IntPtr w, out int pid);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr w, StringBuilder s, int size);
    delegate bool EnumProc(IntPtr h, IntPtr data);
    [DllImport("user32.dll")]
    static extern bool EnumChildWindows(IntPtr parent, EnumProc proc, IntPtr data);
    [DllImport("user32.dll")]
    static extern bool EnumWindows(EnumProc proc, IntPtr data);
    public static IntPtr Shell()
    {
        return FindWindow("Shell_TrayWnd", null);
    }

    internal static Rectangle Box(IntPtr w)
    {
        R r;
        if (w == IntPtr.Zero || !IsWindowVisible(w) || !GetWindowRect(w, out r))
            return Rectangle.Empty;
        return Rectangle.FromLTRB(r.left, r.top, r.right, r.bottom);
    }

    internal static string Kind(IntPtr w)
    {
        var s = new StringBuilder(120);
        GetClassName(w, s, s.Capacity);
        return s.ToString();
    }

    internal static List<IntPtr> Windows(IntPtr parent)
    {
        var list = new List<IntPtr>();
        EnumProc read = (w, d) =>
        {
            list.Add(w);
            return true;
        };
        if (parent == IntPtr.Zero)
            EnumWindows(read, IntPtr.Zero);
        else
            EnumChildWindows(parent, read, IntPtr.Zero);
        return list;
    }

    internal static int Pid(IntPtr w)
    {
        int p;
        GetWindowThreadProcessId(w, out p);
        return p;
    }

    [DllImport("user32.dll")]
    internal static extern IntPtr GetParent(IntPtr w);
    [DllImport("user32.dll")]
    internal static extern IntPtr WindowFromPoint(System.Drawing.Point pt);
    [DllImport("user32.dll")]
    static extern bool SetWindowPos(IntPtr w, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")]
    static extern bool ScreenToClient(IntPtr parent, ref System.Drawing.Point pt);
    public static bool Place(IntPtr w, IntPtr parent, Rectangle r)
    {
        var point = r.Location;
        if (parent != IntPtr.Zero && !ScreenToClient(parent, ref point))
            return false;
        return SetWindowPos(w, IntPtr.Zero, point.X, point.Y, r.Width, r.Height, 0x50);
    }

    public static HwndSource Create(IntPtr shell, Rectangle r, Visual root)
    {
        var p = r.Location;
        ScreenToClient(shell, ref p);
        var opts = new HwndSourceParameters("CodexMeter.Taskbar", r.Width, r.Height)
        {
            ParentWindow = shell,
            WindowStyle = 0x56000000,
            ExtendedWindowStyle = 0x08000000,
            PositionX = p.X,
            PositionY = p.Y,
            UsesPerPixelTransparency = true
        };
        var child = new HwndSource(opts);
        child.SizeToContent = System.Windows.SizeToContent.Manual;
        child.CompositionTarget.BackgroundColor = Colors.Transparent;
        child.RootVisual = root;
        Place(child.Handle, shell, r);
        return child;
    }

    internal static string LayoutKey(IntPtr shell)
    {
        var fingerprint = new StringBuilder().Append(shell).Append(Box(shell)).Append(GetDpiForWindow(shell));
        foreach (var w in Windows(shell))
        {
            string kind = Kind(w);
            if (kind == "TrayNotifyWnd" || kind == "#32770" || kind == "ReBarWindow32" || kind == "MSTaskSwWClass")
                fingerprint.Append(Box(w));
        }

        return fingerprint.ToString();
    }

    public static Rectangle Slot(IntPtr shell)
    {
        var bar = Box(shell);
        if (bar.Height < 28 || bar.Width < bar.Height || bar.Height > 220)
            return Rectangle.Empty;
        double scale = GetDpiForWindow(shell) / 96.0;
        var occupied = new List<Rectangle>();
        foreach (var w in Windows(shell))
        {
            var rect = Box(w);
            if (!rect.IntersectsWith(bar) || rect.Width >= bar.Width * .85)
                continue;
            var kind = Kind(w);
            if (kind == "TrayNotifyWnd" || kind == "#32770" || kind == "ReBarWindow32" || kind == "MSTaskSwWClass")
                occupied.Add(rect);
        }

        var root = AutomationElement.FromHandle(shell);
        var request = new CacheRequest();
        request.Add(AutomationElement.BoundingRectangleProperty);
        request.AutomationElementMode = AutomationElementMode.None;
        using (request.Activate())
        {
            var buttons = root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
            foreach (AutomationElement button in buttons)
            {
                var b = button.Cached.BoundingRectangle;
                if (!b.IsEmpty && b.Width > 0 && b.Width < bar.Width * .8)
                    occupied.Add(Rectangle.FromLTRB((int)b.Left, (int)b.Top, (int)Math.Ceiling(b.Right), (int)Math.Ceiling(b.Bottom)));
            }
        }

        return Gap(bar, occupied, scale);
    }

    internal static Rectangle Gap(Rectangle bar, List<Rectangle> occupied, double scale)
    {
        int gap = (int)Math.Ceiling(4 * scale), width = (int)Math.Round(112 * scale), height = Math.Min(bar.Height, (int)Math.Round(38 * scale));
        int min = (int)Math.Ceiling(76 * scale), last = bar.Left + gap;
        var slots = new List<Rectangle>();
        foreach (var r in occupied.Where(v => v.IntersectsWith(bar)).OrderBy(v => v.Left))
        {
            int space = r.Left - last - gap;
            if (space >= min)
            {
                int size = Math.Min(width, space);
                slots.Add(new Rectangle(r.Left - gap - size, bar.Top + (bar.Height - height) / 2, size, height));
            }

            last = Math.Max(last, r.Right + gap);
        }

        if (slots.Count == 0)
            return Rectangle.Empty;
        return slots.OrderByDescending(s => s.Right).First();
    }
}
