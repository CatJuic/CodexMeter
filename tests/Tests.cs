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
        using (var file = File.Create(Path.Combine("build", name + ".png")))
            encoder.Save(file);
    }

    internal static void Demo(LoginShortcut link)
    {
        Tests.Check(N(-1) == "—" && N(9999) == "9999" && N(10000) == "1万" && N(100000000) == "1亿" && N(2147483648L) == "21.47亿", "Chinese units above Int32");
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
                Name = "城市天气看板",
                Total = 58200000,
                Today = 310000
            },
            new Row
            {
                Id = "B",
                Name = "旅行相册",
                Total = 42190000,
                Today = 182000
            },
            new Row
            {
                Id = "C",
                Name = "个人博客",
                Total = 24900000,
                Today = 73500
            },
            new Row
            {
                Id = "D",
                Name = "阅读清单",
                Total = 12800000,
                Today = 9180
            },
            new Row
            {
                Id = "E",
                Name = "图标设计",
                Total = 9300000,
                Today = 0
            },
            new Row
            {
                Id = "F",
                Name = "旧版主页",
                Total = 17610000,
                History = true
            }
        };
        m.last = DateTime.Now;
        m.quota = new Limits
        {
            Label = "周额度剩余",
            Left = 76,
            At = m.last,
            End = m.last.AddDays(2),
            Reset = m.last.AddDays(2).ToString("M 月 d 日  HH:mm") + " 重置",
            Extra = "5 小时剩余 92%"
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
        m.quota.Label = "每日额度剩余";
        m.PaintTile();
        Tests.Check(m.tileWeekly.Text == "—", "no weekly estimate from a daily window");
    }
}
