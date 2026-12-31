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
    bool stripMode, stripReady, measuring;
    double savedX, savedY;
    bool UseStrip
    {
        get
        {
            return stripMode && stripReady && !smoke && !testing;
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
    System.Windows.Shapes.Path tileArc, tilePulse;
    System.Windows.Shapes.Ellipse tileRing;
    SolidColorBrush tileInk, tileAccent, tileMuted, tileHighlight, tileAlert;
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
        tileAlert = StripColor(light ? "#BE1231" : "#FF9595");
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
        tileRing = new System.Windows.Shapes.Ellipse { Width = 16, Height = 16, StrokeThickness = 1.8 };
        logo.Children.Add(tileRing);
        tileArc = new System.Windows.Shapes.Path
        {
            Stroke = tileAccent,
            StrokeThickness = 1.9,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round
        };
        logo.Children.Add(tileArc);
        tilePulse = new System.Windows.Shapes.Path
        {
            Data = Geometry.Parse("M4 8H6L7.5 5.5 9.5 10.5 11 8H12"),
            Stroke = tileInk,
            StrokeThickness = 1.15,
            StrokeLineJoin = PenLineJoin.Round
        };
        logo.Children.Add(tilePulse);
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
        tileLabel.Text = full ? "周剩余" : medium ? "周余" : "周";
        totalLabel.Text = medium ? "累计" : "总";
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
        bool weekly = HasLimit && IsWeekly;
        bool low = weekly && quota.Left < weeklyThreshold;
        bool stale = failed || weekly && (DateTime.Now - quota.At).TotalMinutes > 2;
        string pct = weekly ? (stale ? "~" : "") + LimitText(low) : "—";
        long total = rows.Sum(r => Math.Max(0L, r.Total));
        string value = last == DateTime.MinValue ? "—" : (error.Length > 0 ? "~" : "") + N(total);
        // Recolor even when only the setting changed. Keep a red track at 0% too.
        tileWeekly.Foreground = low ? tileAlert : stale ? StripColor(lightBar ? "#8E4106" : "#FFD18D") : tileInk;
        // The taskbar background belongs to hover/press feedback only.
        tilePulse.Stroke = low ? tileAlert : tileInk;
        tileArc.Stroke = low ? tileAlert : tileAccent;
        tileRing.Stroke = low ? tileAlert : tileMuted;
        tileRing.Opacity = low ? .52 : .30;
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
        string note = "Codex  ·  周剩余额度 " + pct + (weekly ? "  ·  " + quota.Reset : "") + "\n累计 " + (last == DateTime.MinValue ? "读取中" : Exact(total) + " tokens");
        int unknown = rows.Count(r => r.Total < 0);
        if (unknown > 0)
            note += "  ·  " + unknown + " 条未计入";
        if (low)
            note += "\n周剩余额度低于 " + weeklyThreshold + "%";
        if (stale || error.Length > 0)
            note += "\n数据更新中，暂时显示上次读数";
        tileRoot.ToolTip = note + "\n单击查看明细，右键打开设置";
        if (tray != null)
            tray.Text = "Codex  ·  周余 " + pct + "  ·  累计 " + value;
    }

    void RemoveTile()
    {
        var old = tile;
        tile = null;
        tileRoot = null;
        tileBounds = RectPx.Empty;
        if (old != null && !old.IsDisposed)
        {
            StripLayout.Mark(old.Handle, false);
            old.Dispose();
        }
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

    readonly StripLayout.StartFollow follow = new StripLayout.StartFollow();
    bool readingStart;
    int? sampledStart;
    async void ReadLiveStart(StripLayout.ButtonScan scan)
    {
        if (readingStart || scan.StartElement == null) return;
        int stamp = follow.Revision;
        readingStart = true;
        try
        {
            int? x = await Task.Run(() =>
            {
                var rect = scan.StartElement.Current.BoundingRectangle;
                return rect.IsEmpty || rect.Width < 1 ? (int?)null : (int)Math.Floor(rect.Left);
            });
            if (quitting || !UseStrip || stamp != follow.Revision || !follow.Reading || !x.HasValue) return;
            if (sampledStart != x)
            {
                sampledStart = x;
                QueueLayout();
            }
        }
        catch (Exception) { /* A restarting Explorer invalidates old UIA objects. */ }
        finally { readingStart = false; }
    }

    // The idle dispatcher timer can be coalesced for an occluded panel.
    // Post at most one frame at a time while moving. No worker at rest.
    volatile int pulseGeneration;
    bool pulsing;
    void SetMotionPulse(bool active)
    {
        if (pulsing == active) return;
        pulsing = active;
        int generation = ++pulseGeneration;
        if (!active) return;
        var ui = Dispatcher;
        Action frame = () =>
        {
            if (generation == pulseGeneration && !dockQueued) DockTile();
        };
        var worker = new System.Threading.Thread(() =>
        {
            DispatcherOperation posted = null;
            while (generation == pulseGeneration && !ui.HasShutdownStarted)
            {
                System.Threading.Thread.Sleep(9);
                if (generation != pulseGeneration || ui.HasShutdownStarted) break;
                if (posted == null || posted.Status == DispatcherOperationStatus.Completed)
                    posted = ui.BeginInvoke(DispatcherPriority.Render, frame);
                else if (posted.Status == DispatcherOperationStatus.Aborted) break;
            }
        });
        worker.IsBackground = true;
        worker.Name = "Taskbar motion";
        worker.Start();
    }

    void StopLayout()
    {
        SetMotionPulse(false);
        layoutVersion++;
        if (watch != null) watch.Dispose();
        watch = null;
        follow.Reset();
        sampledStart = null;
        buttons = null;
        placement = new StripLayout.Placement();
        scanAfter = retryAfter = 0;
        RemoveTile();
    }

    async void MeasureButtons(StripLayout.Frame start)
    {
        int version = layoutVersion;
        int revision = follow.Revision;
        measuring = true;
        try
        {
            var positions = await Task.Run(() => StripLayout.Buttons(start));
            if (version != layoutVersion || !UseStrip || quitting || revision != follow.Revision) return;
            // Do not lose valid button bounds if Explorer is still starting.
            if (positions.Items.Count == 0 ||
                (byStart && positions.Start.IsEmpty && ((buttons != null && !buttons.Start.IsEmpty && start.SameBar(buttons.Measured)) || StripLayout.Provisional(start) != null)))
            {
                retryAfter = layoutClock.ElapsedMilliseconds + 600;
                return;
            }
            var current = StripLayout.Capture(start.Shell);
            if (current == null || !current.Ready || !current.SameBar(start) || current.Band != start.Band)
                return;
            bool verify = buttons == null || !start.SameBar(buttons.Measured) || start.Band != buttons.Measured.Band;
            buttons = positions;
            // Recheck once after Explorer finishes its own button animation.
            scanAfter = layoutClock.ElapsedMilliseconds + (verify ? 930 : 10000);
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
            if (!frame.Ready)
            {
                // Keep the last committed position until the shell is readable again.
                SetMotionPulse(false);
                return;
            }
            if (watch == null) watch = new StripLayout.Watch(QueueLayout);
            watch.Update(frame);
            if (tile != null && (tile.IsDisposed || StripLayout.GetParent(tile.Handle) != frame.Shell))
                RemoveTile();

            long now = layoutClock.ElapsedMilliseconds;
            bool ready = buttons != null && frame.SameBar(buttons.Measured);
            var active = buttons;
            bool linked = false;
            if (ready && byStart)
            {
                int revision = follow.Revision;
                int? leader = null;
                linked = frame.Peer != IntPtr.Zero;
                active = follow.Update(frame, buttons, now, motion, sampledStart, leader);
                if (revision != follow.Revision) sampledStart = null;
                if (follow.Reading) ReadLiveStart(buttons);
            }
            else { follow.Reset(); sampledStart = null; }
            if (!measuring && !follow.DelayScan(now) && now >= retryAfter && (!ready || frame.Band != buttons.Measured.Band || now >= scanAfter))
                MeasureButtons(frame);
            if (!ready)
            {
                SetMotionPulse(false);
                active = StripLayout.Provisional(frame);
                if (active == null)
                {
                    if (tile != null) RemoveTile();
                    return;
                }
            }

            var current = tile == null ? RectPx.Empty : StripLayout.Box(tile.Handle);
            var next = placement.Next(frame, active, current, now, motion, byStart);
            SetMotionPulse(follow.Tracking || placement.Tracking);
            if (next.IsEmpty)
            {
                if (tile != null) RemoveTile();
                return;
            }

            if (tile == null)
            {
                BuildTile(LightTaskbar());
                SizeTile(next.Width / frame.Scale);
                tile = StripLayout.Create(frame.Shell, next, tileRoot, QueueLayout);
                tile.AddHook(NoActivate);
            }
            else if (current.Width != next.Width) SizeTile(next.Width / frame.Scale);

            if (!StripLayout.Commit(frame,tile.Handle,current,next,linked)) return;
            StripLayout.Mark(tile.Handle, byStart && !active.Start.IsEmpty && next.Right + (int)Math.Ceiling(8 * frame.Scale) == active.Start.Left);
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
        tilePivot = tileBounds.IsEmpty ? .5 : Bound((x - Left) / W, .04, .96);
        Top = Math.Max(area.Top, area.Bottom - H - 6);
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
        return SegmentOption("任务栏位置", new[] { "开始左侧", "托盘左侧" }, byStart ? 0 : 1, i => SelectPosition(i == 0));
    }

    const int DefaultWeeklyThreshold = 20;
    static readonly int[] weeklyThresholds = { 10, 15, 20 };
    int weeklyThreshold = DefaultWeeklyThreshold;

    static int ReadWeeklyThreshold(string[] state)
    {
        int value;
        return state.Length > 14 && int.TryParse(state[14], out value) && weeklyThresholds.Contains(value)
            ? value : DefaultWeeklyThreshold;
    }

    Grid WeeklyOption()
    {
        var row = SegmentOption("周剩余低于此值标红", weeklyThresholds.Select(v => v + "%").ToArray(),
            Array.IndexOf(weeklyThresholds, weeklyThreshold), i =>
            {
                weeklyThreshold = weeklyThresholds[i];
                ShowLimit();
                Save();
            });
        row.ToolTip = "周剩余额度低于所选百分比时，数字和圆环会变红。";
        return row;
    }

    void SurfaceLabels()
    {
        if (tray == null)
            return;
        menu.Items[0].Text = stripMode ? "显示用量面板" : "显示悬浮窗";
        menu.Items[1].Text = stripMode ? "收起面板" : "收至托盘";
        menu.Items[2].Text = "用量监控设置";
        swapSurface.Text = stripMode ? "切回桌面悬浮窗" : "在任务栏显示用量";
        if (!stripMode)
            tray.Text = "Codex 用量监控 · 单击显示，右键管理";
        CloseHint();
    }

    void SetSurface(bool dock)
    {
        if (smoke || testing || quitting || sliding || stripMode == dock)
            return;
        if (settingsOpen)
            ToggleSettings(false);
        open.Stop();
        fold.Stop();
        StopDesktopWatch();
        ResetStripAnimation();
        ClearTransition();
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
            ++stripEpoch;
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
        if (UseStrip) WarmPanel();
        tick.Start();
        CheckLeave();
    }
}
