using System;
using System.IO;
using System.Threading;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Threading;
using Forms = System.Windows.Forms;

partial class Meter
{
    bool toTray = true, onTaskbar = false, quitting;
    Forms.NotifyIcon tray;
    Forms.ContextMenuStrip menu;
    System.Drawing.Icon logo;
    Border closeButton;
    void ReadTrayOptions()
    {
        try
        {
            var a = File.ReadAllLines(file);
            if (a.Length > 9)
                toTray = bool.Parse(a[9]);
            if (a.Length > 10)
                onTaskbar = bool.Parse(a[10]);
        }
        catch
        {
        }

        try
        {
            var a = File.ReadAllLines(file);
            stripMode = a.Length > 12 && bool.Parse(a[12]);
            byStart = PreferStart(a);
        }
        catch
        {
        }

        savedX = Left;
        savedY = Top;
        ShowInTaskbar = !stripMode && onTaskbar;
    }

    void CloseHint()
    {
        closeButton.ToolTip = toTray ? (stripMode ? Lang.Pick("收起面板，保留任务栏用量", "Hide panel and keep taskbar usage visible") : Lang.Pick("收至系统托盘，继续监控", "Send to tray and continue tracking")) : Lang.Pick("退出监控", "Exit Codex Meter");
    }

    Grid Option(string name, bool value, Action<bool> change)
    {
        return VerifiedOption(name, value, next =>
        {
            change(next);
            Save();
            return next;
        });
    }

    Grid VerifiedOption(string name, bool value, Func<bool, bool> apply)
    {
        var g = G(34);
        g.Background = Brushes.Transparent;
        Put(g, T(name, 12.5, white), 3);
        var back = Box(value ? "#2DAC91" : "#485868", 9);
        back.Width = 32;
        back.Height = 18;
        var dot = Box("#FFFFFF", 8);
        dot.Height = dot.Width = 14;
        dot.HorizontalAlignment = HorizontalAlignment.Left;
        var tr = new TranslateTransform(value ? 16 : 2, 0);
        dot.RenderTransform = tr;
        back.Child = dot;
        Put(g, back, 5, true);
        Action flip = () =>
        {
            value = apply(!value);
            back.Background = B(value ? "#2DAC91" : "#485868");
            Ease(tr, TranslateTransform.XProperty, value ? 16 : 2, 160);
        };
        Press(g, flip, .99, 1);
        g.Focusable = true;
        g.KeyDown += (s, e) =>
        {
            if (e.Key == System.Windows.Input.Key.Space || e.Key == System.Windows.Input.Key.Enter)
            {
                e.Handled = true;
                if (!e.IsRepeat)
                    flip();
            }
        };
        return g;
    }

    LoginShortcut startup = new LoginShortcut();
    Grid StartupOption()
    {
        string problem;
        bool current = startup.Read(out problem);
        var hint = T("", 11.5, dim);
        Action<bool, string> display = (on, issue) =>
        {
            hint.Text = issue ?? (on ? Lang.Pick("登录后仅显示任务栏用量", "Taskbar only at sign-in") : Lang.Pick("下次登录不自动启动", "Off at next sign-in"));
            hint.Foreground = B(issue == null ? dim : warm);
        };
        display(current, problem);
        var row = VerifiedOption(Lang.Pick("开机自启动", "Start at sign-in"), current, next =>
        {
            string err;
            bool actual = startup.Set(next, out err);
            display(actual, err);
            return actual;
        });
        row.ToolTip = Lang.Pick("只影响下次登录，当前监控会继续运行。", "Changes take effect at your next sign-in.");
        Put(row, hint, Lang.English ? 106 : 92);
        return row;
    }

    void HideMeter()
    {
        if (sliding)
            EndMotion();
        if (settingsOpen)
            ToggleSettings(false);
        open.Stop();
        fold.Stop();
        Save();
        Hide();
    }

    void RestoreMeter(bool settings)
    {
        if (quitting)
            return;
        if (UseStrip)
        {
            OpenStripPanel(settings);
            return;
        }

        if (sliding)
            EndMotion();
        if (WindowState != WindowState.Normal)
            WindowState = WindowState.Normal;
        initial = true;
        manualFold = false;
        open.Stop();
        fold.Stop();
        if (mini)
        {
            mini = false;
            Settle();
        }

        if (!IsVisible)
            Show();
        Activate();
        if (settings)
            ToggleSettings(true);
        Refresh(false);
        CheckLeave();
    }

    void StartTray()
    {
        logo = System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location);
        menu = new Forms.ContextMenuStrip();
        menu.Items.Add(Lang.Pick("显示悬浮窗", "Show floating widget"), null, (s, e) => RestoreMeter(false));
        menu.Items.Add(Lang.Pick("收至托盘", "Hide in tray"), null, (s, e) => HideMeter());
        menu.Items.Add(Lang.Pick("悬浮窗设置", "Widget settings"), null, (s, e) => RestoreMeter(true));
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(Lang.Pick("退出监控", "Exit Codex Meter"), null, (s, e) =>
        {
            quitting = true;
            Close();
        });
        swapSurface = new Forms.ToolStripMenuItem(Lang.Pick("切换显示方式", "Switch display mode"), null, (s, e) => SetSurface(!stripMode));
        menu.Items.Insert(3, swapSurface);
        menu.Opening += (s, e) =>
        {
            menu.Items[1].Enabled = IsVisible;
        };
        tray = new Forms.NotifyIcon
        {
            Text = Lang.Pick("Codex 用量监控 · 单击显示，右键管理", "Codex Meter · Click to open, right-click for options"),
            Icon = logo,
            ContextMenuStrip = menu
        };
        tray.MouseClick += (s, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left)
                RestoreMeter(false);
        };
        tray.Visible = true;
        Closing += (s, e) =>
        {
            if (toTray && !quitting)
            {
                e.Cancel = true;
                Dispatcher.BeginInvoke((Action)HideMeter);
            }
            else
                Save();
        };
        Closed += (s, e) =>
        {
            quitting = true;
            tray.Visible = false;
            tray.Dispose();
            menu.Dispose();
            logo.Dispose();
        };
        Application.Current.SessionEnding += (s, e) => quitting = true;
    }

    static void RunTray(string[] args)
    {
        bool login = args.Length == 1 && args[0] == "--taskbar";
        const string name = "CodexMeter_Desktop_1";
        bool first;
        using (var restore = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\" + name + "_Show"))
        using (var mutex = new Mutex(true, @"Local\" + name, out first))
        {
            // A delayed login shortcut must not pop open an already running panel.
            if (!first)
            {
                if (!login)
                    restore.Set();
                return;
            }

            var app = new Application();
            var w = new Meter();
            if (login)
            {
                w.stripMode = true;
                w.ShowInTaskbar = false;
            }

            w.StartTray();
            var waiter = ThreadPool.RegisterWaitForSingleObject(restore, (o, t) =>
            {
                if (!app.Dispatcher.HasShutdownStarted)
                    app.Dispatcher.BeginInvoke((Action)(() => w.RestoreMeter(false)));
            }, null, Timeout.Infinite, false);
            app.MainWindow = w;
            app.ShutdownMode = ShutdownMode.OnMainWindowClose;
            app.Startup += (s, e) =>
            {
                w.StartSurface();
            };
            try
            {
                app.Run();
            }
            finally
            {
                waiter.Unregister(null);
            }
        }
    }
}
