using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using RectPx = System.Drawing.Rectangle;

partial class Meter
{
    bool stripMode = true, stripReady, measuring;
    double savedX, savedY;
    bool UseStrip
    {
        get
        {
            return stripMode && stripReady && !testing;
        }
    }

    readonly DispatcherTimer layoutTimer = new DispatcherTimer
    {
        Interval = TimeSpan.FromMilliseconds(160)
    };
    HwndSource tile;
    Border tileRoot;
    TextBlock tileWeekly, tileTotal, tileLabel, totalLabel;
    Grid tileGrid;
    Viewbox tileIcon;
    System.Windows.Shapes.Path tileArc;
    SolidColorBrush tileInk, tileAccent, tileMuted, tileHighlight;
    RectPx tileBounds;
    readonly System.Diagnostics.Stopwatch layoutClock = System.Diagnostics.Stopwatch.StartNew();
    StripLayout.Watch watch;
    StripLayout.Placement placement = new StripLayout.Placement();
    StripLayout.ButtonScan buttons;
    long scanAfter, retryAfter;
    int layoutVersion;
    bool dockQueued, byStart;
    bool lightBar;
    System.Windows.Forms.ToolStripMenuItem swapSurface;
    static bool LightTaskbar()
    {
        try
        {
            return Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", "SystemUsesLightTheme", 0)) != 0;
        }
        catch
        {
            return false;
        }
    }

    static SolidColorBrush StripColor(string hex)
    {
        return (SolidColorBrush)new BrushConverter().ConvertFromString(hex);
    }

    static TextBlock TileLine(Grid grid, int col, int row, Brush color, bool bold)
    {
        var text = new TextBlock
        {
            Foreground = color,
            FontSize = 12,
            FontWeight = bold ? FontWeights.SemiBold : FontWeights.Normal,
            FontFamily = new FontFamily("Segoe UI, Microsoft YaHei UI"),
            VerticalAlignment = VerticalAlignment.Center
        };
        System.Windows.Documents.Typography.SetNumeralAlignment(text, FontNumeralAlignment.Tabular);
        var fit = new Viewbox
        {
            Stretch = Stretch.Uniform,
            StretchDirection = StretchDirection.DownOnly,
            HorizontalAlignment = bold ? HorizontalAlignment.Right : HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Center,
            Child = text
        };
        Grid.SetRow(fit, row);
        Grid.SetColumn(fit, col);
        grid.Children.Add(fit);
        return text;
    }

    void BuildTile(bool light)
    {
        lightBar = light;
        tileInk = StripColor(light ? "#121821" : "#FFFFFF");
        tileMuted = StripColor(light ? "#35404B" : "#E0E7EE");
        tileAccent = StripColor(light ? "#00735F" : "#7BE8CF");
        tileHighlight = new SolidColorBrush(light ? Colors.Black : Colors.White)
        {
            Opacity = .009
        };
        tileRoot = new Border
        {
            Background = tileHighlight,
            CornerRadius = new CornerRadius(6),
            Cursor = Cursors.Hand,
            Padding = new Thickness(3, 1, 3, 1),
            UseLayoutRounding = true,
            SnapsToDevicePixels = true
        };
        TextOptions.SetTextFormattingMode(tileRoot, TextFormattingMode.Display);
        var grid = tileGrid = new Grid
        {
            VerticalAlignment = VerticalAlignment.Center
        };
        tileRoot.Child = grid;
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MinWidth = 16 });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(17) });
        grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(17) });
        var logo = new Canvas { Width = 16, Height = 16 };
        tileIcon = new Viewbox
        {
            Child = logo,
            Stretch = Stretch.Uniform,
            VerticalAlignment = VerticalAlignment.Center
        };
        Grid.SetRowSpan(tileIcon, 2);
        grid.Children.Add(tileIcon);
        logo.Children.Add(new System.Windows.Shapes.Ellipse { Width = 16, Height = 16, Stroke = tileMuted, Opacity = .30, StrokeThickness = 1.8 });
        tileArc = new System.Windows.Shapes.Path
        {
            Stroke = tileAccent,
            StrokeThickness = 1.9,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        logo.Children.Add(tileArc);
        logo.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M4 8H6L7.5 5.5 9.5 10.5 11 8H12"), Stroke = tileInk, StrokeThickness = 1.15, StrokeLineJoin = PenLineJoin.Round });
        tileLabel = TileLine(grid, 1, 0, tileMuted, false);
        Grid.SetColumnSpan((Viewbox)tileLabel.Parent, 2);
        totalLabel = TileLine(grid, 1, 1, tileMuted, false);
        tileWeekly = TileLine(grid, 2, 0, tileInk, true);
        tileTotal = TileLine(grid, 2, 1, tileInk, true);
        tileRoot.MouseEnter += (s, e) =>
        {
            Ease(tileHighlight, Brush.OpacityProperty, .095, 135);
            fold.Stop();
        };
        tileRoot.MouseLeave += (s, e) =>
        {
            Ease(tileHighlight, Brush.OpacityProperty, .009, 160);
            CheckLeave();
        };
        tileRoot.MouseLeftButtonDown += (s, e) =>
        {
            e.Handled = true;
            Ease(tileHighlight, Brush.OpacityProperty, .18, 70);
        };
        tileRoot.MouseLeftButtonUp += (s, e) =>
        {
            e.Handled = true;
            Ease(tileHighlight, Brush.OpacityProperty, .095, 130);
            TogglePanel();
        };
        tileRoot.MouseRightButtonUp += (s, e) =>
        {
            e.Handled = true;
            OpenStripPanel(true);
        };
        ToolTipService.SetInitialShowDelay(tileRoot, 540);
        ToolTipService.SetPlacement(tileRoot, System.Windows.Controls.Primitives.PlacementMode.Top);
        PaintTile();
    }

    void SizeTile(double width)
    {
        // The ring remains visible at every supported width. Give the two
        // right-aligned readings priority over long labels in narrow slots.
        bool full = width >= 92;
        bool medium = width >= 80;
        bool labels = width >= 68;
        tileRoot.Padding = new Thickness(full ? 2 : 1, 1, full ? 2 : 1, 1);
        tileIcon.Width = tileIcon.Height = full ? 16 : medium ? 14 : labels ? 12 : 11;
        tileIcon.Margin = new Thickness(0, 0, full ? 4 : labels ? 3 : 2, 0);
        tileLabel.Text = full ? Lang.Pick("周剩余", "Wk left") : medium ? Lang.Pick("周余", "Wk") : Lang.Pick("周", "W");
        totalLabel.Text = medium ? Lang.Pick("累计", "Total") : Lang.Pick("总", "T");
        tileLabel.Visibility = totalLabel.Visibility = labels ? Visibility.Visible : Visibility.Collapsed;
        int column = full ? 27 : medium ? 24 : labels ? 14 : 0;
        int extra = full ? 11 : 0;
        tileGrid.ColumnDefinitions[1].Width = new GridLength(column);
        ((Viewbox)tileLabel.Parent).MaxWidth = Math.Max(0, column + extra - 2);
        ((Viewbox)totalLabel.Parent).MaxWidth = Math.Max(0, column - 2);
        ((Viewbox)tileWeekly.Parent).Margin = new Thickness(extra, 0, 0, 0);
    }

    void PaintTile()
    {
        if (tileRoot == null)
            return;
        bool weekly = quota != null && quota.End > DateTime.Now && quota.Label == Lang.Pick("周额度剩余", "Weekly quota left");
        bool stale = failed || weekly && (DateTime.Now - quota.At).TotalMinutes > 2;
        string pct = weekly ? (stale ? "~" : "") + quota.Left.ToString("0.#") + "%" : "—";
        long total = rows.Sum(r => Math.Max(0L, r.Total));
        string value = last == DateTime.MinValue ? "—" : (error.Length > 0 ? "~" : "") + N(total);
        var warning = stale || weekly && quota.Left < 15;
        tileWeekly.Foreground = warning ? StripColor(lightBar ? "#8E4106" : "#FFD18D") : tileInk;
        if (tileWeekly.Text != pct || tileArc.Data == null)
        {
            double a = weekly ? Math.Min(.99999, quota.Left / 100) * Math.PI * 2 : 0;
            var path = new StreamGeometry();
            if (a > 0)
                using (var ctx = path.Open())
                {
                    ctx.BeginFigure(new Point(8, 1), false, false);
                    ctx.ArcTo(new Point(8 + 7 * Math.Sin(a), 8 - 7 * Math.Cos(a)), new Size(7, 7), 0, a > Math.PI, SweepDirection.Clockwise, true, false);
                }

            path.Freeze();
            tileArc.Data = path;
            tileWeekly.Text = pct;
        }

        tileTotal.Text = value;
        string note = Lang.Pick("Codex  ·  周剩余额度 ", "Codex  ·  Weekly quota left ") + pct + (weekly ? "  ·  " + quota.Reset : "") + Lang.Pick("\n累计 ", "\nTotal ") + (last == DateTime.MinValue ? Lang.Pick("读取中", "Reading…") : Exact(total) + " tokens");
        int unknown = rows.Count(r => r.Total < 0);
        if (unknown > 0)
            note += "  ·  " + unknown + Lang.Pick(" 条未计入", " excluded");
        if (stale || error.Length > 0)
            note += Lang.Pick("\n数据更新中，暂时显示上次读数", "\nUpdating. Showing last known usage.");
        tileRoot.ToolTip = note + Lang.Pick("\n单击查看明细，右键打开设置", "\nClick for details. Right-click for settings.");
        if (tray != null)
            tray.Text = Lang.Pick("Codex  ·  周余 ", "Codex  ·  Week ") + pct + Lang.Pick("  ·  累计 ", "  ·  Total ") + value;
    }

    void RemoveTile()
    {
        var old = tile;
        tile = null;
        tileRoot = null;
        tileBounds = RectPx.Empty;
        if (old != null && !old.IsDisposed)
            old.Dispose();
    }

    static IntPtr NoActivate(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        if (msg == 0x21)
        {
            handled = true;
            return new IntPtr(3);
        }

        return IntPtr.Zero;
    }

    void QueueLayout()
    {
        if (dockQueued || !UseStrip || quitting || Dispatcher.HasShutdownStarted) return;
        dockQueued = true;
        Dispatcher.BeginInvoke(DispatcherPriority.Render, (Action)(() =>
        {
            dockQueued = false;
            DockTile();
        }));
    }

    void StopLayout()
    {
        layoutVersion++;
        if (watch != null) watch.Dispose();
        watch = null;
        buttons = null;
        placement = new StripLayout.Placement();
        scanAfter = retryAfter = 0;
        RemoveTile();
    }

    async void MeasureButtons(StripLayout.Frame start)
    {
        int version = layoutVersion;
        measuring = true;
        try
        {
            var positions = await Task.Run(() => StripLayout.Buttons(start));
            if (version != layoutVersion || !UseStrip || quitting) return;
            // Do not lose valid button bounds if Explorer is still starting.
            if (positions.Items.Count == 0 ||
                (byStart && positions.Start.IsEmpty && buttons != null && !buttons.Start.IsEmpty && start.SameBar(buttons.Measured)))
            {
                retryAfter = layoutClock.ElapsedMilliseconds + 600;
                return;
            }
            var current = StripLayout.Capture(start.Shell);
            if (current == null || !current.SameBar(start) || current.Band != start.Band)
                return;
            bool verify = buttons == null || !start.SameBar(buttons.Measured) || start.Band != buttons.Measured.Band;
            buttons = positions;
            // Recheck once after Explorer finishes its own button animation.
            scanAfter = layoutClock.ElapsedMilliseconds + (verify ? 350 : 10000);
            if (tile != null && LightTaskbar() != lightBar) RemoveTile();
        }
        catch (Exception)
        {
            // Keep the previous measurement. The native exclusion zones remain live.
            if (version == layoutVersion) retryAfter = layoutClock.ElapsedMilliseconds + 800;
        }
        finally
        {
            measuring = false;
            QueueLayout();
        }
    }

    void DockTile()
    {
        if (!UseStrip || quitting) return;
        try
        {
            // Read current bounds even during a slow accessibility query. The
            // asynchronous result contains buttons only, never a tile position.
            var frame = StripLayout.Capture(StripLayout.Shell());
            if (frame == null)
            {
                if (watch != null) StopLayout();
                return;
            }
            if (watch == null) watch = new StripLayout.Watch(QueueLayout);
            watch.Update(frame);
            if (tile != null && (tile.IsDisposed || StripLayout.GetParent(tile.Handle) != frame.Shell))
                RemoveTile();

            long now = layoutClock.ElapsedMilliseconds;
            bool ready = buttons != null && frame.SameBar(buttons.Measured);
            if (!measuring && now >= retryAfter && (!ready || frame.Band != buttons.Measured.Band || now >= scanAfter))
                MeasureButtons(frame);
            if (!ready)
            {
                if (tile != null) RemoveTile();
                return;
            }

            var current = tile == null ? RectPx.Empty : StripLayout.Box(tile.Handle);
            var next = placement.Next(frame, buttons, current, now, motion, byStart);
            var cadence = TimeSpan.FromMilliseconds(placement.Tracking ? 16 : 160);
            if (layoutTimer.Interval != cadence) layoutTimer.Interval = cadence;
            if (next.IsEmpty)
            {
                if (tile != null) RemoveTile();
                return;
            }

            if (tile == null)
            {
                BuildTile(LightTaskbar());
                SizeTile(next.Width / frame.Scale);
                tile = StripLayout.Create(frame.Shell, next, tileRoot);
                tile.AddHook(NoActivate);
            }
            else if (current != next)
            {
                if (current.Width != next.Width) SizeTile(next.Width / frame.Scale);
                if (!StripLayout.Place(tile.Handle, frame.Shell, next))
                {
                    RemoveTile();
                    return;
                }
            }
            tileBounds = next;
        }
        catch (Exception)
        {
            StopLayout();
        }
    }

    void PositionPanel()
    {
        var area = SystemParameters.WorkArea;
        double dpi = StripLayout.GetDpiForWindow(StripLayout.Shell()) / 96.0;
        double x = tileBounds.IsEmpty || dpi <= 0 ? area.Right - 12 : (tileBounds.Left + tileBounds.Width / 2) / dpi;
        Left = Bound(x - W / 2, area.Left + 4, area.Right - W - 4);
        Top = Math.Max(area.Top, area.Bottom - H - 6);
    }

    void TogglePanel()
    {
        if (!UseStrip || quitting)
            return;
        if (IsVisible)
            HideMeter();
        else
            OpenStripPanel(false);
    }

    void OpenStripPanel(bool settings)
    {
        if (!UseStrip || quitting)
            return;
        open.Stop();
        fold.Stop();
        initial = false;
        manualFold = false;
        bool wasHidden = !IsVisible;
        if (mini)
        {
            mini = false;
            Settle();
        }

        if (WindowState != WindowState.Normal)
            WindowState = WindowState.Normal;
        PositionPanel();
        if (wasHidden)
        {
            Show();
            if (motion)
            {
                var tr = new TranslateTransform(0, 7);
                host.RenderTransform = tr;
                Ease(tr, TranslateTransform.YProperty, 0, 185);
                host.Opacity = .6;
                Ease(host, OpacityProperty, 1, 150);
            }
        }

        if (Opacity > 0)
            Activate();
        if (settings)
            ToggleSettings(true);
        WatchDesktop();
        Refresh(false);
        CheckLeave();
    }

    // The first 13 entries belong to older versions. Preserve their tray position.
    static bool PreferStart(string[] state)
    {
        bool value;
        return state.Length > 13 && bool.TryParse(state[13], out value) && value;
    }

    void SelectPosition(bool left)
    {
        if (byStart == left) return;
        byStart = left;
        Save();
        // Keep the settings panel under the pointer while moving the tile.
        DockTile();
    }

    Grid PositionOption()
    {
        var row = G(38);
        Put(row, T(Lang.Pick("任务栏位置", "Position"), 12.5, white), 3);
        var track = Box("#253241", 9);
        track.Width = 190;
        track.Height = 30;
        Put(row, track, 4, true);
        var segment = new Grid();
        track.Child = segment;
        var active = Box("#2B4351", 7);
        active.Width = 93;
        active.Height = 26;
        var shift = new TranslateTransform(byStart ? 0 : 93, 0);
        active.RenderTransform = shift;
        Put(segment, active, 2);
        var names = new[] { Lang.Pick("开始左侧", "Left of Start"), Lang.Pick("托盘左侧", "Left of tray") };
        var labels = new TextBlock[2];
        var options = new Border[2];
        Action paint = () =>
        {
            for (int i = 0; i < 2; i++)
            {
                bool selected = byStart == (i == 0);
                labels[i].Foreground = B(selected ? mint : white);
                labels[i].FontWeight = selected ? FontWeights.SemiBold : FontWeights.Normal;
                System.Windows.Automation.AutomationProperties.SetItemStatus(options[i],
                    selected ? Lang.Pick("已选择", "Selected") : "");
            }
        };
        Action<int> select = index =>
        {
            SelectPosition(index == 0);
            paint();
            Ease(shift, TranslateTransform.XProperty, byStart ? 0 : 93, 160);
        };
        for (int i = 0; i < 2; i++)
        {
            int index = i;
            var item = options[i] = Box("Transparent", 7);
            item.Focusable = true;
            item.Width = 93;
            item.Height = 26;
            item.BorderThickness = new Thickness(1);
            item.GotKeyboardFocus += (s, e) => item.BorderBrush = B(mint);
            item.LostKeyboardFocus += (s, e) => item.BorderBrush = null;
            var label = labels[i] = T(names[i], 12, white);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            item.Child = label;
            System.Windows.Automation.AutomationProperties.SetName(item, names[i]);
            Press(item, () => select(index), .97, 1.015);
            item.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Left || e.Key == Key.Right)
                {
                    int next = e.Key == Key.Left ? 0 : 1;
                    options[next].Focus();
                    select(next);
                }
                else if (e.Key == Key.Space || e.Key == Key.Enter) select(index);
                else return;
                e.Handled = true;
            };
            Put(segment, item, 2 + 93 * i);
        }
        paint();
        return row;
    }

    void SurfaceLabels()
    {
        if (tray == null)
            return;
        menu.Items[0].Text = stripMode ? Lang.Pick("显示用量面板", "Show usage panel") : Lang.Pick("显示悬浮窗", "Show floating widget");
        menu.Items[1].Text = stripMode ? Lang.Pick("收起面板", "Hide panel") : Lang.Pick("收至托盘", "Hide in tray");
        menu.Items[2].Text = Lang.Pick("用量监控设置", "Settings");
        swapSurface.Text = stripMode ? Lang.Pick("切回桌面悬浮窗", "Switch to floating widget") : Lang.Pick("在任务栏显示用量", "Show usage in taskbar");
        if (!stripMode)
            tray.Text = Lang.Pick("Codex 用量监控 · 单击显示，右键管理", "Codex Meter · Click to open, right-click for options");
        CloseHint();
    }

    void SetSurface(bool dock)
    {
        if (testing || quitting || sliding || stripMode == dock)
            return;
        if (settingsOpen)
            ToggleSettings(false);
        open.Stop();
        fold.Stop();
        StopDesktopWatch();
        if (dock)
        {
            savedX = Left + anchorX;
            savedY = Top + anchorY;
        }

        stripMode = dock;
        layoutVersion++;
        SurfaceLabels();
        ShowInTaskbar = !stripMode && onTaskbar;
        if (dock)
        {
            Hide();
            mini = false;
            Settle();
            DockTile();
            layoutTimer.Start();
        }
        else
        {
            layoutTimer.Stop();
            StopLayout();
            host.BeginAnimation(OpacityProperty, null);
            host.Opacity = 1;
            host.RenderTransform = Transform.Identity;
            mini = true;
            manualFold = true;
            Place(savedX, savedY);
            Settle();
            if (!IsVisible)
                Show();
        }

        Save();
    }

    void StartSurface()
    {
        stripReady = true;
        SurfaceLabels();
        layoutTimer.Tick += (o, e) => DockTile();
        Closed += (o, e) =>
        {
            stripReady = false;
            layoutTimer.Stop();
            StopLayout();
        };
        if (UseStrip)
        {
            ShowInTaskbar = false;
            mini = false;
            Settle();
            DockTile();
            layoutTimer.Start();
        }
        else
            Show();
        Refresh(true);
        tick.Start();
        CheckLeave();
    }
}
