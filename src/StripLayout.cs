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
        public List<Rectangle> WithButtons(ButtonScan scan)
        {
            var measured = scan.Measured;
            var buttons = scan.Items;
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

    // Start is a XAML button on Windows 11. Its actual click target is wider
    // than the glyph and lies outside the native task band.
    internal sealed class ButtonScan
    {
        public readonly Frame Measured;
        public readonly List<Rectangle> Items = new List<Rectangle>();
        public Rectangle Start;

        public ButtonScan(Frame frame) { Measured = frame; }

        public int? StartEdge(Frame live)
        {
            if (Start.IsEmpty || !live.SameBar(Measured)) return null;
            int edge = Start.Left;
            // Move out of the way immediately if newly opened apps push Start
            // left. Reclaim space on the right after the next UIA measurement.
            if (!live.Band.IsEmpty && !Measured.Band.IsEmpty)
                edge += Math.Min(0, live.Band.Left - Measured.Band.Left);
            return edge;
        }
    }

    internal static ButtonScan Buttons(Frame frame)
    {
        var scan = new ButtonScan(frame);
        var root = AutomationElement.FromHandle(frame.Shell);
        var request = new CacheRequest();
        request.Add(AutomationElement.BoundingRectangleProperty);
        request.Add(AutomationElement.AutomationIdProperty);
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
                {
                    scan.Items.Add(rect);
                    if (button.Cached.AutomationId == "StartButton") scan.Start = rect;
                }
            }
        }
        return scan;
    }

    internal static Rectangle Gap(Rectangle bar, List<Rectangle> occupied, double scale, int? startEdge = null)
    {
        int gap = (int)Math.Ceiling(4 * scale), width = (int)Math.Round(100 * scale);
        int height = Math.Min(bar.Height, (int)Math.Round(38 * scale));
        int min = (int)Math.Ceiling(52 * scale), last = bar.Left + gap;
        int y = bar.Top + (bar.Height - height) / 2;

        // Prefer the free strip immediately to the left of Start. Account for
        // a Widgets button or other controls already using the left edge.
        if (startEdge.HasValue && startEdge.Value > bar.Left && startEdge.Value <= bar.Right)
        {
            int left = last;
            int right = startEdge.Value - (int)Math.Ceiling(8 * scale);
            foreach (var r in occupied)
                if (r.IntersectsWith(bar) && r.Left < startEdge.Value)
                    left = Math.Max(left, r.Right + gap);
            int size = Math.Min(width, right - left);
            if (size >= min)
                return new Rectangle(right - size, y, size, height);
        }

        // Left-aligned Start or no reliable Start bounds: use a free gap.
        Rectangle best = Rectangle.Empty;
        foreach (var r in occupied.Where(v => v.IntersectsWith(bar)).OrderBy(v => v.Left))
        {
            int right = r.Left - gap;
            int size = Math.Min(width, right - last);
            if (size >= min)
                best = new Rectangle(right - size, y, size, height);
            last = Math.Max(last, r.Right + gap);
        }
        return best;
    }

    internal sealed class Placement
    {
        Frame previous;
        int lastEdge, neighborSpan;
        long followUntil, growStart;
        Rectangle target;
        int startWidth;
        public bool Tracking { get; private set; }

        public Rectangle Next(Frame frame, ButtonScan scan, Rectangle current, long now, bool motion, bool byStart)
        {
            var busy = frame.WithButtons(scan);
            bool reset = !frame.SameBar(previous);
            int edge = frame.TrayEdge();

            // The tray and the widget next to it move in separate events. Remember
            // their separation, not a permanent blank space in front of the meter.
            if (reset || frame.Tray.IsEmpty || previous.Tray.IsEmpty || edge != lastEdge)
                followUntil = 0;
            else if (frame.Tray.Left != previous.Tray.Left)
                followUntil = now + 200;

            Tracking = now < followUntil;
            if (!Tracking)
                neighborSpan = frame.Tray.Left - edge;
            else
            {
                // Make way immediately on expansion. On contraction stay beside
                // the actual widget until it moves. Expire a false prediction.
                int projected = frame.Tray.Left - neighborSpan;
                if (projected > frame.Bar.Left && projected < edge)
                    busy.Add(Rectangle.FromLTRB(projected, frame.Bar.Top, edge, frame.Bar.Bottom));
            }
            previous = frame;
            lastEdge = edge;

            var next = Gap(frame.Bar, busy, frame.Scale, byStart ? scan.StartEdge(frame) : null);
            if (reset || next != target)
            {
                target = next;
                startWidth = current.Width;
                growStart = now;
            }
            // Snap to the anchor. Only animate width regained on the left,
            // leaving the gap beside Start constant.
            if (reset || !motion || current.IsEmpty || next.IsEmpty || current.Right != next.Right ||
                current.Width >= next.Width || startWidth <= 0 || startWidth >= next.Width)
                return next;
            long elapsed = now - growStart;
            if (elapsed >= 160) return next;
            Tracking = true;
            double t = 1 - Math.Pow(1 - elapsed / 160.0, 3);
            int width = (int)Math.Round(startWidth + (next.Width - startWidth) * t);
            return new Rectangle(next.Right - width, next.Top, width, next.Height);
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
