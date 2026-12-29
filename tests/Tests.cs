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

    static void TaskbarChanges()
    {
        // The tray icon arrives first. The adjacent speed widget follows a few frames later.
        foreach (double scale in new[] { 1.0, 1.25, 1.5, 2.0 })
        {
            int shift = (int)(32 * scale);
            var plan = new StripLayout.Placement();
            var normal = Frame(1740, 2004, 2199, scale);
            var recording = Frame(1740, 2004 - shift, 2199 - shift, scale);
            var states = new[] { Frame(1740, 2004, 2199 - shift, scale), recording,
                Frame(1740, 2004 - shift, 2199, scale), normal };
            var initial = plan.Next(normal, normal.Occupied, Rectangle.Empty, 0, true);
            bool steady = !initial.IsEmpty && initial.Right <= recording.TrayEdge() - 4 * scale;
            var current = initial;
            for (int i = 0; i < 80; i++)
            {
                var next = states[i % states.Length];
                current = plan.Next(next, next.Occupied, current, 2000L * i, true);
                steady &= initial == current && !next.Occupied.Exists(current.IntersectsWith);
            }
            Check(steady, "stable across 20 microphone cycles at " + scale * 100 + "%");
        }

        var p = new StripLayout.Placement();
        var f = Frame(1860, 2004, 2199, 1.25);
        var first = p.Next(f, f.Occupied, Rectangle.Empty, 0, true);
        var mic = Frame(1860, 1964, 2159, 1.25);
        var second = p.Next(mic, mic.Occupied, first, 1500, true);
        Check(first == second && second.Left == 1865 && second.Right == 1959, "94-pixel gap stays on the right");
        var cold = new StripLayout.Placement().Next(mic, mic.Occupied, Rectangle.Empty, 0, true);
        Check(cold.Left >= 1865 && cold.Right <= 1959, "first launch while recording");
        var smaller = Frame(1888, 1964, 2159, 1.25);
        var tight = p.Next(smaller, smaller.Occupied, second, 1510, true);
        Check(tight.Left >= 1893 && tight.Width >= 65 && tight.Right <= 1959, "narrow gap keeps both numbers");
        var wide = Frame(1730, 2004, 2199, 1.25);
        var hold = p.Next(wide, wide.Occupied, tight, 1600, true);
        var start = p.Next(wide, wide.Occupied, hold, 2700, true);
        var mid = p.Next(wide, wide.Occupied, start, 2760, true);
        var end = p.Next(wide, wide.Occupied, mid, 2880, true);
        Check(hold == tight && start == hold && mid.Width > start.Width && mid.Width < end.Width &&
            end.Width == 140 && mid.Right == end.Right, "stable delay and smooth recovery within one gap");
        var burst = Frame(1730, 1890, 2085, 1.25);
        var safety = p.Next(burst, burst.Occupied, end, 2890, true);
        Check(!safety.IsEmpty && safety.Right <= 1885, "immediate avoidance beyond reserve");
        var none = p.Next(burst, new List<Rectangle> { burst.Bar }, safety, 2900, true);
        Check(none.IsEmpty, "fallback when all space is occupied");
        // A second tray icon can arrive after the first has used all the reserve.
        // Move on the notification-area signal, before the widget moves.
        var pair = new StripLayout.Placement();
        var idle = Frame(1860, 2044, 2239, 1.25);
        var idleBox = pair.Next(idle, idle.Occupied, Rectangle.Empty, 0, true);
        var one = pair.Next(f, f.Occupied, idleBox, 100, true);
        var early = Frame(1860, 2004, 2159, 1.25);
        var two = pair.Next(early, early.Occupied, one, 200, true);
        var settled = pair.Next(mic, mic.Occupied, two, 275, true);
        Check(one == idleBox && two == settled && two.Left >= 1865 && two.Right <= 1959, "two tray icons in succession");

        var previousButtons = new List<Rectangle> { new Rectangle(1720, 1380, 175, 60) };
        var combined = smaller.WithButtons(mic, previousButtons);
        Check(combined.Exists(r => r.Right == 1923), "new app buttons protected during pending scan");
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
            Check(slot.Width == 112 && slot.Right < 1360 && slot.Left > 960, "taskbar gap");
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
        m.SizeTile(112);
        m.PaintTile();
        Tests.Check(m.tileWeekly.Text == "76%" && m.tileTotal.Text == Lang.Pick("1.65亿", "165M"), "localized taskbar readings");
        var frame = new Border
        {
            Background = StripColor("#202730"),
            Child = m.tileRoot,
            Padding = new Thickness(8, 4, 8, 4),
            CornerRadius = new CornerRadius(9)
        };
        ImageOf(frame, 128, 46, "taskbar");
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
