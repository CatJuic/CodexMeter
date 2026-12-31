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
    // Only the two local taskbar children that explicitly opted into this
    // protocol can be moved together. No dependency if either one is absent.
    const string DockTag = "Codex.Local.StartPair.1";
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr GetProp(IntPtr hwnd, string name);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern bool SetProp(IntPtr hwnd, string name, IntPtr value);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr RemoveProp(IntPtr hwnd, string name);
    [DllImport("user32.dll")] static extern IntPtr BeginDeferWindowPos(int number);
    [DllImport("user32.dll")] static extern IntPtr DeferWindowPos(IntPtr batch, IntPtr hwnd, IntPtr after, int x, int y, int width, int height, uint flags);
    [DllImport("user32.dll")] static extern bool EndDeferWindowPos(IntPtr batch);
    public static void Mark(IntPtr hwnd, bool enabled)
    {
        if(hwnd==IntPtr.Zero) return;
        bool active=GetProp(hwnd,DockTag)==new IntPtr(1);
        if(active==enabled) return;
        if(enabled) SetProp(hwnd,DockTag,new IntPtr(1));
        else RemoveProp(hwnd,DockTag);
    }

    public static bool Paired(IntPtr hwnd,IntPtr shell)
    {
        return hwnd!=IntPtr.Zero && GetParent(hwnd)==shell && GetProp(hwnd,DockTag)==new IntPtr(1);
    }

    public static bool MovePair(Frame frame, IntPtr meter, Rectangle current, Rectangle next)
    {
        var peer=frame.Peer;
        var shell=frame.Shell;
        if(!Paired(peer,shell) || !Paired(meter,shell) ||
            !Kind(peer).StartsWith("HwndWrapper[CodexAgentWatch.exe;",StringComparison.OrdinalIgnoreCase) ||
            next.Size!=current.Size || next.Top!=current.Top || Math.Abs(next.Left-current.Left)>80*frame.Scale) return false;
        var agent=Box(peer);
        int gap=(int)Math.Ceiling(4*frame.Scale);
        if(agent.IsEmpty || agent.Right+gap!=current.Left || agent.Top!=current.Top || agent.Height!=current.Height) return false;
        var end=agent;
        end.X=next.Left-gap-agent.Width;
        if(end.Left<frame.Bar.Left+gap || frame.Occupied.Exists(q=>q.IntersectsWith(end))) return false;

        var a=end.Location;
        var b=next.Location;
        if(!ScreenToClient(shell,ref a) || !ScreenToClient(shell,ref b)) return false;
        // Commit both rectangles in one transaction, without activation, focus
        // or Z-order changes. The other app still owns all of its own content.
        const uint flags=0x0015;
        var batch=BeginDeferWindowPos(2);
        if(batch!=IntPtr.Zero) batch=DeferWindowPos(batch,peer,IntPtr.Zero,a.X,a.Y,0,0,flags);
        if(batch!=IntPtr.Zero) batch=DeferWindowPos(batch,meter,IntPtr.Zero,b.X,b.Y,0,0,flags);
        return batch!=IntPtr.Zero && EndDeferWindowPos(batch);
    }

    // Each child owns its own window. A child may reserve a target while the
    // previous occupant moves away. Only later slots yield, preventing cycles.
    const int Slot = 1;
    const string SlotTag = "Codex.Local.WidgetSlot.2";
    const string WishTag = "Codex.Local.WidgetTarget.2";
    static readonly int localPid = System.Diagnostics.Process.GetCurrentProcess().Id;
    static readonly System.Threading.Mutex moveGate = new System.Threading.Mutex(false, @"Local\Codex.Local.WidgetMove.2");
    static bool Earlier(int slot, int pid) { return slot < Slot || (slot == Slot && pid < localPid); }

    static Rectangle Target(IntPtr w, Rectangle bar)
    {
        long value = GetProp(w, WishTag).ToInt64();
        int left = unchecked((int)value), width = (int)(value >> 32);
        if (width <= 0 || width > bar.Width / 2 || left < bar.Left || left > bar.Right - width) return Rectangle.Empty;
        return new Rectangle(left,bar.Top,width,bar.Height);
    }

    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern uint RegisterWindowMessage(string name);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr hwnd, uint id, IntPtr wParam, IntPtr lParam);
    static readonly uint relayoutMessage = RegisterWindowMessage("Codex.Local.WidgetRelayout.2");

    // A reservation must wake a newly arrived neighbor even before it has
    // subscribed to geometry changes. Coalesce posts in the existing queue.
    static void Wake(IntPtr shell, IntPtr sender)
    {
        if (shell == IntPtr.Zero || relayoutMessage == 0) return;
        foreach (var child in Windows(shell))
        {
            if (child == sender || GetParent(child) != shell) continue;
            long id = GetProp(child, SlotTag).ToInt64();
            if (id >= 1 && id <= 3) PostMessage(child,relayoutMessage,IntPtr.Zero,IntPtr.Zero);
        }
    }

    static void Remember(IntPtr w, Rectangle next)
    {
        var value = next.IsEmpty ? IntPtr.Zero : new IntPtr(((long)next.Width << 32) | (uint)next.Left);
        if (GetProp(w,WishTag) == value) return;
        if (next.IsEmpty) RemoveProp(w, WishTag);
        else SetProp(w, WishTag, value);
        Wake(GetParent(w),w);
    }

    static bool Widget(Frame f, IntPtr w, string kind)
    {
        if (!kind.StartsWith("HwndWrapper[",StringComparison.OrdinalIgnoreCase) || GetParent(w) != f.Shell) return false;
        int pid = Pid(w);
        if (pid == localPid) return true;
        f.Handles.Add(w);
        f.Processes.Add(pid);
        var r = Box(w);
        if (!r.IntersectsWith(f.Bar) || r.Width >= f.Bar.Width * .5) r = Rectangle.Empty;
        int rank = unchecked((int)GetProp(w, SlotTag).ToInt64());
        if (rank < 1 || rank > 3)
        {
            // A legacy or third-party child is an obstacle, never a follower.
            if (!r.IsEmpty) f.Occupied.Add(r);
            return true;
        }
        if (rank == 2 && !r.IsEmpty && Paired(w,f.Shell)) f.Peer = w;
        if (!Earlier(rank,pid)) return true;
        var wish = Target(w,f.Bar);
        if (!wish.IsEmpty) f.Reserved.Add(wish);
        if (!r.IsEmpty) f.Reserved.Add(r);
        return true;
    }

    // While Start owns the taskbar, EnumChildWindows can return just the
    // nested task band. The tray and our siblings still exist and are visible.
    // Retain only handles, never pixel coordinates. A destroyed or reparented
    // child stops blocking on the next poll, even if Explorer was restarted.
    [ThreadStatic] static IntPtr lastShell;
    [ThreadStatic] static List<IntPtr> lastChildren;
    static List<IntPtr> LayoutChildren(IntPtr shell, IntPtr required)
    {
        var children = Windows(shell);
        if (required != IntPtr.Zero && !children.Contains(required)) return null;
        if (lastShell == shell && lastChildren != null)
            foreach (var old in lastChildren)
                if (!children.Contains(old) && GetParent(old) == shell) return null;
        lastShell = shell;
        lastChildren = children;
        return children;
    }

    // Serialize only the final native position change. Never hold this gate
    // while building WPF visuals, taking a UIA snapshot or waiting for a peer.
    public static bool Commit(Frame frame, IntPtr hwnd, Rectangle current, Rectangle next, bool paired)
    {
        if (!frame.Ready) return false;
        if (current == next)
        {
            if (GetParent(hwnd) != frame.Shell || Box(hwnd) != current) return false;
            if (GetProp(hwnd, WishTag) != IntPtr.Zero) Remember(hwnd,Rectangle.Empty);
            return true;
        }
        bool entered = false;
        try
        {
            try { entered = moveGate.WaitOne(0); }
            catch (System.Threading.AbandonedMutexException) { entered = true; }
            if (!entered || GetParent(hwnd) != frame.Shell || Box(hwnd) != current) return false;
            if (GetProp(hwnd, SlotTag) == IntPtr.Zero && !SetProp(hwnd,SlotTag,new IntPtr(Slot))) return false;

            bool joint = paired && frame.Peer != IntPtr.Zero && !current.IsEmpty;
            var beside = joint ? Box(frame.Peer) : Rectangle.Empty;
            if (joint) beside.Offset(next.Left-current.Left,0);
            bool peerBlocks = false;
            // Start can open after Capture and before the move lock is acquired.
            var children = LayoutChildren(frame.Shell, hwnd);
            if (children == null) return false;
            foreach (var w in children)
            {
                if (w == hwnd || GetParent(w) != frame.Shell) continue;
                int rank = unchecked((int)GetProp(w, SlotTag).ToInt64());
                if (rank < 1 || rank > 3) continue;
                var actual = Box(w);
                var wish = Earlier(rank,Pid(w)) ? Target(w,frame.Bar) : Rectangle.Empty;
                if (joint && w == frame.Peer)
                {
                    peerBlocks = next.IntersectsWith(actual);
                    continue;
                }
                if (joint && (beside.IntersectsWith(actual) || beside.IntersectsWith(wish))) joint=false;
                if (next.IntersectsWith(actual) || next.IntersectsWith(wish))
                {
                    Remember(hwnd,next);
                    return false;
                }
            }
            if (joint && MovePair(frame,hwnd,current,next))
            {
                if (GetParent(hwnd) != frame.Shell || Box(hwnd) != next) return false;
                Remember(hwnd,Rectangle.Empty);
                return true;
            }
            if (peerBlocks || (paired && next.IntersectsWith(Box(frame.Peer))))
            {
                Remember(hwnd,next);
                return false;
            }
            if (!Place(hwnd,frame.Shell,next))
                throw new InvalidOperationException("Taskbar position could not be committed.");
            if (GetParent(hwnd) != frame.Shell || Box(hwnd) != next) return false;
            Remember(hwnd,Rectangle.Empty);
            return true;
        }
        finally { if (entered) moveGate.ReleaseMutex(); }
    }

    // Explorer reports native task-band geometry before its XAML accessibility
    // tree is fully available. Estimate only a centered, well-bounded band.
    public static ButtonScan Provisional(Frame f)
    {
        if (f.Tray.IsEmpty || f.Band.IsEmpty || f.Band.Left < f.Bar.Left + 135 * f.Scale ||
            f.Band.Right > f.Tray.Left || f.Band.Width < 40 * f.Scale) return null;
        var scan = new ButtonScan(f);
        int width = (int)Math.Ceiling(48 * f.Scale);
        scan.Start = new Rectangle(f.Band.Left - width,f.Bar.Top,width,f.Bar.Height);
        scan.Items.Add(scan.Start);
        int guard = (int)Math.Ceiling(24 * f.Scale);
        scan.Items.Add(new Rectangle(f.Band.Right,f.Bar.Top,guard,f.Bar.Height));
        return scan;
    }

    static bool Place(IntPtr w, IntPtr parent, Rectangle r)
    {
        var point = r.Location;
        if (parent != IntPtr.Zero && !ScreenToClient(parent, ref point))
            return false;
        return SetWindowPos(w, IntPtr.Zero, point.X, point.Y, r.Width, r.Height, 0x50);
    }

    public static HwndSource Create(IntPtr shell, Rectangle r, Visual root, Action relayout=null)
    {
        var p = r.Location;
        ScreenToClient(shell, ref p);
        var opts = new HwndSourceParameters("CodexMeter.Taskbar", r.Width, r.Height)
        {
            ParentWindow = shell,
            WindowStyle = 0x46000000,
            ExtendedWindowStyle = 0x08000000,
            PositionX = p.X,
            PositionY = p.Y,
            UsesPerPixelTransparency = true
        };
        var child = new HwndSource(opts);
        child.SizeToContent = System.Windows.SizeToContent.Manual;
        child.CompositionTarget.BackgroundColor = Colors.Transparent;
        child.RootVisual = root;
        if (relayout != null && relayoutMessage != 0)
            child.AddHook(delegate(IntPtr w,int msg,IntPtr wp,IntPtr lp,ref bool handled)
            {
                if (msg == relayoutMessage) { handled=true; relayout(); }
                return IntPtr.Zero;
            });
        SetProp(child.Handle,SlotTag,new IntPtr(Slot));
        return child;
    }

    // Read native bounds synchronously. The tray can move before the widget next to it does.
    internal sealed class Frame
    {
        public IntPtr Shell, Peer;
        public Rectangle Bar, Band, Tray;
        public double Scale;
        // A partial snapshot must not clear the visible tile or its watches.
        public bool Ready { get { return !Tray.IsEmpty; } }
        public readonly List<Rectangle> Reserved = new List<Rectangle>();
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
            busy.AddRange(Reserved);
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
        var children = LayoutChildren(shell, IntPtr.Zero);
        if (children == null) return frame;
        foreach (var w in children)
        {
            string kind = Kind(w);
            if (Widget(frame,w,kind)) continue;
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
        public AutomationElement StartElement;
        public ButtonScan At(Frame frame, int left)
        {
            var current=new ButtonScan(frame);
            current.Start=new Rectangle(left,Start.Top,Start.Width,Start.Height);
            foreach(var item in Items) if(item!=Start) current.Items.Add(item);
            current.Items.Add(current.Start);
            return current;
        }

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
        request.AutomationElementMode = AutomationElementMode.Full;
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
                    if (button.Cached.AutomationId == "StartButton")
                    {
                        if (rect.Width > 108*frame.Scale || (!frame.Band.IsEmpty && rect.Left > frame.Band.Left + 2*frame.Scale)) continue;
                        scan.Start = rect;
                        scan.StartElement = button;
                    }
                    scan.Items.Add(rect);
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

    // Band.Left changes at the beginning of an Explorer relayout. In contrast,
    // Start's UIA rectangle briefly reports the destination, then traces the
    // icon. On app removal that first phase can last several hundred ms.
    internal sealed class StartFollow
    {
        Frame last;
        long changed, lastStep;
        int oldX, dest, edge;
        bool returning;
        public bool Guarding { get; private set; }
        public bool Tracking { get; private set; }
        public bool Reading { get { return Tracking && oldX < dest; } }
        public int Revision { get; private set; }

        public void Reset()
        {
            if(last!=null) ++Revision;
            last=null;
            Tracking=Guarding=returning=false;
        }

        static double Smooth(double u)
        {
            u=Math.Max(0,Math.Min(1,u));
            return u*u*(3-2*u);
        }

        public ButtonScan Update(Frame live, ButtonScan scan, long now, bool animated, int? measured, int? leader)
        {
            if(scan.Start.IsEmpty || live.Band.IsEmpty || scan.Measured.Band.IsEmpty ||
                !live.SameBar(scan.Measured) || scan.Start.Left<=live.Bar.Left)
            {
                Reset();
                return scan;
            }

            if(!live.SameBar(last))
            {
                Reset();
                last=scan.Measured;
                edge=dest=scan.Start.Left;
            }
            int dx=live.Band.Left-last.Band.Left;
            last=live;
            if(dx!=0)
            {
                ++Revision;
                oldX=edge;
                dest+=dx;
                lastStep=changed=now;
                returning=false;
                Guarding=true;
            }
            long elapsed=now-changed;
            if(Guarding && !Tracking && elapsed>=850 && scan.Measured.Band==live.Band)
            {
                // Keep using the committed destination until a post-animation
                // scan arrives. Old taskbar data must not undo a completed move.
                Guarding=false;
            }
            if(!Guarding && scan.Measured.Band==live.Band)
                edge=dest=scan.Start.Left;
            else if(Guarding)
            {
                if(dest<=oldX)
                {
                    // Lead the leftward motion by a few milliseconds. For large
                    // jumps, yield the whole area immediately.
                    double t=!animated || oldX-dest>36*live.Scale ? 1 : Smooth((elapsed+16)/172.0);
                    edge=Math.Min(edge,oldX+(int)Math.Round((dest-oldX)*t));
                }
                else
                {
                    // Ignore the premature destination. Wait for a sample from
                    // the actual sweep before reclaiming space to the right.
                    if(measured.HasValue && elapsed>10 && measured.Value>=oldX-2 && measured.Value<dest &&
                        (elapsed>280 || measured.Value<=oldX+(dest-oldX)*.6))
                        returning=true;
                    int available=edge;
                    if(returning && measured.HasValue && measured.Value<=dest+1)
                        available=Math.Max(edge,Math.Min(dest,measured.Value));
                    // If motion was disabled in Explorer or UIA stalled, still
                    // converge after the system's removal animation has ended.
                    if(elapsed>=620)
                        available=Math.Max(available,oldX+(int)Math.Round((dest-oldX)*(animated?Smooth((elapsed-620)/148.0):1)));
                    // One slow UIA call can skip half the sweep. Catch up over
                    // multiple frames, never by jumping the entire distance.
                    if(available>edge)
                    {
                        int limit=animated ? (int)Math.Round(Math.Min(3.6,Math.Max(0,now-lastStep)*.26)*live.Scale) : dest-edge;
                        if(limit>0)
                        {
                            edge=Math.Min(available,edge+limit);
                            lastStep=now;
                        }
                    }
                }
            }
            Tracking=Guarding && edge!=dest && !leader.HasValue;
            if(leader.HasValue) return scan.At(live,leader.Value);
            return Guarding ? scan.At(live,edge) : scan;
        }
        public bool DelayScan(long now) { return Guarding && (Tracking || now-changed<850); }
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
