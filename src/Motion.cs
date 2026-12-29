using System;
using System.IO;
using System.Globalization;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Media.Animation;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Windows.Shapes;
using System.Runtime.InteropServices;
using Path = System.IO.Path;

class Gauge : FrameworkElement
{
    public static readonly DependencyProperty RatioProperty = DependencyProperty.Register("Ratio", typeof(double), typeof(Gauge), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));
    public double Ratio
    {
        get
        {
            return (double)GetValue(RatioProperty);
        }

        set
        {
            SetValue(RatioProperty, value);
        }
    }

    public bool Caution;
    static Point At(double a, double r, double c)
    {
        return new Point(c + r * Math.Sin(a), c - r * Math.Cos(a));
    }

    protected override void OnRender(DrawingContext dc)
    {
        double c = Width / 2;
        bool tiny = c < 25;
        double r = c - (tiny ? 2 : 8), th = tiny ? 3 : 6;
        var center = new Point(c, c);
        var ink = Meter.B(Caution ? "#FFC77E" : "#72E5C1");
        if (!tiny)
            for (int i = 0; i < 48; i++)
            {
                double theta = Math.PI * i / 24;
                dc.DrawLine(new Pen(Meter.B(i % 4 == 0 ? "#9CB9BE" : "#4B636E"), 1.1), At(theta, c - 1, c), At(theta, c - (i % 4 == 0 ? 5 : 3), c));
            }

        dc.DrawEllipse(null, new Pen(Meter.B("#314454"), th), center, r, r);
        var p = new Pen(Caution ? ink : Meter.Grad("#60EAC5", "#67B9FB"), th)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round
        };
        double angle = Math.Min(.99999, Ratio) * 2 * Math.PI;
        if (angle <= 0)
            return;
        var g = new StreamGeometry();
        using (var w = g.Open())
        {
            w.BeginFigure(At(0, r, c), false, false);
            w.ArcTo(At(angle, r, c), new Size(r, r), 0, angle > Math.PI, SweepDirection.Clockwise, true, false);
        }

        dc.DrawGeometry(null, p, g);
        if (!tiny)
            dc.DrawEllipse(Meter.B("#EEFFFB"), new Pen(ink, 1.4), At(angle, r, c), 3.3, 3.3);
    }
}

partial class Meter : Window
{
    const double W = 366, CW = 240, CH = 52;
    const string white = "#F5F8FF", mint = "#70E5C1", dim = "#A5B6C9", warm = "#FFCB83";
    static int theme = 2;
    int waitIndex = 1;
    static readonly int[] waits =
    {
        600,
        1200,
        2500
    };
    static readonly string[] titles =
    {
        Lang.Pick("潮汐薄荷", "Mint Tide"),
        Lang.Pick("冰川蓝", "Glacier"),
        Lang.Pick("月光紫", "Moonlight"),
        Lang.Pick("琥珀夜", "Amber"),
        Lang.Pick("杏仁奶", "Almond"),
        Lang.Pick("樱花雾", "Cherry Mist")
    };
    // background, depth, elevated, tint, ink, secondary, accent, gradient, line, border, selected, warning
    static readonly string[][] palettes =
    {
        "111D29 10141F 19343C 1B263D F5F8FF A5B6C9 70E5C1 67B9FB 253241 394954 2B4351 FFCB83".Split(' '),
        "F8FAFF EFF5FF DEEDFF E5F2FF 162D53 475E80 145BCD 3486EA D6E1F2 B8CBE6 D3E5FF A64617".Split(' '),
        "231E38 16152A 3E355A 31264C FAF6FF BDB6DA CFACFF 9189FF 393251 5D537A 493B65 FFC184".Split(' '),
        "201F1D 111213 3C3327 2E2922 FFF8EB C8BBA5 FFC362 F0854D 383531 564B3B 51402B FFA793".Split(' '),
        "FFF9EE F6ECDD F3E5D2 F9E4CD 3F2F27 725B50 A14520 D59048 E6D6C2 CAB49D EED8BF 99381F".Split(' '),
        "FFF9FC F9EFF6 F7DFE9 F1E6FE 482C43 805C76 A53169 CD71A5 EAD9E5 D9B8CF F1D3E3 A33534".Split(' ')
    };
    static string Paint(string x)
    {
        if (theme == 0 || x == "Transparent")
            return x;
        int k;
        switch (x)
        {
            case "#111D29":
            case "#0E151F":
            case "#101D28":
                k = 0;
                break;
            case "#10141F":
            case "#121A2C":
            case "#090F19":
                k = 1;
                break;
            case "#19343C":
            case "#172836":
            case "#16313A":
            case "#344654":
            case "#233546":
                k = 2;
                break;
            case "#1B263D":
                k = 3;
                break;
            case "#F5F8FF":
                k = 4;
                break;
            case "#A5B6C9":
            case "#9CB9BE":
            case "#4B5A6B":
                k = 5;
                break;
            case "#70E5C1":
            case "#72E5C1":
            case "#60EAC5":
            case "#2DAC91":
                k = 6;
                break;
            case "#67B9FB":
            case "#66ADD8":
                k = 7;
                break;
            case "#253241":
            case "#314454":
            case "#283441":
            case "#3A5260":
                k = 8;
                break;
            case "#394954":
            case "#374957":
            case "#466072":
            case "#4B636E":
            case "#485868":
                k = 9;
                break;
            case "#2B4351":
                k = 10;
                break;
            case "#FFC77E":
            case "#FFCB83":
                k = 11;
                break;
            default:
                return x;
        }

        return "#" + palettes[theme][k];
    }

    static Brush Raw(string hex)
    {
        return (Brush)new BrushConverter().ConvertFrom("#" + hex);
    }

    static bool reduce;
    static void Press(FrameworkElement b, Action click, double down = .94, double hover = 1.025)
    {
        b.Cursor = Cursors.Hand;
        var scale = new ScaleTransform(1, 1);
        b.RenderTransformOrigin = new Point(.5, .5);
        b.RenderTransform = scale;
        Action<double, int> go = (dest, ms) =>
        {
            Ease(scale, ScaleTransform.ScaleXProperty, dest, ms);
            Ease(scale, ScaleTransform.ScaleYProperty, dest, ms);
        };
        b.MouseEnter += (s, e) => go(b.IsMouseCaptured ? down : hover, 170);
        b.MouseLeave += (s, e) => go(1, 210);
        b.MouseLeftButtonDown += (s, e) =>
        {
            e.Handled = true;
            b.CaptureMouse();
            go(down, 90);
        };
        b.LostMouseCapture += (s, e) => go(b.IsMouseOver ? hover : 1, 200);
        b.MouseLeftButtonUp += (s, e) =>
        {
            e.Handled = true;
            if (!b.IsMouseCaptured)
                return;
            var pt = e.GetPosition(b);
            bool ok = pt.X >= 0 && pt.Y >= 0 && pt.X < b.ActualWidth && pt.Y < b.ActualHeight;
            b.ReleaseMouseCapture();
            go(ok ? hover : 1, 240);
            if (ok)
                click();
        };
    }

    ScrollViewer prefs;
    bool settingsOpen;
    void Preferences()
    {
        var list = new StackPanel
        {
            Margin = new Thickness(2, 5, 2, 6)
        };
        var title = G(35);
        list.Children.Add(title);
        Put(title, T(Lang.Pick("用量监控设置", "Settings"), 14, white, true), 0);
        var close = Btn("M3 9 L7 13 15 5", Lang.Pick("完成", "Done"), () => ToggleSettings(false));
        Put(title, close, 0, true);
        var tiles = new System.Windows.Controls.Primitives.UniformGrid
        {
            Columns = 2,
            Rows = 3
        };
        list.Children.Add(tiles);
        for (int i = 0; i < palettes.Length; i++)
        {
            int k = i;
            var p = palettes[k];
            var card = Box("Transparent", 11);
            card.Margin = new Thickness(3);
            card.Padding = new Thickness(8, 6, 8, 6);
            card.BorderThickness = new Thickness(1.5);
            card.BorderBrush = B(k == theme ? mint : "#394954");
            card.Background = new LinearGradientBrush(((SolidColorBrush)Raw(p[0])).Color, ((SolidColorBrush)Raw(p[3])).Color, 16);
            var sw = G(40);
            card.Child = sw;
            var name = T(titles[k], 12.5, white, true);
            name.Foreground = Raw(p[4]);
            Put(sw, name, 1, false, -19);
            for (int j = 0; j < 3; j++)
            {
                var dot = Box("Transparent", 6);
                dot.Width = 27;
                dot.Height = 7;
                dot.Background = Raw(p[new int[] { 6, 7, 9 }[j]]);
                Put(sw, dot, 1 + 31 * j, false, 22);
            }

            if (k == theme)
            {
                var check = Sign("M3 9L7 13 15 5", mint);
                Put(sw, check, 1, true);
            }

            card.MouseEnter += (s, e) => card.BorderBrush = B(mint);
            card.MouseLeave += (s, e) => card.BorderBrush = B(k == theme ? mint : "#394954");
            Press(card, () => Choose(k), .96, 1.02);
            tiles.Children.Add(card);
        }

        var ease = G(36);
        list.Children.Add(ease);
        Put(ease, T(Lang.Pick("减少动态效果", "Reduce motion"), 12.5, white), 3);
        var track = Box(reduce ? "#2DAC91" : "#485868", 9);
        track.Width = 32;
        track.Height = 18;
        var ball = Box("#FFFFFF", 8);
        ball.Height = ball.Width = 14;
        ball.HorizontalAlignment = HorizontalAlignment.Left;
        ball.Margin = new Thickness(reduce ? 16 : 2, 0, 0, 0);
        track.Child = ball;
        Put(ease, track, 5, true);
        ease.Background = Brushes.Transparent;
        Press(ease, () =>
        {
            reduce = !reduce;
            motion = !reduce && SystemParameters.ClientAreaAnimation;
            Save();
            Preferences();
        }, .99, 1);
        var delay = G(38);
        list.Children.Add(delay);
        Put(delay, T(Lang.Pick("移开后收起", "Hide after"), 12.5, white), 3);
        for (int i = 0; i < 3; i++)
        {
            int j = i;
            var choice = Box(j == waitIndex ? "#2B4351" : "#253241", 8);
            choice.Width = 60;
            choice.Height = 28;
            var num = T((waits[j] / 1000.0).ToString("0.0") + Lang.Pick(" 秒", " s"), 12, j == waitIndex ? mint : white, j == waitIndex);
            num.HorizontalAlignment = HorizontalAlignment.Center;
            choice.Child = num;
            Press(choice, () =>
            {
                waitIndex = j;
                Save();
                Preferences();
            });
            Put(delay, choice, 4 + (2 - i) * 65, true);
        }

        list.Children.Add(Option(Lang.Pick("任务栏常驻用量", "Show usage in the taskbar"), stripMode, b => SetSurface(b)));
        if (stripMode)
            list.Children.Add(PositionOption());
        list.Children.Add(StartupOption());
        list.Children.Add(Option(stripMode ? Lang.Pick("点 × 收起面板", "Close button hides the panel") : Lang.Pick("点 × 收至系统托盘", "Close button sends to tray"), toTray, b =>
        {
            toTray = b;
            CloseHint();
        }));
        if (!stripMode)
            list.Children.Add(Option(Lang.Pick("显示普通任务栏图标", "Show a regular taskbar icon"), onTaskbar, b =>
            {
                onTaskbar = b;
                ShowInTaskbar = b;
            }));
        var note = T(stripMode ? Lang.Pick("关闭「任务栏常驻用量」可切回桌面悬浮窗。", "Turn off taskbar usage to use the floating widget.") : Lang.Pick("右键托盘图标也可以切换显示方式。", "You can also switch views from the tray menu."), 11.5, dim);
        note.Margin = new Thickness(3, 7, 0, 0);
        list.Children.Add(note);
        prefs.Content = list;
    }

    void ToggleSettings(bool show)
    {
        if (sliding)
            return;
        settingsOpen = show;
        Fit();
        scroll.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
        prefs.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
        if (show)
            Preferences();
        if (motion)
        {
            FrameworkElement el = show ? prefs : scroll;
            el.BeginAnimation(OpacityProperty, null);
            el.Opacity = .22;
            Ease(el, OpacityProperty, 1, 250);
            var tr = new TranslateTransform(0, 6);
            el.RenderTransform = tr;
            Ease(tr, TranslateTransform.YProperty, 0, 290);
        }

        CheckLeave();
    }

    void Choose(int n)
    {
        if (n == theme)
            return;
        theme = n;
        Save();
        var oldMotion = motion;
        motion = false;
        host.Children.Clear();
        lines.Clear();
        selector = new TranslateTransform();
        knob = new TranslateTransform();
        Construct();
        Fit();
        Settle();
        ToggleSettings(true);
        motion = oldMotion;
        if (motion)
        {
            expanded.Opacity = .78;
            Ease(expanded, OpacityProperty, 1, 240);
        }
    }

    public static Brush B(string color)
    {
        color = Paint(color);
        var b = (SolidColorBrush)new BrushConverter().ConvertFrom(color);
        b.Freeze();
        return b;
    }

    public static Brush Grad(string a, string b)
    {
        return new LinearGradientBrush(((SolidColorBrush)B(a)).Color, ((SolidColorBrush)B(b)).Color, 16);
    }

    static TextBlock T(string value, double size, string color, bool bold = false)
    {
        return new TextBlock
        {
            Text = value,
            FontSize = size,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            Foreground = B(color),
            VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis
        };
    }

    static Border Box(string color, double radius)
    {
        return new Border
        {
            CornerRadius = new CornerRadius(radius),
            Background = B(color)
        };
    }

    static Grid G(double h)
    {
        return new Grid
        {
            Height = h
        };
    }

    static void Put(Panel g, FrameworkElement u, double x, bool right = false, double y = 0)
    {
        u.HorizontalAlignment = right ? HorizontalAlignment.Right : HorizontalAlignment.Left;
        u.Margin = new Thickness(right ? 0 : x, Math.Max(0, y), right ? x : 0, Math.Max(0, -y));
        g.Children.Add(u);
    }

    static Canvas Sign(string path, string color, double w = 18)
    {
        var c = new Canvas
        {
            Width = w,
            Height = 18
        };
        c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse(path), Stroke = B(color), StrokeThickness = 1.7, StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
        return c;
    }

    static bool motion = true;
    static void Ease(Animatable u, DependencyProperty dp, double to, int ms)
    {
        double from = (double)u.GetValue(dp);
        u.BeginAnimation(dp, null);
        u.SetValue(dp, to);
        if (motion && Math.Abs(to - from) > .00001)
            u.BeginAnimation(dp, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop });
    }

    static void Ease(UIElement u, DependencyProperty dp, double to, int ms)
    {
        double from = (double)u.GetValue(dp);
        u.BeginAnimation(dp, null);
        u.SetValue(dp, to);
        if (motion && Math.Abs(to - from) > .00001)
            u.BeginAnimation(dp, new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut }, FillBehavior = FillBehavior.Stop });
    }

    static void Pop(TextBlock t, string value)
    {
        if (t.Text == value)
            return;
        t.Text = value;
        if (!motion || !t.IsVisible)
            return;
        var tr = new TranslateTransform(0, 4);
        t.RenderTransform = tr;
        Ease(tr, TranslateTransform.YProperty, 0, 250);
        t.Opacity = .55;
        Ease(t, OpacityProperty, 1, 200);
    }

    static void Hover(Border box, string color)
    {
        var tint = ((SolidColorBrush)B(color)).Color;
        var zero = Color.FromArgb(0, tint.R, tint.G, tint.B);
        var brush = new SolidColorBrush(zero);
        box.Background = brush;
        Action<bool> set = on =>
        {
            var dest = on ? tint : zero;
            if (!motion)
                brush.Color = dest;
            else
                brush.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(dest, TimeSpan.FromMilliseconds(on ? 110 : 210)));
        };
        box.MouseEnter += (o, e) => set(true);
        box.MouseLeave += (o, e) => set(false);
    }

    static Border Btn(string icon, string hint, Action action)
    {
        var b = Box("Transparent", 8);
        b.Width = 28;
        b.Height = 28;
        b.ToolTip = hint;
        b.Cursor = Cursors.Hand;
        b.Child = Sign(icon, dim);
        Hover(b, "#344654");
        Press(b, action, .88, 1.055);
        return b;
    }

    static string N(long n)
    {
        if (n < 0)
            return "—";
        if (Lang.English && n >= 1000)
        {
            decimal value = n;
            string[] units = { "K", "M", "B", "T" };
            int unit = 0;
            value /= 1000m;
            while (unit < units.Length - 1 && Math.Round(value, 2, MidpointRounding.AwayFromZero) >= 1000m)
            {
                unit++;
                value /= 1000m;
            }
            return Math.Round(value, 2, MidpointRounding.AwayFromZero).ToString("0.##", CultureInfo.InvariantCulture) + units[unit];
        }
        if (n < 10000)
            return n.ToString(CultureInfo.InvariantCulture);
        if (n < 100000000)
        {
            decimal wan = Math.Round(n / 10000m, 2, MidpointRounding.AwayFromZero);
            return wan >= 10000m ? "约1亿" : wan.ToString("0.##", CultureInfo.InvariantCulture) + "万";
        }

        return (n / 100000000m).ToString("0.##", CultureInfo.InvariantCulture) + "亿";
    }

    static string Exact(long n)
    {
        return n < 0 ? Lang.Pick("暂无数据", "Unavailable") : n.ToString("N0");
    }

    static string file = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "position.txt");
    List<Row> rows = new List<Row>();
    Limits quota;
    bool mini, today = false, busy, fetching, failed, auto = true, sliding, dragging, manualFold, testing = false;
    string error = "";
    DateTime last, request;
    DispatcherTimer tick = new DispatcherTimer(), fold = new DispatcherTimer(), open = new DispatcherTimer();
    Grid host = new Grid(), big, small, meterFace, numberLayer;
    Border expanded, compact, dayTab, allTab, autoButton, pin, refresh;
    StackPanel listing;
    TextBlock stamp, percent, reset, label, totals, caption, side, miniInfo, miniPct, dayText, pinText, allText, modeLabel, tokenTag;
    bool pinnedOnly;
    Gauge dial, smallDial;
    Ellipse ripple;
    ScrollViewer scroll;
    TranslateTransform selector = new TranslateTransform(), knob = new TranslateTransform();
    Border switchBack;
    double H = 630, anchorX, anchorY;
    bool initial = true;
    Dictionary<string, Line> lines = new Dictionary<string, Line>();
    class Line
    {
        public Border box, fill;
        public TextBlock name, val;
        public Row r;
        public double length = 0;
    }

    const string pinPath = "M6 2H13 M7 2V7L4 11H15L12 7V2 M9.5 11V16";
    void Construct()
    {
        Content = host;
        expanded = Box("#0E151F", 19);
        expanded.Background = Grad("#111D29", "#10141F");
        expanded.BorderThickness = new Thickness(1);
        expanded.BorderBrush = B("#394954");
        host.Children.Add(expanded);
        var stack = new StackPanel
        {
            Margin = new Thickness(15, 0, 15, 0)
        };
        expanded.Child = stack;
        big = G(49);
        stack.Children.Add(big);
        Drag(big);
        Put(big, Sign("M1 10 L6 10 10 2 15 16 19 7 22 10 25 10", mint, 26), 2);
        Put(big, T("Codex", 16, white, true), 36);
        autoButton = Btn("M0 0", "", () =>
        {
            auto = !auto;
            UpdateSwitch();
            Save();
            CheckLeave();
        });
        autoButton.Width = 96;
        var modeGrid = G(26);
        autoButton.Child = modeGrid;
        modeLabel = T(Lang.Pick("自动收起", "Auto-hide"), 12, dim);
        Put(modeGrid, modeLabel, 5);
        switchBack = Box("#485868", 8);
        switchBack.Height = 15;
        switchBack.Width = 27;
        var nub = Box("#FFFFFF", 7);
        nub.Height = nub.Width = 11;
        nub.HorizontalAlignment = HorizontalAlignment.Left;
        nub.RenderTransform = knob;
        switchBack.Child = nub;
        Put(modeGrid, switchBack, 5, true);
        Put(big, autoButton, 99, true);
        Put(big, Btn("M2 5H5M9 5H16M2 13H9M13 13H16M5 5A2 2 0 1 0 9 5A2 2 0 1 0 5 5M9 13A2 2 0 1 0 13 13A2 2 0 1 0 9 13", Lang.Pick("用量监控设置", "Settings"), () => ToggleSettings(!settingsOpen)), 198, true);
        pin = Btn(pinPath, "", () =>
        {
            Topmost = !Topmost;
            UpdateSwitch();
            Save();
        });
        Put(big, pin, 62, true);
        Put(big, Btn("M3 12L9 6 15 12", Lang.Pick("立即收起", "Collapse"), () =>
        {
            manualFold = true;
            Slide(true);
        }), 31, true);
        closeButton = Btn("M4 4L14 14M4 14L14 4", "", () =>
        {
            if (toTray && tray != null)
                HideMeter();
            else
                Close();
        });
        CloseHint();
        Put(big, closeButton, 0, true);
        var card = G(110);
        stack.Children.Add(card);
        var deck = Box("#172836", 15);
        deck.Background = Grad("#19343C", "#1B263D");
        deck.BorderBrush = B("#374957");
        deck.BorderThickness = new Thickness(1);
        card.Children.Add(deck);
        var face = G(108);
        face.Margin = new Thickness(1);
        face.Background = Brushes.Transparent;
        card.Children.Add(face);
        face.Cursor = Cursors.Hand;
        face.ToolTip = Lang.Pick("点击查看 Codex 账号额度和重置时间", "Open your Codex usage and reset times");
        Press(face, () =>
        {
            try
            {
                Process.Start(new ProcessStartInfo("https://chatgpt.com/codex/settings/usage") { UseShellExecute = true });
            }
            catch
            {
            }
        }, .979, 1.008);
        meterFace = G(88);
        meterFace.Width = 88;
        meterFace.VerticalAlignment = VerticalAlignment.Center;
        Put(face, meterFace, 12);
        dial = new Gauge
        {
            Width = 88,
            Height = 88,
            VerticalAlignment = VerticalAlignment.Center
        };
        meterFace.Children.Add(dial);
        numberLayer = G(88);
        meterFace.Children.Add(numberLayer);
        percent = T("—", 20, white, true);
        percent.Width = 74;
        percent.TextAlignment = TextAlignment.Center;
        numberLayer.Children.Add(percent);
        var details = G(108);
        face.Children.Add(details);
        label = T(Lang.Pick("周额度剩余", "Weekly quota left"), 15, white, true);
        Put(details, label, 116, false, -51);
        reset = T("", 12.5, dim);
        Put(details, reset, 116, false, 0);
        side = T("", 11.5, mint);
        Put(details, side, 116, false, 48);
        var arrow = Sign("M4 14L14 4M5 4H14V13", dim);
        Put(details, arrow, 13, true, -56);
        var arrowT = new TranslateTransform();
        arrow.RenderTransform = arrowT;
        face.MouseEnter += (s, e) => Ease(arrowT, TranslateTransform.XProperty, 3, 170);
        face.MouseLeave += (s, e) => Ease(arrowT, TranslateTransform.XProperty, 0, 180);
        var lower = new StackPanel();
        stack.Children.Add(lower);
        reveal = new UIElement[]
        {
            big,
            deck,
            details,
            lower
        };
        var top = G(63);
        lower.Children.Add(top);
        caption = T("", 11.5, dim);
        Put(top, caption, 3, false, -27);
        var tally = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center
        };
        totals = T("", 21, white, true);
        tokenTag = T("Tokens", 12, dim);
        tokenTag.Margin = new Thickness(8, 5, 0, 0);
        tally.Children.Add(totals);
        tally.Children.Add(tokenTag);
        Put(top, tally, 2, false, 17);
        var tabs = Box("#090F19", 10);
        tabs.Height = 33;
        tabs.Width = 164;
        Put(top, tabs, 0, true);
        var pane = G(33);
        tabs.Child = pane;
        var active = Box("#2B4351", 8);
        active.Height = 27;
        active.Width = 52;
        active.RenderTransform = selector;
        Put(pane, active, 3);
        dayText = T(Lang.Pick("今日", "Today"), 12.5, mint, true);
        pinText = T(Lang.Pick("置顶", "Pinned"), 12.5, white, true);
        allText = T(Lang.Pick("累计", "Total"), 12.5, white, true);
        dayTab = Tab(dayText, 0, Lang.Pick("当前置顶会话今天的用量", "Today's usage for currently pinned threads"));
        allTab = Tab(allText, 2, Lang.Pick("当前置顶和曾经置顶的用量，同一会话只计一次", "Current and former pins, counted once per thread"));
        Put(pane, dayTab, 3);
        Put(pane, Tab(pinText, 1, Lang.Pick("只看当前置顶会话的累计用量", "All-time usage for currently pinned threads")), 56);
        Put(pane, allTab, 109);
        scroll = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto
        };
        listing = new StackPanel();
        scroll.Content = listing;
        lower.Children.Add(scroll);
        prefs = new ScrollViewer
        {
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            Visibility = Visibility.Collapsed
        };
        lower.Children.Add(prefs);
        var foot = G(41);
        lower.Children.Add(foot);
        var divider = Box("#283441", 0);
        divider.Height = 1;
        divider.VerticalAlignment = VerticalAlignment.Top;
        foot.Children.Add(divider);
        stamp = T("", 11.5, dim);
        Put(foot, stamp, 3);
        refresh = Btn("M15 8 A6 6 0 1 0 14 13 M15 3V8H10", Lang.Pick("刷新项目和账号额度", "Refresh usage and quota"), () => Refresh(true));
        Put(foot, refresh, 0, true);
        compact = Box("#101D28", 26);
        compact.BorderThickness = new Thickness(1);
        compact.BorderBrush = B("#466072");
        compact.Background = Grad("#16313A", "#121A2C");
        compact.Height = CH;
        compact.Width = CW;
        compact.HorizontalAlignment = HorizontalAlignment.Left;
        compact.VerticalAlignment = VerticalAlignment.Top;
        host.Children.Add(compact);
        small = G(50);
        compact.Child = small;
        moveTint = HintTint();
        openTint = HintTint();
        moveZone = new Grid
        {
            Width = 103,
            HorizontalAlignment = HorizontalAlignment.Left,
            Background = Brushes.Transparent,
            Cursor = Cursors.SizeAll
        };
        expandZone = new Grid
        {
            Margin = new Thickness(103, 0, 0, 0),
            Background = Brushes.Transparent,
            Cursor = Cursors.Hand
        };
        moveZone.Children.Add(moveTint);
        expandZone.Children.Add(openTint);
        ripple = new Ellipse
        {
            Width = 31,
            Height = 31,
            Stroke = B(mint),
            StrokeThickness = 1.4,
            Opacity = 0,
            RenderTransformOrigin = new Point(.5, .5)
        };
        Put(small, ripple, 10.5);
        smallDial = new Gauge
        {
            Width = 32,
            Height = 32,
            VerticalAlignment = VerticalAlignment.Center
        };
        Put(small, smallDial, 10);
        pulseMark = Sign("M2 10H5L8 4 11 14 14 9H16", mint);
        Put(small, pulseMark, 17);
        moveMark = Sign("M9 1V17M1 9H17 M6 4L9 1 12 4 M6 14L9 17 12 14 M4 6L1 9 4 12 M14 6L17 9 14 12", mint);
        moveMark.Opacity = 0;
        moveMark.RenderTransformOrigin = new Point(.5, .5);
        moveMark.RenderTransform = gripSize = new ScaleTransform(.68, .68);
        Put(small, moveMark, 17);
        miniPct = T("—", 16, white, true);
        Put(small, miniPct, 50);
        var sep = Box("#3A5260", 1);
        sep.Height = 18;
        sep.Width = 1;
        Put(small, sep, 102);
        miniInfo = T("", Lang.English ? 11 : 12, white, true);
        miniInfo.MaxWidth = 95;
        Put(small, miniInfo, 114);
        var chevron = Sign("M3.5 6L9 11.5 14.5 6", mint);
        chevron.RenderTransformOrigin = new Point(.5, .5);
        var arrowMotion = new TransformGroup();
        arrowMotion.Children.Add(direction = new ScaleTransform());
        arrowMotion.Children.Add(arrowShift = new TranslateTransform());
        chevron.RenderTransform = arrowMotion;
        Put(small, chevron, 10, true);
        small.Children.Add(moveZone);
        small.Children.Add(expandZone);
        moveZone.MouseEnter += (s, e) =>
        {
            open.Stop();
            manualFold = false;
            HintMove(true);
        };
        moveZone.MouseLeave += (s, e) => HintMove(false);
        moveZone.MouseLeftButtonDown += (s, e) =>
        {
            e.Handled = true;
            if (!sliding)
                MoveWindow(moveZone);
        };
        expandZone.MouseEnter += (s, e) =>
        {
            HintOpen(true);
            CheckLeave();
        };
        expandZone.MouseLeave += (s, e) =>
        {
            open.Stop();
            HintOpen(false);
            if (!sliding)
                manualFold = false;
        };
        Press(expandZone, () =>
        {
            if (mini && !sliding && !dragging)
            {
                manualFold = false;
                Slide(false);
            }
        }, 1, 1);
        UpdateSwitch();
        RenderRows();
        ShowLimit();
    }

    Grid moveZone, expandZone;
    Border moveTint, openTint;
    Canvas pulseMark, moveMark;
    ScaleTransform gripSize, direction;
    TranslateTransform arrowShift;
    static Border HintTint()
    {
        return new Border
        {
            Background = B(mint),
            Opacity = 0,
            CornerRadius = new CornerRadius(21),
            Margin = new Thickness(4),
            IsHitTestVisible = false
        };
    }

    void HintMove(bool on)
    {
        Ease(moveTint, OpacityProperty, on ? (dragging ? .18 : .11) : 0, 150);
        Ease(pulseMark, OpacityProperty, on ? 0 : 1, 100);
        Ease(moveMark, OpacityProperty, on ? 1 : 0, 125);
        double size = on ? (dragging ? .83 : 1) : .68;
        Ease(gripSize, ScaleTransform.ScaleXProperty, size, 170);
        Ease(gripSize, ScaleTransform.ScaleYProperty, size, 170);
    }

    void HintOpen(bool on)
    {
        Ease(openTint, OpacityProperty, on ? .12 : 0, 140);
        Ease(arrowShift, TranslateTransform.YProperty, on ? direction.ScaleY * 2.8 : 0, 180);
    }

    void MoveWindow(Grid g)
    {
        dragging = true;
        open.Stop();
        fold.Stop();
        if (mini)
            HintMove(true);
        var cursor = g.Cursor;
        try
        {
            g.Cursor = Cursors.SizeAll;
            DragMove();
        }
        catch (InvalidOperationException)
        {
        }
        finally
        {
            g.Cursor = cursor;
            dragging = false;
        }

        if (mini)
        {
            Place(VisibleX, VisibleY);
            Fit();
            HintMove(moveZone.IsMouseOver);
            manualFold = expandZone.IsMouseOver;
        }
        else
        {
            anchorSet = false;
            Keep();
        }

        Save();
        CheckLeave();
    }

    void Drag(Grid g)
    {
        g.Background = Brushes.Transparent;
        g.Cursor = Cursors.Arrow;
        g.MouseLeftButtonDown += (s, e) =>
        {
            if (sliding)
                return;
            if (e.ClickCount > 1)
            {
                manualFold = !mini;
                Slide(!mini);
                return;
            }

            MoveWindow(g);
        };
    }

    void UpdateSwitch()
    {
        pin.Child = Sign(pinPath, Topmost ? mint : dim);
        pin.ToolTip = Topmost ? Lang.Pick("取消窗口置顶", "Stop keeping on top") : Lang.Pick("窗口置顶", "Keep on top");
        autoButton.ToolTip = auto ? Lang.Pick("移开鼠标后自动收起，点击桌面空白处立即收起", "Hide on mouse leave. Click empty desktop space to hide now.") : Lang.Pick("移开鼠标保持展开，点击桌面空白处立即收起", "Stay open on mouse leave. Click empty desktop space to hide.");
        switchBack.Background = B(auto ? "#2DAC91" : "#4B5A6B");
        modeLabel.Foreground = B(auto ? white : dim);
        Ease(knob, TranslateTransform.XProperty, auto ? 14 : 2, 160);
    }

    Border Tab(TextBlock text, int mode, string hint)
    {
        var b = Box("Transparent", 8);
        b.Width = 52;
        b.Height = 27;
        b.Cursor = Cursors.Hand;
        text.HorizontalAlignment = HorizontalAlignment.Center;
        b.Child = text;
        b.ToolTip = hint;
        Hover(b, "#233546");
        Press(b, () =>
        {
            if (Mode == mode)
                return;
            today = mode == 0;
            pinnedOnly = mode == 1;
            scroll.ScrollToTop();
            RenderRows();
            Save();
        }, .93, 1.03);
        return b;
    }

    int Mode
    {
        get
        {
            return today ? 0 : pinnedOnly ? 1 : 2;
        }
    }

    IEnumerable<Row> Scope()
    {
        return rows.Where(r => Mode == 2 || !r.History);
    }

    List<Row> VisibleRows()
    {
        return Scope().Where(r => r.Total >= 0).ToList();
    }

    long SumTokens()
    {
        return Scope().Sum(r => Math.Max(0L, Count(r)));
    }

    long Count(Row r)
    {
        return today ? r.Today : r.Total;
    }

    void RenderRows()
    {
        var view = VisibleRows();
        int active = view.Count(r => !r.History), past = view.Count - active;
        long sum = SumTokens();
        caption.Text = Mode == 2 ? Lang.Pick("置顶 ", "Pinned ") + active + Lang.Pick("  ·  历史 ", "  ·  Past ") + past : (today ? Lang.Pick("今日置顶  ·  ", "Today · Pinned  ") : Lang.Pick("当前置顶  ·  ", "Pinned  ")) + active;
        Pop(totals, N(sum));
        totals.ToolTip = Exact(sum) + Lang.Pick(" tokens（含缓存输入）", " tokens including cached input") + (Mode == 2 ? Lang.Pick("\n当前置顶  ", "\nPinned  ") + Exact(view.Where(r => !r.History).Sum(r => r.Total)) + Lang.Pick("\n历史置顶  ", "\nPast pins  ") + Exact(view.Where(r => r.History).Sum(r => r.Total)) + Lang.Pick("\n取消置顶时保留最后读数，重新置顶不重复计入。", "\nUnpinning keeps the last reading. Repinning counts the same thread once.") : "") + (Scope().Any(r => Count(r) < 0) ? Lang.Pick("\n有会话缺少用量记录，未计入合计。", "\nThreads without usage records are excluded.") : "");
        dayText.Foreground = B(Mode == 0 ? mint : dim);
        pinText.Foreground = B(Mode == 1 ? mint : dim);
        allText.Foreground = B(Mode == 2 ? mint : dim);
        Ease(selector, TranslateTransform.XProperty, 53 * Mode, 210);
        long max = Math.Max(1, view.Count == 0 ? 1 : view.Max(r => Count(r)));
        bool rebuild = listing.Children.Count != view.Count || view.Count == 0 || view.Where((r, i) => !lines.ContainsKey(r.Id) || listing.Children[i] != lines[r.Id].box).Any();
        if (rebuild)
        {
            listing.Children.Clear();
            lines.Clear();
        }

        foreach (var r in view)
        {
            Line entry;
            if (!lines.TryGetValue(r.Id, out entry))
            {
                entry = new Line();
                var g = G(32);
                entry.box = Box("Transparent", 7);
                entry.box.Child = g;
                Hover(entry.box, "#233546");
                listing.Children.Add(entry.box);
                lines.Add(r.Id, entry);
                entry.name = T("", 13, white);
                entry.name.Width = 163;
                Put(g, entry.name, 5);
                var nudge = new TranslateTransform();
                entry.name.RenderTransform = nudge;
                var line = Box("#253241", 3);
                line.Height = 5;
                line.Width = 64;
                Put(g, line, 173);
                var stretch = new ScaleTransform(1, 1);
                line.RenderTransformOrigin = new Point(.5, .5);
                line.RenderTransform = stretch;
                entry.box.MouseEnter += (o, e) =>
                {
                    Ease(stretch, ScaleTransform.ScaleYProperty, 1.6, 160);
                    stamp.Text = entry.r.History ? Lang.Pick("历史置顶    ", "Past pins    ") + Exact(entry.r.Total) + " tokens" : Lang.Pick("今日 ", "Today ") + Exact(entry.r.Today) + Lang.Pick("    累计 ", "    Total ") + Exact(entry.r.Total);
                };
                entry.box.MouseLeave += (o, e) =>
                {
                    Ease(stretch, ScaleTransform.ScaleYProperty, 1, 200);
                    Status();
                };
                Press(entry.box, () =>
                {
                    var tip = new ToolTip
                    {
                        Content = entry.box.ToolTip,
                        PlacementTarget = entry.box,
                        Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom,
                        StaysOpen = true,
                        Background = B("#1B263D"),
                        Foreground = B(white),
                        BorderBrush = B("#394954"),
                        Padding = new Thickness(12, 8, 12, 8)
                    };
                    tip.IsOpen = true;
                    var timeout = new DispatcherTimer
                    {
                        Interval = TimeSpan.FromSeconds(3)
                    };
                    timeout.Tick += (a, b) =>
                    {
                        timeout.Stop();
                        tip.IsOpen = false;
                    };
                    timeout.Start();
                }, .982, 1);
                entry.box.MouseEnter += (o, e) => Ease(nudge, TranslateTransform.XProperty, 3, 180);
                entry.box.MouseLeave += (o, e) => Ease(nudge, TranslateTransform.XProperty, 0, 180);
                entry.fill = Box(mint, 3);
                entry.fill.Background = Grad("#66ADD8", "#70E5C1");
                line.Child = entry.fill;
                entry.fill.Width = 0;
                entry.fill.HorizontalAlignment = HorizontalAlignment.Left;
                entry.val = T("", 13, white, true);
                Put(g, entry.val, 5, true);
                ToolTipService.SetInitialShowDelay(entry.box, 650);
                ToolTipService.SetShowDuration(entry.box, 45000);
            }

            entry.name.Text = (r.History ? Lang.Pick("历史 · ", "Past · ") : "") + r.Name;
            entry.name.Foreground = B(r.History ? dim : white);
            long count = Count(r);
            entry.length = count <= 0 ? 0 : Math.Max(2, 64.0 * count / max);
            Ease(entry.fill, WidthProperty, entry.length, 430);
            bool grew = entry.r != null && entry.r.Total >= 0 && entry.r.Total < r.Total;
            entry.r = r;
            Pop(entry.val, N(count));
            var ink = new SolidColorBrush(((SolidColorBrush)B(count > 0 ? white : dim)).Color);
            entry.val.Foreground = ink;
            if (grew && motion)
                ink.BeginAnimation(SolidColorBrush.ColorProperty, new ColorAnimation(((SolidColorBrush)B(mint)).Color, ink.Color, TimeSpan.FromMilliseconds(1400)));
            entry.box.ToolTip = r.Name + (r.History ? Lang.Pick("\n历史置顶 · 保留用量  ", "\nLast pinned total  ") + Exact(r.Total) : Lang.Pick("\n今日  ", "\nToday  ") + Exact(r.Today) + Lang.Pick("     累计  ", "     Total  ") + Exact(r.Total)) + (r.Snapshot ? Lang.Pick("\n正在使用上次记录", "\nShowing the last known reading") : "") + Lang.Pick("\n累计输入  ", "\nInput  ") + Exact(r.Input) + Lang.Pick("\n其中缓存  ", "\nOf which cached  ") + Exact(r.Cache) + Lang.Pick("\n累计输出  ", "\nOutput  ") + Exact(r.Output);
        }

        if (view.Count == 0)
            listing.Children.Add(T(last == DateTime.MinValue ? Lang.Pick("正在读取本地记录…", "Reading local data…") : Lang.Pick("请在 Codex 中置顶会话，或等待用量更新", "Pin a thread in Codex or wait for usage to update."), 12, dim));
        Status();
        ShowLimit();
    }

    void Status()
    {
        var unknown = Scope().Where(r => Count(r) < 0).ToList();
        string prefix = unknown.Count > 0 ? unknown.Count + Lang.Pick(" 条未计入  ·  ", " excluded  ·  ") : Scope().Any(r => r.Snapshot) ? Lang.Pick("含上次记录  ·  ", "Saved data  ·  ") : "";
        stamp.ToolTip = unknown.Count == 0 ? null : Lang.Pick("缺少可核实用量的会话\n", "No verified usage for these threads\n") + String.Join("\n", unknown.Select(r => r.Id));
        stamp.Text = error != "" ? error : last == DateTime.MinValue ? Lang.Pick("正在读取本机记录", "Reading local data…") : prefix + Lang.Pick("本机 ", "Local ") + last.ToString("HH:mm:ss") + Lang.Pick("   ·   每 5 秒更新", "   ·   Every 5 s");
        stamp.Foreground = B(error == "" ? dim : warm);
    }

    void ShowLimit()
    {
        bool valid = quota != null && quota.End > DateTime.Now;
        string val = valid ? quota.Left.ToString("0.#") + "%" : "—";
        bool stale = failed || valid && (DateTime.Now - quota.At).TotalMinutes > 2;
        string info = (today ? Lang.Pick("今日 ", "Today ") : pinnedOnly ? Lang.Pick("置顶 ", "Pinned ") : Lang.Pick("累计 ", "Total ")) + (last == DateTime.MinValue ? "—" : N(SumTokens()));
        Pop(miniInfo, error == "" ? info : Lang.Pick("本地数据异常", "Data error"));
        Pop(miniPct, val);
        miniPct.Foreground = B(stale || valid && quota.Left < 15 ? warm : white);
        label.Text = valid ? quota.Label : Lang.Pick("账号额度剩余", "Quota left");
        Pop(percent, val);
        foreach (var gauge in new[]
        {
            dial,
            smallDial
        }

        )
        {
            gauge.Caution = stale || valid && quota.Left < 15;
            gauge.InvalidateVisual();
            double to = valid ? quota.Left / 100 : 0;
            if (Math.Abs((double)gauge.GetAnimationBaseValue(Gauge.RatioProperty) - to) > .0001)
                Ease(gauge, Gauge.RatioProperty, to, 670);
        }

        reset.Text = valid ? quota.Reset : failed ? Lang.Pick("暂时无法读取额度", "Quota unavailable") : Lang.Pick("正在查询账号额度…", "Checking quota…");
        side.Text = valid ? (stale ? Lang.Pick("上次 ", "Last ") : "") + quota.At.ToString("HH:mm") + (stale ? Lang.Pick(" 更新 · 重试中", " · Retry") : Lang.Pick(" 更新", "")) + (quota.Extra != "" ? "  ·  " + quota.Extra : "") : failed ? Lang.Pick("稍后自动重试", "Retrying soon") : "";
        side.Width = 207;
        side.Foreground = B(stale ? warm : mint);
        if (stale)
            miniPct.Text = valid ? "~" + val : "—";
        PaintTile();
    }

    bool ready;
    double VisibleX
    {
        get
        {
            return Left + (mini && ready ? anchorX : 0);
        }
    }

    double VisibleY
    {
        get
        {
            return Top + (mini && ready ? anchorY : 0);
        }
    }

    void Save()
    {
        if ((!IsLoaded && !stripReady) || testing || sliding)
            return;
        try
        {
            File.WriteAllLines(file, new[] { (stripMode ? savedX : VisibleX).ToString(), (stripMode ? savedY : VisibleY).ToString(), (stripMode || mini).ToString(), today.ToString(), Topmost.ToString(), auto.ToString(), theme.ToString(), reduce.ToString(), waitIndex.ToString(), toTray.ToString(), onTaskbar.ToString(), pinnedOnly.ToString(), stripMode.ToString(), byStart.ToString() });
        }
        catch
        {
        }
    }

    static double Bound(double n, double lo, double hi)
    {
        return Math.Max(lo, Math.Min(hi, n));
    }

    void Keep()
    {
        var a = SystemParameters.WorkArea;
        Left = Bound(Left, a.Left, a.Right - W);
        Top = Bound(Top, a.Top, a.Bottom - H);
    }

    // The transparent host stays stationary. Only the painted geometry participates in hit testing.
    void Place(double x, double y)
    {
        var a = SystemParameters.WorkArea;
        x = Bound(x, a.Left, a.Right - CW);
        y = Bound(y, a.Top, a.Bottom - CH);
        Left = Bound(x - (x + CW / 2 > a.Left + a.Width / 2 ? W - CW : 0), a.Left, a.Right - W);
        Top = Bound(y - (y + CH / 2 > a.Top + a.Height / 2 ? H - CH : 0), a.Top, a.Bottom - H);
        anchorX = Bound(x - Left, 0, W - CW);
        anchorY = Bound(y - Top, 0, H - CH);
        anchorSet = true;
    }

    void Fit()
    {
        if (sliding)
            return;
        var a = SystemParameters.WorkArea;
        double x = VisibleX, y = VisibleY;
        double newH = Math.Min(a.Height - 14, settingsOpen ? 770 : 270 + Math.Max(1, Math.Min(16, rows.Count(r => r.Total >= 0))) * 32);
        bool resize = !ready || newH != H;
        H = newH;
        prefs.Height = scroll.Height = Math.Max(32, H - 265);
        if (resize)
        {
            Width = W;
            Height = H;
            if (mini)
                Place(x, y);
            else if (UseStrip)
                PositionPanel();
            else
                Keep();
        }

        ready = true;
        anchorX = Bound(anchorX, 0, W - CW);
        anchorY = Bound(anchorY, 0, H - CH);
        direction.ScaleY = anchorY > (H - CH) / 2 ? -1 : 1;
        compact.Margin = new Thickness(anchorX, anchorY, 0, 0);
        if (mini && !sliding)
            host.Clip = new RectangleGeometry(new Rect(anchorX, anchorY, CW, CH), 26, 26);
    }

    void Settle()
    {
        sliding = false;
        host.Clip = null;
        expanded.Opacity = mini ? 0 : 1;
        compact.Opacity = mini ? 1 : 0;
        compact.Visibility = mini ? Visibility.Visible : Visibility.Collapsed;
        expanded.Visibility = mini ? Visibility.Collapsed : Visibility.Visible;
        Fit();
        Save();
        CheckLeave();
        WatchDesktop();
    }

    DispatcherTimer finish = new DispatcherTimer();
    bool anchorSet;
    Canvas overlay;
    UIElement[] reveal;
    ScaleTransform gaugeZoom;
    TranslateTransform gaugePos, panelPos;
    double progress, velocity;
    Stopwatch clock = new Stopwatch();
    double stampMs;
    RectangleGeometry crop;
    Grid shell;
    Brush fullBg, miniBg, fullEdge, miniEdge;
    LinearGradientBrush coat;
    static double Fade(double x, double a, double b)
    {
        x = Bound((x - a) / (b - a), 0, 1);
        return x * x * (3 - 2 * x);
    }

    static Color Mix(Color a, Color b, double v)
    {
        return Color.FromRgb((byte)(a.R + (b.R - a.R) * v), (byte)(a.G + (b.G - a.G) * v), (byte)(a.B + (b.B - a.B) * v));
    }

    void Stage()
    {
        // One solid silhouette for the whole transition, without cross-fading two rounded edges.
        fullBg = expanded.Background;
        miniBg = compact.Background;
        fullEdge = expanded.BorderBrush;
        miniEdge = compact.BorderBrush;
        compact.Background = expanded.Background = compact.BorderBrush = expanded.BorderBrush = null;
        coat = ((LinearGradientBrush)miniBg).Clone();
        shell = new Grid
        {
            Background = coat,
            Cursor = Cursors.Arrow
        };
        host.Children.Insert(0, shell);
        crop = new RectangleGeometry();
        host.Clip = crop;
        overlay = new Canvas
        {
            IsHitTestVisible = false
        };
        host.Children.Add(overlay);
        var edge = new System.Windows.Shapes.Path
        {
            Data = crop,
            Stroke = fullEdge,
            StrokeThickness = 2
        };
        overlay.Children.Add(edge);
        // Keep the real dial in the card. The card and all rows share the moving clip origin.
        expanded.BeginAnimation(OpacityProperty, null);
        expanded.Opacity = 1;
        expanded.RenderTransform = panelPos = new TranslateTransform();
        var tr = new TransformGroup();
        tr.Children.Add(gaugeZoom = new ScaleTransform(1, 1, 44, 44));
        tr.Children.Add(gaugePos = new TranslateTransform());
        meterFace.RenderTransform = tr;
        smallDial.Visibility = Visibility.Hidden;
        ripple.BeginAnimation(OpacityProperty, null);
        ripple.Opacity = 0;
        compact.Margin = new Thickness(anchorX, anchorY, 0, 0);
        if (mini && !sliding)
            host.Clip = new RectangleGeometry(new Rect(anchorX, anchorY, CW, CH), 26, 26);
        expanded.Visibility = compact.Visibility = Visibility.Visible;
        expanded.IsHitTestVisible = compact.IsHitTestVisible = false;
        ToolTipService.SetIsEnabled(expanded, false);
    }

    void PaintFrame()
    {
        double p = Bound(progress, 0, 1);
        double wide = Fade(p, .10, .58), growth = p * Fade(p, .09, .45), x = anchorX * (1 - wide), y = anchorY * (1 - growth);
        double width = CW + (W - CW) * wide, h = CH + (H - CH) * growth, r = 19 + 7 * (1 - Fade(p, 0, .27));
        crop.Rect = new Rect(x, y, width, h);
        crop.RadiusX = crop.RadiusY = r;
        for (int i = 0; i < 2; i++)
            coat.GradientStops[i].Color = Mix(((LinearGradientBrush)miniBg).GradientStops[i].Color, ((LinearGradientBrush)fullBg).GradientStops[i].Color, p);
        panelPos.X = x;
        panelPos.Y = y;
        compact.Opacity = 1 - Fade(p, .01, .12);
        // Morph between the two local centers (27,26) and (73,105) before revealing text.
        double mix = Fade(p, .10, .50);
        gaugeZoom.ScaleX = gaugeZoom.ScaleY = (32 + 56 * mix) / 88;
        gaugePos.X = -46 * (1 - mix);
        gaugePos.Y = -79 * (1 - mix);
        numberLayer.Opacity = Fade(p, .12, .35);
        double alpha = Fade(p, .50, .81);
        foreach (var part in reveal)
            part.Opacity = alpha;
    }

    void EndMotion()
    {
        CompositionTarget.Rendering -= OnFrame;
        finish.Stop();
        clock.Stop();
        host.Children.Remove(shell);
        host.Children.Remove(overlay);
        shell = null;
        overlay = null;
        expanded.Background = fullBg;
        compact.Background = miniBg;
        expanded.BorderBrush = fullEdge;
        compact.BorderBrush = miniEdge;
        expanded.IsHitTestVisible = compact.IsHitTestVisible = true;
        ToolTipService.SetIsEnabled(expanded, true);
        expanded.RenderTransform = meterFace.RenderTransform = Transform.Identity;
        numberLayer.Opacity = 1;
        foreach (var part in reveal)
            part.Opacity = 1;
        smallDial.Visibility = Visibility.Visible;
        anchorSet = true;
        Settle();
    }

    void OnFrame(object sender, EventArgs ev)
    {
        if (!sliding)
            return;
        double now = clock.Elapsed.TotalSeconds, dt = Math.Min(.055, now - stampMs);
        stampMs = now;
        double target = mini ? 0 : 1, w = mini ? 19.0 : 19.8;
        // Analytic critically damped spring. Keep velocity when the pointer reverses direction.
        double x = progress - target, m = velocity + w * x, k = Math.Exp(-w * dt);
        progress = target + (x + m * dt) * k;
        velocity = (velocity - w * m * dt) * k;
        if ((Math.Abs(target - progress) < .002 && Math.Abs(velocity) < .04) || !motion)
        {
            progress = target;
            EndMotion();
            return;
        }

        PaintFrame();
    }

    void Slide(bool toMini)
    {
        if (UseStrip)
        {
            if (toMini)
                HideMeter();
            else
                OpenStripPanel(false);
            return;
        }

        if (dragging || mini == toMini)
            return;
        open.Stop();
        fold.Stop();
        StopDesktopWatch();
        if (sliding)
        {
            mini = toMini;
            return;
        }

        if (settingsOpen)
        {
            ToggleSettings(false);
            fold.Stop();
        }

        sliding = true;
        var area = SystemParameters.WorkArea;
        bool right = Left + Width / 2 > area.Left + area.Width / 2, bottom = Top + Height / 2 > area.Top + area.Height / 2;
        if (!anchorSet)
        {
            anchorX = right ? W - CW : 0;
            anchorY = bottom ? H - CH : 0;
            compact.Margin = new Thickness(anchorX, anchorY, 0, 0);
            if (mini && !sliding)
                host.Clip = new RectangleGeometry(new Rect(anchorX, anchorY, CW, CH), 26, 26);
        }

        mini = toMini;
        progress = mini ? 1 : 0;
        velocity = 0;
        Stage();
        PaintFrame();
        stampMs = 0;
        clock.Restart();
        if (!motion)
        {
            EndMotion();
            return;
        }

        if (testing)
            finish.Start();
        else
            CompositionTarget.Rendering += OnFrame;
    }

    void CheckLeave()
    {
        fold.Stop();
        open.Stop();
        if (dragging || sliding || testing || !IsLoaded || !IsVisible || settingsOpen)
            return;
        if (mini)
        {
            if (!IsMouseOver)
                manualFold = false;
            if (CanOpen(expandZone.IsMouseOver))
                open.Start();
        }
        else if (auto && !IsMouseOver && (tileRoot == null || !tileRoot.IsMouseOver))
        {
            fold.Interval = TimeSpan.FromMilliseconds(initial ? 5200 : waits[waitIndex]);
            fold.Start();
        }
    }

    bool CanOpen(bool overRight)
    {
        return mini && overRight && !manualFold && !dragging && !sliding && !expandZone.IsMouseCaptured;
    }

    // A hover-opened panel need never get focus. Check the primary button only
    // while fully expanded, and ask Explorer about a point only on a new press.
    [DllImport("user32.dll")]
    static extern short GetAsyncKeyState(int key);
    [DllImport("user32.dll")]
    static extern IntPtr WindowFromPoint(System.Drawing.Point pt);
    [DllImport("user32.dll")]
    static extern IntPtr GetAncestor(IntPtr hwnd, uint flag);
    [DllImport("user32.dll", CharSet = CharSet.Unicode)]
    static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder name, int size);
    [DllImport("oleacc.dll")]
    static extern int AccessibleObjectFromWindow(IntPtr h, uint id, ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out Accessibility.IAccessible result);
    static string WindowClass(IntPtr hwnd)
    {
        var name = new System.Text.StringBuilder(64);
        GetClassName(hwnd, name, name.Capacity);
        return name.ToString();
    }

    static bool DesktopSurface(string root, string leaf)
    {
        return (root == "Progman" || root == "WorkerW") && (leaf == root || leaf == "SHELLDLL_DefView" || leaf == "SysListView32");
    }

    static bool BlankDesktop(IntPtr hwnd, System.Drawing.Point pt)
    {
        try
        {
            if (WindowFromPoint(pt) != hwnd)
                return false;
            if (WindowClass(hwnd) != "SysListView32")
                return true;
            // Query the desktop list directly: CHILDID_SELF is the background, positive IDs are icons.
            var iid = typeof(Accessibility.IAccessible).GUID;
            Accessibility.IAccessible list;
            if (AccessibleObjectFromWindow(hwnd, 0xFFFFFFFC, ref iid, out list) != 0 || list == null)
                return false;
            object hit = list.accHitTest(pt.X, pt.Y);
            return hit is int && (int)hit == 0 && WindowFromPoint(pt) == hwnd;
        }
        catch (Exception)
        {
            return false;
        }
    }

    readonly DispatcherTimer desktopWatch = new DispatcherTimer(DispatcherPriority.Input);
    bool primaryDown;
    int watchVersion, primaryKey;
    void StopDesktopWatch()
    {
        desktopWatch.Stop();
        watchVersion++;
    }

    void WatchDesktop()
    {
        StopDesktopWatch();
        if (!IsLoaded || !IsVisible || mini || sliding || testing)
            return;
        primaryKey = System.Windows.Forms.SystemInformation.MouseButtonsSwapped ? 2 : 1;
        primaryDown = GetAsyncKeyState(primaryKey) < 0;
        desktopWatch.Start();
    }

    void DesktopPress(bool down)
    {
        bool pressed = down && !primaryDown;
        primaryDown = down;
        if (!pressed || dragging || mini || sliding || Mouse.Captured != null)
            return;
        CheckDesktopPoint(System.Windows.Forms.Cursor.Position);
    }

    void CheckDesktopPoint(System.Drawing.Point pt)
    {
        var hwnd = WindowFromPoint(pt);
        if (hwnd == IntPtr.Zero || !DesktopSurface(WindowClass(GetAncestor(hwnd, 2)), WindowClass(hwnd)))
            return;
        int version = watchVersion;
        Task.Run(() => BlankDesktop(hwnd, pt)).ContinueWith(t =>
        {
            if (t.Status == TaskStatus.RanToCompletion && t.Result && !Dispatcher.HasShutdownStarted)
                Dispatcher.BeginInvoke((Action)(() => FoldFromDesktop(version)), DispatcherPriority.Input);
        });
    }

    void FoldFromDesktop(int version)
    {
        if (version != watchVersion || !IsVisible || mini || sliding || dragging || Mouse.Captured != null)
            return;
        manualFold = true;
        Slide(true);
    }

    void Timers()
    {
        desktopWatch.Interval = TimeSpan.FromMilliseconds(15);
        desktopWatch.Tick += (s, e) => DesktopPress(GetAsyncKeyState(primaryKey) < 0);
        Loaded += (s, e) => WatchDesktop();
        IsVisibleChanged += (s, e) => WatchDesktop();
        Closed += (s, e) => StopDesktopWatch();
        finish.Interval = TimeSpan.FromMilliseconds(12);
        finish.Tick += OnFrame;
        open.Interval = TimeSpan.FromMilliseconds(260);
        open.Tick += (s, e) =>
        {
            open.Stop();
            if (CanOpen(expandZone.IsMouseOver) && Mouse.LeftButton == MouseButtonState.Released)
                Slide(false);
        };
        fold.Tick += (s, e) =>
        {
            fold.Stop();
            initial = false;
            if (!IsMouseOver && auto)
                Slide(true);
        };
        MouseEnter += (s, e) =>
        {
            initial = false;
            CheckLeave();
        };
        MouseLeave += (s, e) =>
        {
            if (!sliding)
                manualFold = false;
            CheckLeave();
        };
        PreviewKeyDown += (s, e) =>
        {
            if (e.Key == Key.Escape && !mini)
            {
                if (settingsOpen)
                    ToggleSettings(false);
                else
                {
                    manualFold = true;
                    Slide(true);
                }
            }
        };
    }

    void Pulse()
    {
        if (!mini || sliding || dragging || moveZone.IsMouseOver || !motion || !IsVisible)
            return;
        var burst = new ScaleTransform(1, 1);
        ripple.RenderTransform = burst;
        Ease(burst, ScaleTransform.ScaleXProperty, 1.53, 920);
        Ease(burst, ScaleTransform.ScaleYProperty, 1.53, 920);
        ripple.Opacity = .75;
        Ease(ripple, OpacityProperty, 0, 950);
    }

    void Refresh(bool manual)
    {
        if (sliding)
        {
            return;
        }

        if (!busy)
        {
            busy = true;
            Task.Run(() => Data.Read()).ContinueWith(x => Dispatcher.BeginInvoke((Action)(() =>
            {
                busy = false;
                if (x.IsFaulted)
                {
                    error = Lang.Pick("本地数据不可用，正在重试", "Local data unavailable. Retrying…");
                    Status();
                    return;
                }

                error = "";
                last = DateTime.Now;
                Pulse();
                var next = x.Result;
                bool change = rows.Count != next.Count || !rows.SequenceEqual(next);
                rows = next;
                if (change || rows.Count == 0)
                {
                    Fit();
                    RenderRows();
                }
                else
                    Status();
            })));
        }

        if (!fetching && (manual || (DateTime.Now - request).TotalSeconds >= 59))
        {
            if (manual && motion)
            {
                var spin = new RotateTransform(0, 9, 9);
                refresh.Child.RenderTransform = spin;
                Ease(spin, RotateTransform.AngleProperty, 360, 700);
            }

            fetching = true;
            request = DateTime.Now;
            Task.Run(() => Data.Fetch()).ContinueWith(x => Dispatcher.BeginInvoke((Action)(() =>
            {
                fetching = false;
                failed = x.IsFaulted;
                if (!failed)
                    quota = x.Result;
                ShowLimit();
            })));
        }

        ShowLimit();
    }

    public Meter() : this(false)
    {
    }

    internal Meter(bool preview)
    {
        testing = preview;
        WindowStyle = WindowStyle.None;
        ResizeMode = ResizeMode.NoResize;
        AllowsTransparency = true;
        Background = null;
        Topmost = true;
        ShowActivated = false;
        Title = Lang.Pick("Codex 用量监控", "Codex Meter");
        FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI");
        UseLayoutRounding = true;
        TextOptions.SetTextFormattingMode(this, TextFormattingMode.Display);
        WindowStartupLocation = WindowStartupLocation.Manual;
        var a = SystemParameters.WorkArea;
        Left = a.Right - W - 18;
        Top = a.Top + 44;
        if (!testing)
        {
            try
            {
                var f = File.ReadAllLines(file);
                Left = double.Parse(f[0]);
                Top = double.Parse(f[1]);
                mini = bool.Parse(f[2]);
                today = bool.Parse(f[3]);
                Topmost = bool.Parse(f[4]);
                if (f.Length >= 6)
                    auto = bool.Parse(f[5]);
                if (f.Length >= 7)
                    theme = (int)Bound(int.Parse(f[6]), 0, titles.Length - 1);
                if (f.Length >= 8)
                    reduce = bool.Parse(f[7]);
                if (f.Length >= 9)
                    waitIndex = (int)Bound(int.Parse(f[8]), 0, 2);
            }
            catch
            {
            }

            try
            {
                var state = File.ReadAllLines(file);
                pinnedOnly = !today && state.Length >= 12 && bool.Parse(state[11]);
            }
            catch
            {
            }

            ReadTrayOptions();
        }

        motion = !testing && !reduce && SystemParameters.ClientAreaAnimation;
        Construct();
        Timers();
        Fit();
        Settle();
        Closed += (s, e) =>
        {
            CompositionTarget.Rendering -= OnFrame;
            tick.Stop();
            fold.Stop();
            open.Stop();
            finish.Stop();
            Save();
        };
        tick.Interval = TimeSpan.FromSeconds(5);
        tick.Tick += (s, e) => Refresh(false);
    }

    [STAThread]
    static void Main(string[] args)
    {
        RunTray(args);
    }
}
