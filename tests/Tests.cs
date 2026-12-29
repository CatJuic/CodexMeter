using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Rectangle = System.Drawing.Rectangle;

static class Tests
{
    internal static void Check(bool value, string name)
    {
        if (!value)
            throw new InvalidOperationException(name);
        Console.WriteLine("PASS " + name);
    }

    static StripLayout.Frame Frame(int appRight, int monitorLeft, int trayLeft, double scale)
    {
        var bar = new Rectangle(0, 1380, 2560, 60);
        var frame = new StripLayout.Frame
        {
            Bar = bar,
            Scale = scale,
            Tray = new Rectangle(trayLeft, bar.Y, bar.Right - trayLeft, bar.Height),
            Band = new Rectangle(755, bar.Y, appRight - 755, bar.Height)
        };
        frame.Occupied.Add(frame.Band);
        frame.Occupied.Add(frame.Tray);
        frame.Occupied.Add(new Rectangle(monitorLeft, bar.Y + 10, 197, 40));
        return frame;
    }

    static StripLayout.ButtonScan Scan(StripLayout.Frame frame, int startX = 699)
    {
        var scan = new StripLayout.ButtonScan(frame);
        scan.Start = new Rectangle(startX, frame.Bar.Y, 55, frame.Bar.Height);
        scan.Items.Add(scan.Start);
        return scan;
    }

    static void TaskbarChanges()
    {
        // The tray moves first. The adjacent speed widget follows a few frames later.
        foreach (double scale in new[] { 1.0, 1.25, 1.5, 2.0 })
        {
            int shift = (int)(32 * scale), pad = (int)Math.Ceiling(4 * scale);
            var normal = Frame(1740, 2004, 2199, scale);
            var recording = Frame(1740, 2004 - shift, 2199 - shift, scale);
            var states = new[] { Frame(1740, 2004, 2199 - shift, scale), recording,
                Frame(1740, 2004 - shift, 2199, scale), normal };
            var scan = Scan(normal);
            foreach (bool byStart in new[] { false, true })
            {
                var plan = new StripLayout.Placement();
                var initial = plan.Next(normal, scan, Rectangle.Empty, 0, true, byStart);
                int expected = byStart ? scan.Start.Left - (int)Math.Ceiling(8 * scale) : 2004 - pad;
                bool steady = !initial.IsEmpty && initial.Right == expected;
                var current = initial;
                for (int i = 0; i < 80; i++)
                {
                    var next = states[i % states.Length];
                    current = plan.Next(next, scan, current, 60L * (i + 1), true, byStart);
                    steady &= current.Right == (byStart || i % 4 == 3 ? expected : expected - shift);
                    steady &= !next.WithButtons(scan).Exists(current.IntersectsWith);
                    if (byStart) steady &= current == initial;
                }
                Check(steady, (byStart ? "Start" : "tray") + " placement across 20 mic cycles at " + scale * 100 + "%");
            }
        }

        var p = new StripLayout.Placement();
        var f = Frame(1860, 2004, 2199, 1.25);
        var first = p.Next(f, Scan(f), Rectangle.Empty, 0, true, false);
        var mic = Frame(1860, 1964, 2159, 1.25);
        var second = p.Next(mic, Scan(mic), first, 1500, true, false);
        Check(first.Width == 125 && first.Right == 1999 && second.Left == 1865 && second.Right == 1959,
            "tight tray position with and without a microphone");
        var cold = new StripLayout.Placement().Next(mic, Scan(mic), Rectangle.Empty, 0, true, false);
        Check(cold == second, "first launch while recording");
        var smaller = Frame(1888, 1964, 2159, 1.25);
        var tight = p.Next(smaller, Scan(smaller), second, 1510, true, false);
        Check(tight.Left == 1893 && tight.Width == 66 && tight.Right == 1959, "narrow gap keeps both numbers");
        var wide = Frame(1730, 1964, 2159, 1.25);
        var start = p.Next(wide, Scan(wide), tight, 1600, true, false);
        var mid = p.Next(wide, Scan(wide), start, 1660, true, false);
        var end = p.Next(wide, Scan(wide), mid, 1780, true, false);
        Check(start == tight && mid.Width > start.Width && mid.Width < end.Width &&
            end.Width == 125 && mid.Right == end.Right && end.Right == 1959, "smooth recovery without widening the gap");
        Check(p.Next(f, Scan(f), end, 1790, true, false) == first, "immediate return with the speed widget");
        var burst = Frame(1730, 1890, 2085, 1.25);
        var safety = p.Next(burst, Scan(burst), first, 1800, true, false);
        Check(!safety.IsEmpty && safety.Right == 1885, "immediate avoidance of large jumps");
        var full = Scan(burst);
        full.Items.Add(burst.Bar);
        var none = p.Next(burst, full, safety, 1810, true, true);
        Check(none.IsEmpty, "no overlap on a full taskbar");

        var pair = new StripLayout.Placement();
        var idle = Frame(1860, 2044, 2239, 1.25);
        var idleBox = pair.Next(idle, Scan(idle), Rectangle.Empty, 0, true, false);
        var one = pair.Next(f, Scan(f), idleBox, 100, true, false);
        var early = Frame(1860, 2004, 2159, 1.25);
        var two = pair.Next(early, Scan(early), one, 200, true, false);
        var settled = pair.Next(mic, Scan(mic), two, 275, true, false);
        Check(idleBox.Right == 2039 && one == first && two == second && two == settled, "two tray icons in succession");
        pair.Next(f, Scan(f), settled, 300, true, false);
        pair.Next(early, Scan(early), first, 370, true, false);
        Check(pair.Next(early, Scan(early), second, 580, true, false) == first, "false movement prediction expires");

        var previous = Scan(mic);
        previous.Items.Add(new Rectangle(1720, 1380, 175, 60));
        var combined = smaller.WithButtons(previous);
        Check(combined.Exists(r => r.Right == 1923), "new app buttons protected during pending scan");
        var dock = new StripLayout.Placement();
        var left = dock.Next(f, Scan(f), Rectangle.Empty, 0, true, true);
        Check(left.Right == 689 && left.Width == 125, "position measured from Start hit area");
        var changed = Frame(1888, 2004, 2199, 1.25);
        changed.Occupied.Remove(changed.Band);
        changed.Band = new Rectangle(727, 1380, 1161, 60);
        changed.Occupied.Add(changed.Band);
        var moved = dock.Next(changed, Scan(f), left, 20, true, true);
        Check(moved.Right == 661 && dock.Next(changed, Scan(changed, 671), moved, 200, true, true) == moved,
            "protect Start as centered apps move left before remeasurement");
        var widget = Scan(f);
        widget.Items.Add(new Rectangle(0, 1380, 602, 60));
        var compressed = dock.Next(f, widget, moved, 300, false, true);
        Check(compressed.Left == 607 && compressed.Right == 689, "respect widgets to the left of Start");
        Check(dock.Next(f, Scan(f), compressed, 310, false, true) == left, "reduced motion skips width animation");
        Check(dock.Next(f, Scan(f, 0), left, 400, true, true) == first, "left-aligned Start uses a safe gap");
        Check(dock.Next(f, new StripLayout.ButtonScan(f), first, 410, true, true) == first, "no Start ID fallback");
        Check(dock.Next(f, Scan(f), first, 420, true, true) == left &&
            dock.Next(f, Scan(f), left, 430, true, false) == first, "switch sides without crossing other buttons");
    }

    [STAThread]
    static int Main()
    {
        try
        {
            var temporary = Path.Combine(Path.GetTempPath(), "CodexMeter-" + Guid.NewGuid().ToString("N"));
            var link = new LoginShortcut(temporary, System.Reflection.Assembly.GetExecutingAssembly().Location);
            string problem;
            Check(!link.Read(out problem) && problem == null, "startup off by default");
            Check(link.Set(true, out problem) && link.Read(out problem), "create and verify isolated login shortcut");
            var conflict = new LoginShortcut(temporary, Path.Combine(temporary, "Other.exe"));
            Check(!conflict.Set(true, out problem) && problem != null && link.Read(out problem), "preserve unrelated shortcut");
            Check(!link.Set(false, out problem) && problem == null, "disable isolated login shortcut");
            Directory.Delete(temporary);
            var bar = new Rectangle(0, 960, 1600, 40);
            var taken = new List<Rectangle>
            {
                new Rectangle(0, 960, 960, 40),
                new Rectangle(1360, 960, 240, 40)
            };
            var slot = StripLayout.Gap(bar, taken, 1);
            Check(slot.Width == 100 && slot.Right < 1360 && slot.Left > 960, "taskbar gap");
            Check(StripLayout.Gap(bar, new List<Rectangle> { bar }, 1.25).IsEmpty, "no space on taskbar");
            TaskbarChanges();
            Meter.Demo(link);
            return 0;
        }
        catch (Exception e)
        {
            Console.Error.WriteLine(e);
            return 1;
        }
    }
}

// Render the actual controls off-screen. No access to Codex or the real Startup folder.
partial class Meter
{
    static void ImageOf(FrameworkElement element, double width, double height, string name)
    {
        var size = new Size(width, height);
        element.Measure(size);
        element.Arrange(new Rect(size));
        element.UpdateLayout();
        var image = new RenderTargetBitmap((int)width * 2, (int)height * 2, 192, 192, PixelFormats.Pbgra32);
        image.Render(element);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(image));
        using (var file = File.Create(Path.Combine(AppDomain.CurrentDomain.BaseDirectory, name + ".png")))
            encoder.Save(file);
    }

    internal static void Demo(LoginShortcut link)
    {
        Tests.Check(N(-1) == "—" && N(9999) == Lang.Pick("9999", "10K") && N(10000) == Lang.Pick("1万", "10K") && N(100000000) == Lang.Pick("1亿", "100M") && N(2147483648L) == Lang.Pick("21.47亿", "2.15B"), "localized units above Int32");
        var m = new Meter(true);
        m.Content = null;
        m.startup = link;
        Tests.Check(m.stripMode && m.Mode == 2, "taskbar and all-time defaults");
        Tests.Check(!m.byStart && !PreferStart(new string[13]) && !PreferStart(new string[14]), "old settings keep tray placement");
        var state = new string[14];
        state[13] = "True";
        Tests.Check(PreferStart(state), "restore Start position");
        m.SelectPosition(true);
        Tests.Check(m.byStart, "select Start position");
        m.SelectPosition(false);
        Tests.Check(!m.byStart, "restore tray position");
        m.ToggleSettings(true);
        Tests.Check(m.prefs.Height >= Math.Min(450, SystemParameters.WorkArea.Height - 280), "settings with zero pinned threads");
        m.ToggleSettings(false);
        m.rows = new List<Row>
        {
            new Row
            {
                Id = "A",
                Name = Lang.Pick("城市天气看板", "Weather dashboard"),
                Total = 58200000,
                Today = 310000
            },
            new Row
            {
                Id = "B",
                Name = Lang.Pick("旅行相册", "Travel album"),
                Total = 42190000,
                Today = 182000
            },
            new Row
            {
                Id = "C",
                Name = Lang.Pick("个人博客", "Personal blog"),
                Total = 24900000,
                Today = 73500
            },
            new Row
            {
                Id = "D",
                Name = Lang.Pick("阅读清单", "Reading list"),
                Total = 12800000,
                Today = 9180
            },
            new Row
            {
                Id = "E",
                Name = Lang.Pick("图标设计", "Icon design"),
                Total = 9300000,
                Today = 0
            },
            new Row
            {
                Id = "F",
                Name = Lang.Pick("旧版主页", "Old homepage"),
                Total = 17610000,
                History = true
            }
        };
        m.last = DateTime.Now;
        m.quota = new Limits
        {
            Label = Lang.Pick("周额度剩余", "Weekly quota left"),
            Left = 76,
            At = m.last,
            End = m.last.AddDays(2),
            Reset = m.last.AddDays(2).ToString(Lang.Pick("M 月 d 日  HH:mm", "'Resets' MMM d, HH:mm"), System.Globalization.CultureInfo.InvariantCulture) + Lang.Pick(" 重置", ""),
            Extra = Lang.Pick("5 小时剩余 92%", "5 h · 92% left")
        };
        m.Settle();
        m.RenderRows();
        m.ShowLimit();
        Tests.Check(m.SumTokens() == 165000000, "all-time includes past pins");
        System.Windows.Documents.TextElement.SetFontFamily(m.host, m.FontFamily);
        ImageOf(m.host, m.Width, m.Height, "panel");
        m.ToggleSettings(true);
        ImageOf(m.host, m.Width, m.Height, "settings");
        m.ToggleSettings(false);
        m.BuildTile(false);
        m.SizeTile(100);
        m.PaintTile();
        Tests.Check(m.tileWeekly.Text == "76%" && m.tileTotal.Text == Lang.Pick("1.65亿", "165M"), "localized taskbar readings");
        var frame = new Border
        {
            Background = StripColor("#202730"),
            Child = m.tileRoot,
            Padding = new Thickness(8, 4, 8, 4),
            CornerRadius = new CornerRadius(9)
        };
        ImageOf(frame, 116, 46, "taskbar");
        foreach (double width in new[] { 100.0, 96.8, 84.8, 75.2, 67.2, 52.0 })
        {
            m.BuildTile(false);
            m.SizeTile(width);
            m.tileRoot.Measure(new Size(width, 38));
            m.tileRoot.Arrange(new Rect(0, 0, width, 38));
            m.tileRoot.UpdateLayout();
            Tests.Check(m.tileIcon.Visibility == Visibility.Visible && m.tileIcon.ActualWidth >= 10 &&
                m.tileArc.Data != null && !m.tileArc.Data.Bounds.IsEmpty && m.tileWeekly.Text == "76%" &&
                m.tileTotal.Text == Lang.Pick("1.65亿", "165M") &&
                (width < 92 || (m.tileLabel.Text == Lang.Pick("周剩余", "Wk left") && m.tileLabel.Visibility == Visibility.Visible)),
                "ring and readings at width " + width);
        }
        m.mini = true;
        m.Place(0, 0);
        m.Settle();
        ImageOf(m.host, CW, CH, "compact");
        m.pinnedOnly = true;
        Tests.Check(m.SumTokens() == 147390000, "current pins exclude history");
        m.today = true;
        Tests.Check(m.SumTokens() == 574680, "today excludes history");
        m.rows[0].Total += 2200000000L;
        m.today = m.pinnedOnly = false;
        Tests.Check(m.SumTokens() == 2365000000L, "64-bit cumulative total");
        m.quota.Label = Lang.Pick("每日额度剩余", "Daily quota left");
        m.PaintTile();
        Tests.Check(m.tileWeekly.Text == "—", "no weekly estimate from a daily window");
    }
}
