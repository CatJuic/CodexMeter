using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

// Isolated regression checks. No windows shown or live account calls.
class QuotaTests {
    [STAThread] static int Main() {
        try { Meter.QuotaChecks(); return 0; }
        catch (Exception error) { Console.Error.WriteLine(error); return 1; }
    }
}

partial class Meter {
    class InputSource : PresentationSource {
        public override Visual RootVisual { get; set; }
        public override bool IsDisposed { get { return false; } }
        protected override CompositionTarget GetCompositionTargetCore() { return null; }
    }
    static int count;
    static void AssertQuota(bool ok, string message) {
        if (!ok) throw new Exception("FAIL: " + message);
        count++;
    }
    static void PressKey(Grid row, int slot, Key key) {
        var grid = (Grid)((Border)row.Children[1]).Child;
        var btn = (Border)grid.Children[slot + 1];
        var args = new KeyEventArgs(Keyboard.PrimaryDevice, new InputSource(), 0, key) { RoutedEvent = Keyboard.KeyDownEvent };
        btn.RaiseEvent(args);
        AssertQuota(args.Handled, "keyboard input");
    }
    static Color RGB(Brush b) { return ((SolidColorBrush)b).Color; }
    static double Luma(Brush b) {
        Func<double,double> comp = n => n < .04045 ? n / 12.92 : Math.Pow((n + .055) / 1.055, 2.4);
        var rgb = RGB(b);
        return .05 + .2126 * comp(rgb.R/255d) + .7152 * comp(rgb.G/255d) + .0722 * comp(rgb.B/255d);
    }
    void CheckInk(bool low) {
        AssertQuota((dial.LowInk != null) == low && (smallDial.LowInk != null) == low, "dial/mini low status");
        AssertQuota((tileWeekly.Foreground == tileAlert) == low, "taskbar number");
        AssertQuota((tileArc.Stroke == tileAlert) == low && (tileRing.Stroke == tileAlert) == low, "taskbar arc and track");
        AssertQuota(tilePulse.Stroke == (low ? tileAlert : tileInk), "pulse glyph follows weekly status");
        AssertQuota(tileRoot.Background == tileHighlight && tileGrid.Background == null, "no alert background");
        AssertQuota(tileLabel.Foreground == tileMuted && totalLabel.Foreground == tileMuted, "labels unchanged");
        AssertQuota(RGB(((System.Windows.Shapes.Path)pulseMark.Children[0]).Stroke) ==
            RGB(low ? miniPct.Foreground : B(mint)), "floating pulse glyph");
        AssertQuota(tileTotal.Foreground == tileInk, "no change to cumulative usage");
        if (low) {
            AssertQuota(RGB(percent.Foreground) == RGB(miniPct.Foreground) &&
                RGB(dial.LowInk) == RGB(percent.Foreground) &&
                RGB(smallDial.LowInk) == RGB(percent.Foreground), "matching red in both panel sizes");
            var red = RGB(percent.Foreground);
            AssertQuota(red.R - red.G > 95 && red.R - red.B > 95, "genuinely red");
            foreach (var hex in palettes[theme].Take(4)) {
                var l1 = Luma(Raw(hex)); var l2 = Luma(percent.Foreground);
                AssertQuota(Math.Max(l1/l2, l2/l1) >= 4.5, "text contrast " + hex);
            }
        } else {
            AssertQuota(RGB(percent.Foreground) == RGB(B(white)), "regular panel text");
        }
    }
    void CheckStripLayout(bool light, int width) {
        BuildTile(light);
        SizeTile(width);
        var area = new Rect(0, 0, width, 38);
        QuotaFixture(38);
        tileRoot.Measure(area.Size); tileRoot.Arrange(area); tileRoot.UpdateLayout();
        var regular = tileIcon.TranslatePoint(new Point(),tileRoot);
        var text = tileWeekly.TranslatePoint(new Point(),tileRoot);
        QuotaFixture(18);
        tileRoot.Measure(area.Size); tileRoot.Arrange(area); tileRoot.UpdateLayout();
        AssertQuota(tileIcon.TranslatePoint(new Point(),tileRoot) == regular, "stable arc position");
        AssertQuota(tileWeekly.TranslatePoint(new Point(),tileRoot) == text, "stable pct position");
        // Compare the exact same reading with the threshold on either side.
        // Even a translucent warning scrim would change pixels outside these bounds.
        var icon = tileIcon.TransformToAncestor(tileRoot).TransformBounds(new Rect(tileIcon.RenderSize));
        var pct = tileWeekly.TransformToAncestor(tileRoot).TransformBounds(new Rect(tileWeekly.RenderSize));
        icon.Inflate(1,1);
        pct.Inflate(1,1);
        foreach (var over in new[]{.009,.095,.18}) {
            tileHighlight.Opacity = over;
            weeklyThreshold = 15;
            QuotaFixture(19);
            var before = StripPixels(area);
            weeklyThreshold = 20;
            QuotaFixture(19);
            var after = StripPixels(area);
            int iconChanges = 0, textChanges = 0, elsewhere = 0;
            for (int i=0;i<after.Length;i++) {
                if (after[i]==before[i]) continue;
                var point = new Point((i%(width*3)+.5)/3, (i/(width*3)+.5)/3);
                if (icon.Contains(point)) iconChanges++;
                else if (pct.Contains(point)) textChanges++;
                else elsewhere++;
            }
            AssertQuota(elsewhere==0 && iconChanges>0 && textChanges>0,
                "only weekly percentage and icon change at "+width+"px, hover "+over+"; unexpected pixels="+elsewhere);
            weeklyThreshold = 15;
            QuotaFixture(19);
            AssertQuota(before.SequenceEqual(StripPixels(area)), "restores identical pixels after alert");
        }
        weeklyThreshold = 20;
    }
    int[] StripPixels(Rect area) {
        tileRoot.Measure(area.Size); tileRoot.Arrange(area); tileRoot.UpdateLayout();
        var image = new RenderTargetBitmap((int)area.Width*3,114,288,288,PixelFormats.Pbgra32);
        image.Render(tileRoot);
        var pixels = new int[image.PixelWidth*image.PixelHeight];
        image.CopyPixels(pixels,image.PixelWidth*4,0);
        return pixels;
    }
    void QuotaFixture(double value) {
        failed = false;
        quota = new Limits { Left = value, Label = "周额度剩余", At = DateTime.Now, End = DateTime.Now.AddDays(1),
            Extra = "5 小时剩余 84%", Reset = "1 月 2 日  08:00 重置" };
        ShowLimit();
    }
    void RenderStrip(string name, bool light, int width) {
        BuildTile(light);
        SizeTile(width);
        var view = new Border { Background = StripColor(light ? "#EFEFEF" : "#395C49"), Child = tileRoot, Width = width, Height = 38 };
        view.Measure(new Size(width, 38)); view.Arrange(new Rect(0,0,width,38)); view.UpdateLayout();
        var target = new RenderTargetBitmap(width*3,114,288,288,PixelFormats.Pbgra32);
        target.Render(view);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(target));
        using (var stream = File.Create(name + ".png")) encoder.Save(stream);
        view.Child = null;
    }
    void AssertRowOrder(params string[] ids) {
        AssertQuota(listing.Children.Count == ids.Length && lines.Count == ids.Length, "full list size");
        for (int i=0;i<ids.Length;i++) {
            var item = lines[ids[i]];
            var r = rows.Single(x => x.Id == ids[i]);
            AssertQuota(listing.Children[i] == item.box && item.r == r, "row at " + (i+1));
            AssertQuota(item.name.Text == (r.History ? "历史 · " : "") + r.Name &&
                item.val.Text == N(today ? r.Today : r.Total), "labels for " + r.Id);
            AssertQuota(item.box.ToolTip.ToString().Contains(r.Name) &&
                item.box.ToolTip.ToString().Contains(Exact(r.Total)), "details for " + r.Id);
            AssertQuota(item.rank.Text == (Mode == 2 && tokenOrder != TokenOrder.Default ?
                (i+1).ToString() : ""), "number for " + r.Id);
        }
    }
    void CheckRanking() {
        mini = false;
        Settle();
        PickView(0);
        rows.Clear();
        rows.Add(new Row { Id="a", Name="海报排版", Total=10201, Today=601 });
        rows.Add(new Row { Id="b", Name="访谈剪辑", Total=10202, Today=3 });
        rows.Add(new Row { Id="empty", Name="待统计", Total=0, Today=0 });
        rows.Add(new Row { Id="unknown", Name="未读取", Total=-1 });
        rows.Add(new Row { Id="past", Name="访谈剪辑", Total=10202, History=true });
        rows.Add(new Row { Id="big", Name="以往项目", Total=3050100123L, History=true });
        Fit();
        RenderRows();
        AssertQuota(rankingBar.Visibility == Visibility.Collapsed, "today has no ranking");
        AssertRowOrder("a","b","empty");
        PickView(2);
        long total = SumTokens();
        AssertQuota(total == 3050130728L && rankingBar.Visibility == Visibility.Visible &&
            stamp.Text.Contains("1 条未计入"), "only known cumulative counters");
        AssertRowOrder("a","b","empty","past","big");
        AssertQuota(N(rows[0].Total) == N(rows[1].Total), "display rounding fixture");
        var first = lines["a"].box;
        PressKey(rankingBar,1,Key.Enter);
        AssertRowOrder("big","b","past","a","empty");
        AssertQuota(SumTokens() == total && first == lines["a"].box, "same total and controls after reordering");
        PressKey(rankingBar,1,Key.Right);
        AssertRowOrder("empty","a","b","past","big");
        PickView(1);
        AssertQuota(rankingBar.Visibility == Visibility.Collapsed, "pinned has no ranking");
        AssertRowOrder("a","b","empty");
        PickView(2);
        AssertRowOrder("empty","a","b","past","big");
        PressKey(rankingBar,0,Key.Space);
        AssertRowOrder("a","b","empty","past","big");
        AssertQuota(SumTokens() == total, "default restores source order and total");

        Choose(2);
        ToggleSettings(false);
        var names=new[] { "分镜草稿", "音效清单", "海报配色", "素材整理", "导出检查", "首页插画",
            "章节目录", "进度看板", "混音", "剪辑记录", "选题库", "片头动画", "用量统计", "周报",
            "脚本大纲", "访谈问题", "字幕校对", "封面设计", "活动页", "样片审核", "封面文案",
            "长标题示例（显示不下时可展开查看详情）" };
        for (int i=0;i<names.Length;i++) rows.Insert(3+i,new Row { Id="demo"+i, Name=names[i],
            Total=9101000L*(i+1), History=i>=7 });
        Fit();
        RenderRows();
        Snap("ranking-default");
        AssertQuota(scroll.ScrollableHeight>0, "long history scrolls");
        scroll.ScrollToEnd();
        host.UpdateLayout();
        AssertQuota(scroll.VerticalOffset>0, "scrolled away from top");
        PressKey(rankingBar,1,Key.Space);
        Snap("ranking-most");
        AssertQuota(scroll.VerticalOffset==0 && listing.Children[0]==lines["big"].box &&
            lines["empty"].rank.Text=="27", "manual sort starts at top and includes offscreen rows");
        double gap=scroll.TranslatePoint(new Point(),pageContent).Y-
            rankingBar.TranslatePoint(new Point(0,rankingBar.ActualHeight),pageContent).Y;
        AssertQuota(gap>=-.01, "ranking controls clear of scrolling area, gap="+gap);
        scroll.ScrollToVerticalOffset(64);
        host.UpdateLayout();
        double offset=scroll.VerticalOffset;
        var previous=lines["b"].box;
        rows[1]=new Row { Id="b", Name="更新后的访谈剪辑", Total=4100000000L, Today=902, Snapshot=true };
        RenderRows();
        host.UpdateLayout();
        AssertQuota(offset>0 && scroll.VerticalOffset==offset && previous==listing.Children[0] &&
            lines["b"].rank.Text=="1" && previous.ToolTip.ToString().Contains("正在使用上次记录") &&
            previous.ToolTip.ToString().Contains(Exact(4100000000L)), "live rerank keeps scroll position and details");
        PressKey(rankingBar,2,Key.Enter);
        Snap("ranking-least");
        AssertQuota(listing.Children[0]==lines["empty"].box && scroll.VerticalOffset==0, "zero is a valid minimum");
        ToggleSettings(true);
        AssertQuota(rankingBar.Visibility==Visibility.Collapsed,"ranking hidden in settings");
        Choose((theme+1)%palettes.Length);
        ToggleSettings(false);
        AssertQuota(rankingBar.Visibility==Visibility.Visible && listing.Children[0]==lines["empty"].box,
            "selected order survives theme change");
        Snap("ranking-theme");
        PressKey(rankingBar,0,Key.Enter);
        AssertQuota(listing.Children[0]==lines["a"].box && lines["a"].rank.Text=="", "back to unnumbered default");
        rows.Clear();
        RenderRows();
        PressKey(rankingBar,1,Key.Enter);
        AssertQuota(lines.Count==0 && listing.Children.Count==1 && listing.Children[0] is TextBlock,"empty ranking");
        Console.WriteLine("PASS cumulative default/most/least, ties, unknown/zero, history, scrolling, refresh, details, themes");
    }
    public static void QuotaChecks() {
        var dir = AppDomain.CurrentDomain.BaseDirectory;
        file = Path.Combine(dir, "quota-qa-position.txt");
        var original = new[]{"240","580","True","False","True","True","2","True","1","True","False","True","True","True"};
        File.WriteAllLines(file, original);
        var m = new Meter();
        m.startup = new LoginShortcut(dir, Path.Combine(dir, "QuotaTests.exe"));
        m.Content = null;
        motion = false;
        m.stripReady = true;
        m.quitting = true;
        m.BuildTile(false);
        AssertQuota(m.weeklyThreshold == 20 && m.pinnedOnly && m.stripMode && m.byStart, "legacy 14-line state");
        AssertQuota(ReadWeeklyThreshold(original.Take(9).ToArray()) == 20, "early state default");
        foreach (string invalid in new[]{"", "abc", "17", "-10", "100"}) {
            AssertQuota(ReadWeeklyThreshold(original.Concat(new[]{invalid}).ToArray()) == 20, "invalid threshold");
        }
        m.QuotaFixture(14);
        m.CheckInk(true);
        var threshold = m.WeeklyOption();
        PressKey(threshold,0,Key.Space);
        AssertQuota(m.weeklyThreshold == 10, "choose 10");
        m.CheckInk(false);
        PressKey(threshold,0,Key.Right);
        AssertQuota(m.weeklyThreshold == 15, "choose 15");
        m.CheckInk(true);
        PressKey(threshold,2,Key.Enter);
        AssertQuota(m.weeklyThreshold == 20, "choose 20");
        m.CheckInk(true);
        PressKey(threshold,2,Key.Left);
        AssertQuota(m.weeklyThreshold == 15, "restore 15");
        var saved = File.ReadAllLines(file);
        AssertQuota(saved.Length == 15 && saved[14] == "15" && original.SequenceEqual(saved.Take(14)), "first 14 fields unchanged");
        var restore = new Meter();
        AssertQuota(restore.weeklyThreshold == 15 && restore.byStart && restore.stripMode, "persist after restart");
        var position = m.PositionOption();
        PressKey(position,1,Key.Enter);
        AssertQuota(!m.byStart && File.ReadAllLines(file)[14] == "15", "right position");
        PressKey(position,0,Key.Enter);
        AssertQuota(m.byStart && File.ReadAllLines(file)[14] == "15", "left position");
        Console.WriteLine("PASS legacy, invalid, persistence, keyboard activation, instant recolor, both taskbar anchors");
        m.testing = true;
        m.quitting = false;
        m.stripReady = false;
        m.mini = false;
        m.Settle();
        m.last = DateTime.Now;
        m.rows.Add(new Row{Id="test",Name="本机离线样本",Total=3007000000,Today=1000});
        m.RenderRows();
        for (int t=0;t<palettes.Length;t++) {
            m.Choose(t);m.ToggleSettings(false);m.Content=null;
            foreach (bool light in new[]{false,true}) {
                m.BuildTile(light);
                foreach (int limit in weeklyThresholds) {
                    m.weeklyThreshold = limit;
                    foreach (double value in new[]{0,limit-.01,limit-1,limit,limit+.1,100}) {
                        m.QuotaFixture(value); m.CheckInk(value < limit);
                        AssertQuota(m.percent.Text == m.miniPct.Text && m.tileWeekly.Text == m.percent.Text, "same text all surfaces");
                        if (value == limit-.01) AssertQuota(m.percent.Text == "<"+limit+"%", "no false equality");
                    }
                }
            }
            m.weeklyThreshold = 20;
            m.QuotaFixture(12);
            m.ToggleSettings(true);
            m.Snap("settings-"+t);
            var testRow = (Grid)((StackPanel)m.prefs.Content).Children[1];
            var desc = (TextBlock)testRow.Children[0]; var control=(Border)testRow.Children[1];
            var gap = control.TranslatePoint(new Point(),testRow).X - desc.TranslatePoint(new Point(desc.ActualWidth,0),testRow).X;
            Console.WriteLine("Theme "+t+" text/button gap "+gap+" DIP, vertical scroll "+m.prefs.ScrollableHeight);
            AssertQuota(gap >= 3, "caption gap "+gap);
            m.ToggleSettings(false);
        }
        Console.WriteLine("PASS all "+palettes.Length+" themes, 2 taskbar palettes, strict boundaries 10/15/20, 0% and 100%");
        foreach (bool light in new[]{false,true})
            foreach (int width in new[]{60,68,80,92,104}) m.CheckStripLayout(light,width);
        Console.WriteLine("PASS 19% pixel comparison at 5 widths, light/dark, idle/hover/down; unchanged outside weekly number and icon");
        m.weeklyThreshold=15;
        m.QuotaFixture(19);
        m.RenderStrip("regular-19",false,104);
        m.weeklyThreshold=20;
        m.QuotaFixture(19);
        m.RenderStrip("alert-19",false,104);
        m.RenderStrip("alert-19-light",true,104);
        m.QuotaFixture(23);
        m.RenderStrip("normal-dark",false,104);
        m.QuotaFixture(13);
        m.RenderStrip("low-dark",false,104);
        m.RenderStrip("low-light",true,104);
        m.RenderStrip("low-narrow",false,60);
        m.QuotaFixture(0);
        m.RenderStrip("zero-dark", false,104);
        m.Snap("zero");
        m.QuotaFixture(17);
        m.mini=true; m.Place(140,140); m.Settle(); m.Snap("mini");
        m.quota.At=DateTime.Now.AddMinutes(-5); m.ShowLimit();
        m.CheckInk(true);
        AssertQuota(m.miniPct.Text.StartsWith("~") && m.tileWeekly.Text.StartsWith("~"), "stale marker retained");
        m.quota.End=DateTime.Now.AddSeconds(-1);m.ShowLimit();m.CheckInk(false);
        AssertQuota(m.tileWeekly.Text=="—" && m.percent.Text=="—", "expired");
        m.QuotaFixture(5);m.quota.Label="5 小时额度剩余";m.ShowLimit();m.CheckInk(false);
        AssertQuota(m.tileWeekly.Text=="—" && m.percent.Text=="5%", "nonweekly fallback");
        m.QuotaFixture(Double.NaN);m.CheckInk(false);
        AssertQuota(m.percent.Text=="—", "invalid");
        m.failed=true;m.quota=null;m.ShowLimit();m.CheckInk(false);
        AssertQuota(m.miniPct.Text=="—" && m.tileWeekly.Text=="—", "no limit");
        m.QuotaFixture(20);m.CheckInk(false);
        AssertQuota(m.tileArc.Stroke == m.tileAccent && m.tileRing.Stroke == m.tileMuted, "normal palette restored");
        m.CheckRanking();
        Console.WriteLine("PASS stale, expired, nonweekly, malformed, missing and recovered. "+count+" assertions");
    }
}
