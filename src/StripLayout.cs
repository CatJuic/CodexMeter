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

    // Read native bounds synchronously. The tray can move before the widget next to it does.
    internal sealed class Frame
    {
        public IntPtr Shell;
        public Rectangle Bar, Band, Tray;
        public double Scale;
        public readonly List<Rectangle> Occupied = new List<Rectangle>();
        public readonly HashSet<IntPtr> Handles = new HashSet<IntPtr>();
        public readonly HashSet<int> Processes = new HashSet<int>();

        public bool SameBar(Frame other)
        {
            return other != null && Shell == other.Shell && Bar == other.Bar && Scale == other.Scale;
        }

        public int TrayEdge()
        {
            if (Tray.IsEmpty) return 0;
            int edge = Tray.Left;
            // The notification area often moves one icon before its neighbor follows.
            // Treat both rectangles as one group throughout that transition.
            int tolerance = (int)Math.Ceiling(96 * Scale);
            foreach (var r in Occupied.OrderByDescending(r => r.Right))
            {
                if (r == Band || r.Right < edge - tolerance || r.Left >= edge) continue;
                edge = r.Left;
            }
            return edge;
        }

        // Win11's XAML buttons extend past the Win32 band. Protect the old and
        // projected extents while a background measurement catches up.
        public List<Rectangle> WithButtons(Frame measured, List<Rectangle> buttons)
        {
            var busy = new List<Rectangle>(Occupied);
            busy.AddRange(buttons);
            if (!Band.IsEmpty && !measured.Band.IsEmpty && Band != measured.Band)
            {
                int edge = measured.TrayEdge();
                int dx = Math.Min(0, Band.Left - measured.Band.Left);
                // Centered task buttons can grow on both sides even when
                // Explorer reports an unchanged width for the native band.
                int dr = Math.Max(-dx, Band.Right - measured.Band.Right);
                foreach (var b in buttons)
                    if (b.Right >= measured.Band.Left - 64 * Scale && (edge == 0 || b.Left < edge))
                        busy.Add(Rectangle.FromLTRB(b.Left + dx, b.Top, b.Right + dr, b.Bottom));
            }
            return busy;
        }
    }

    internal static Frame Capture(IntPtr shell)
    {
        var bar = Box(shell);
        double scale = GetDpiForWindow(shell) / 96.0;
        if (bar.Height < 28 || bar.Width < bar.Height || bar.Height > 220 || scale <= 0) return null;
        var frame = new Frame { Shell = shell, Bar = bar, Scale = scale };
        frame.Handles.Add(shell);
        frame.Processes.Add(Pid(shell));
        foreach (var w in Windows(shell))
        {
            string kind = Kind(w);
            if (kind != "TrayNotifyWnd" && kind != "#32770" && kind != "ReBarWindow32" && kind != "MSTaskSwWClass") continue;
            frame.Handles.Add(w);
            frame.Processes.Add(Pid(w));
            var r = Box(w);
            if (!r.IntersectsWith(bar) || r.Width >= bar.Width * .85) continue;
            if (kind == "TrayNotifyWnd") frame.Tray = r;
            if (kind == "MSTaskSwWClass" || (kind == "ReBarWindow32" && frame.Band.IsEmpty)) frame.Band = r;
            frame.Occupied.Add(r);
        }
        return frame;
    }

    internal static List<Rectangle> Buttons(Frame frame)
    {
        var occupied = new List<Rectangle>();
        var root = AutomationElement.FromHandle(frame.Shell);
        var request = new CacheRequest();
        request.Add(AutomationElement.BoundingRectangleProperty);
        request.AutomationElementMode = AutomationElementMode.None;
        using (request.Activate())
        {
            var buttons = root.FindAll(TreeScope.Descendants, new PropertyCondition(AutomationElement.ControlTypeProperty, ControlType.Button));
            foreach (AutomationElement button in buttons)
            {
                var b = button.Cached.BoundingRectangle;
                if (b.IsEmpty || b.Width <= 0 || b.Width >= frame.Bar.Width * .8) continue;
                var rect = Rectangle.FromLTRB((int)Math.Floor(b.Left), (int)Math.Floor(b.Top), (int)Math.Ceiling(b.Right), (int)Math.Ceiling(b.Bottom));
                // Tray buttons are already covered by the live TrayNotifyWnd bounds.
                if (rect.IntersectsWith(frame.Bar) && (frame.Tray.IsEmpty || rect.Left < frame.Tray.Left))
                    occupied.Add(rect);
            }
        }
        return occupied;
    }

    internal static Rectangle Gap(Rectangle bar, List<Rectangle> occupied, double scale, int edge = 0, int guard = 0)
    {
        int gap = (int)Math.Ceiling(4 * scale), width = (int)Math.Round(112 * scale);
        int height = Math.Min(bar.Height, (int)Math.Round(38 * scale));
        int min = (int)Math.Ceiling(52 * scale), last = bar.Left + gap;
        Rectangle best = Rectangle.Empty;
        foreach (var r in occupied.Where(v => v.IntersectsWith(bar)).OrderBy(v => v.Left))
        {
            int right = r.Left - gap;
            int safe = right - (r.Left == edge ? guard : 0);
            if (safe - last >= min)
            {
                int size = Math.Min(width, safe - last);
                best = new Rectangle(safe - size, bar.Top + (bar.Height - height) / 2, size, height);
            }
            else if (right - last >= min)
            {
                // On a first launch with the mic already on, the actual gap
                // may fit the labels even if a second tray icon would not.
                int size = Math.Min(right - last, (int)Math.Ceiling(72 * scale));
                best = new Rectangle(last, bar.Top + (bar.Height - height) / 2, size, height);
            }
            last = Math.Max(last, r.Right + gap);
        }
        return best;
    }

    // Stabilize the meter against a transient notification-area icon. The most
    // open edge is the reference, so a 32-DIP change consumes the buffer only once.
    internal sealed class Placement
    {
        Frame previous;
        int openEdge;
        Rectangle target, from;
        long changed, glideStart;
        public bool Animating { get; private set; }

        public Rectangle Next(Frame frame, List<Rectangle> busy, Rectangle current, long now, bool motion)
        {
            bool reset = !frame.SameBar(previous);
            int edge = frame.TrayEdge();
            // Explorer can announce an incoming icon before the neighboring
            // widget catches up. Protect its projected edge on that first event.
            if (!reset && !frame.Tray.IsEmpty && !previous.Tray.IsEmpty && frame.Tray.Left < previous.Tray.Left)
            {
                int span = previous.Tray.Left - previous.TrayEdge();
                int projected = frame.Tray.Left - span;
                if (span > 0 && projected < edge && projected > frame.Bar.Left)
                {
                    busy = new List<Rectangle>(busy)
                    {
                        Rectangle.FromLTRB(projected, frame.Bar.Top, edge, frame.Bar.Bottom)
                    };
                    edge = projected;
                }
            }
            previous = frame;
            int reserve = (int)Math.Ceiling(32 * frame.Scale);
            if (reset || edge == 0) openEdge = edge;
            openEdge = Math.Min(edge + reserve, Math.Max(openEdge, edge));
            int guard = edge == 0 ? 0 : Math.Max(0, reserve - (openEdge - edge));
            var next = Gap(frame.Bar, busy, frame.Scale, edge, guard);
            Animating = false;
            if (reset || next != target)
            {
                target = next;
                from = current;
                changed = now;
                glideStart = -1;
            }
            int pad = (int)Math.Ceiling(4 * frame.Scale);
            var clearance = Rectangle.Inflate(current, pad, 0);
            if (reset || current == next || current.IsEmpty || next.IsEmpty ||
                !frame.Bar.Contains(current) || busy.Any(b => b.IntersectsWith(clearance)))
            {
                from = next;
                return next;
            }

            // A smaller gap requires an immediate correction. Only reclaim
            // free space after it stays available, never slide over occupied icons.
            if (now - changed < 1100) return current;
            if (glideStart < 0) glideStart = now;
            long elapsed = now - glideStart;
            if (!motion || elapsed >= 180 || from == next || from.IsEmpty ||
                !from.IntersectsWith(next) || busy.Any(b => b.IntersectsWith(Rectangle.Inflate(Rectangle.Union(from, next), pad, 0))))
                return next;

            double t = 1 - Math.Pow(1 - elapsed / 180.0, 3);
            int left = (int)Math.Round(from.Left + (next.Left - from.Left) * t);
            int width = (int)Math.Round(from.Width + (next.Width - from.Width) * t);
            Animating = true;
            return new Rectangle(left, next.Top, width, next.Height);
        }
    }

    // Listen only for window geometry changes in the taskbar's own processes.
    // Callbacks arrive on the installing dispatcher. Never measure inside a callback.
    internal sealed class Watch : IDisposable
    {
        const uint Location = 0x800B, SkipOwnProcess = 2;
        delegate void Handler(IntPtr hook, uint evt, IntPtr hwnd, int obj, int child, uint thread, uint time);
        [DllImport("user32.dll")]
        static extern IntPtr SetWinEventHook(uint first, uint last, IntPtr module, Handler callback, int pid, int thread, uint flags);
        [DllImport("user32.dll")]
        static extern bool UnhookWinEvent(IntPtr hook);

        readonly Dictionary<int, IntPtr> hooks = new Dictionary<int, IntPtr>();
        readonly Handler callback;
        HashSet<IntPtr> windows;
        public Watch(Action moved)
        {
            callback = (hook, evt, hwnd, obj, child, thread, time) =>
            {
                if (obj == 0 && child == 0 && windows != null && windows.Contains(hwnd)) moved();
            };
        }

        public void Update(Frame frame)
        {
            windows = frame.Handles;
            foreach (int pid in hooks.Keys.Where(id => !frame.Processes.Contains(id)).ToArray())
            {
                if (hooks[pid] != IntPtr.Zero) UnhookWinEvent(hooks[pid]);
                hooks.Remove(pid);
            }
            foreach (int pid in frame.Processes)
                if (pid > 0 && !hooks.ContainsKey(pid))
                    hooks[pid] = SetWinEventHook(Location, Location, IntPtr.Zero, callback, pid, 0, SkipOwnProcess);
        }

        public void Dispose()
        {
            windows = null;
            foreach (var hook in hooks.Values)
                if (hook != IntPtr.Zero) UnhookWinEvent(hook);
            hooks.Clear();
        }
    }
}
