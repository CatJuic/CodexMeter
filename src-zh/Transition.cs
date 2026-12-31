using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

// Shared interaction behaviour for the two local panels.
partial class Meter
{
    // Unit step response of a critically damped spring, normalized to settle
    // exactly on the last frame (no bounce or final correction of the title).
    sealed class SettleCurve : EasingFunctionBase
    {
        protected override Freezable CreateInstanceCore() { return new SettleCurve(); }
        protected override double EaseInCore(double t)
        {
            const double w = 7.35;
            return (1 - (1 + w * t) * Math.Exp(-w * t)) / (1 - (1 + w) * Math.Exp(-w));
        }
    }
    static readonly IEasingFunction spring = new SettleCurve { EasingMode = EasingMode.EaseIn };
    static readonly IEasingFunction smooth = new QuadraticEase { EasingMode = EasingMode.EaseInOut };
    static readonly IEasingFunction retract = new SineEase { EasingMode = EasingMode.EaseInOut };
    static DoubleAnimation Travel(double from, double to, int ms, IEasingFunction curve)
    {
        return new DoubleAnimation(from, to, TimeSpan.FromMilliseconds(ms)) {
            EasingFunction = curve, FillBehavior = FillBehavior.Stop
        };
    }

    bool stripClosing;
    int stripEpoch;
    double tilePivot = .5;
    RectangleGeometry stripCrop;
    Geometry savedClip;
    const double tucked = .16;
    void ResetStripAnimation()
    {
        ++stripEpoch;
        stripClosing = false;
        host.BeginAnimation(OpacityProperty, null);
        host.Opacity = 1;
        host.RenderTransform = Transform.Identity;
        host.RenderTransformOrigin = new Point(0, 0);
        host.IsHitTestVisible = true;
        if(stripCrop!=null && host.Clip==stripCrop)host.Clip=savedClip;
        stripCrop=null;savedClip=null;
        if(frost!=null) frost.Refresh();
    }

    // Do one-time WPF layout and the read-only shortcut lookup off the
    // critical first click. No call to Show, Activate or Save here.
    void WarmPanel()
    {
        System.Threading.Tasks.Task.Run(() => { string problem; startup.Read(out problem); });
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.ApplicationIdle, (Action)(() =>
        {
            if (quitting || IsVisible || !UseStrip || Dispatcher.HasShutdownStarted) return;
            new System.Windows.Interop.WindowInteropHelper(this).EnsureHandle();
            host.Measure(new Size(W, H));
            host.Arrange(new Rect(0, 0, W, H));
            host.UpdateLayout();
        }));
    }

    // Reveal a rounded region. The glyphs beneath the clip are laid out
    // exactly once, at their final size and without an opacity animation.
    Rect RevealBounds(double fraction)
    {
        double h=H*fraction,w=W*(.77+.23*fraction);
        return new Rect((W-w)*tilePivot,H-h,w,h);
    }
    void SetPivot(double fraction)
    {
        savedClip=host.Clip;
        stripCrop=new RectangleGeometry(RevealBounds(fraction),Frost.Radius,Frost.Radius);
        host.Clip=stripCrop;
    }

    void RevealPanel()
    {
        bool fresh = !IsVisible;
        if (!fresh && !stripClosing) return;
        stripClosing = false;
        host.IsHitTestVisible = true;
        if (!motion)
        {
            ResetStripAnimation();
            if (fresh) Show();
            return;
        }
        if (fresh)
        {
            ResetStripAnimation();
            SetPivot(tucked);
            Show();
        }
        AnimatePanel(false);
    }

    void AnimatePanel(bool closing)
    {
        if(frost!=null) frost.Follow();
        int epoch = ++stripEpoch;
        Rect from=stripCrop.Rect;
        Rect target=RevealBounds(closing?tucked:1);
        double remaining=Bound(Math.Abs(target.Height-from.Height)/Math.Max(1,H*(1-tucked)),0,1);
        int duration=(int)((closing?136:235)*(.42+.58*Math.Sqrt(remaining)));
        var reveal=new RectAnimation(from,target,TimeSpan.FromMilliseconds(duration)){
            EasingFunction=closing?smooth:spring,FillBehavior=FillBehavior.HoldEnd
        };
        reveal.Completed+=(s,e)=>{
            if(epoch!=stripEpoch||quitting)return;
            if(closing)FinishHide();
            else ResetStripAnimation();
        };
        stripCrop.BeginAnimation(RectangleGeometry.RectProperty,reveal);
    }

    void CloseStripPanel()
    {
        if (stripClosing || !IsVisible || quitting) return;
        StopDesktopWatch();
        stripClosing = true;
        open.Stop();
        fold.Stop();
        if (!motion) { FinishHide(); return; }
        host.IsHitTestVisible = false;
        if (stripCrop == null) SetPivot(1);
        AnimatePanel(true);
    }
    void FinishHide()
    {
        Hide();
        ResetStripAnimation();
        ClearTransition();
        if (settingsOpen) ToggleSettings(false);
        Fit();
    }
    void TogglePanel()
    {
        if (!UseStrip || quitting) return;
        if (IsVisible && !stripClosing) HideMeter();
        else OpenStripPanel(false);
    }
    void OpenStripPanel(bool settings)
    {
        if (!UseStrip || quitting) return;
        open.Stop();
        fold.Stop();
        initial = manualFold = false;
        if (mini) { mini = false; Settle(); }
        if (WindowState != WindowState.Normal) WindowState = WindowState.Normal;
        if (settings != settingsOpen && (settings || !IsVisible || stripClosing))
            ToggleSettings(settings);
        if (!IsVisible)
        {
            Fit();
            PositionPanel();
        }
        RevealPanel();
        if (Opacity > 0) Activate();
        WatchDesktop();
        Refresh(false);
        CheckLeave();
    }

    // Once open, neither live row counts nor a page change may move a button
    // out from under the pointer. Re-evaluate natural height on the next open.
    double DisplayHeight(double normal, double settings)
    {
        double wanted = settingsOpen ? settings : normal;
        if (ready && IsVisible && !mini) wanted = H;
        return Math.Min(SystemParameters.WorkArea.Height - 14, wanted);
    }

    Grid pageViewport, pageContent;
    TabMotion primaryTabs;
    void SetupPages(StackPanel lower, params ScrollViewer[] pages)
    {
        int index = lower.Children.IndexOf(pages[0]);
        pageViewport = new Grid();
        pageContent = new Grid();
        SkinScrollbars(pageContent);
        foreach (var page in pages)
        {
            lower.Children.Remove(page);
            pageContent.Children.Add(page);
        }
        pageViewport.Children.Add(pageContent);
        // Each ScrollViewer clips its own contents. Leave the outer margin for motion.
        var slot = new Grid();
        slot.Children.Add(pageViewport);
        lower.Children.Insert(index, slot);
    }
    // Used only for an explicit theme change, never for navigating between tabs.
    Image CaptureLayer(FrameworkElement source)
    {
        if (!motion || !IsVisible || mini || sliding || !source.IsVisible ||
            source.ActualWidth < 1 || source.ActualHeight < 1) return null;
        try
        {
            var dpi = VisualTreeHelper.GetDpi(source);
            var frame = new RenderTargetBitmap((int)Math.Ceiling(source.ActualWidth * dpi.DpiScaleX),
                (int)Math.Ceiling(source.ActualHeight * dpi.DpiScaleY),
                dpi.PixelsPerInchX, dpi.PixelsPerInchY, PixelFormats.Pbgra32);
            frame.Render(source);
            frame.Freeze();
            return new Image { Source = frame, Stretch = Stretch.Fill, IsHitTestVisible = false };
        }
        catch (InvalidOperationException) { return null; }
        catch (System.Runtime.InteropServices.COMException) { return null; }
    }
    void ClearTransition()
    {
        if (pageContent != null) pageContent.RenderTransform=Transform.Identity;
        if (scroll != null) scroll.RenderTransform=Transform.Identity;
    }
    void SwapPage(Action update, double dx, double dy = 0)
    {
        ClearTransition();
        update();
        TabMotion.Enter(pageContent,dx,dy,motion && IsVisible && !mini && !sliding);
    }
    void FadeLayer(Grid owner, Image old, int ms)
    {
        var fade = Travel(1, 0, ms, ms < 100
            ? (IEasingFunction)new QuadraticEase { EasingMode = EasingMode.EaseOut } : smooth);
        fade.FillBehavior = FillBehavior.HoldEnd;
        fade.Completed += (s, e) =>
        {
            owner.Children.Remove(old);
        };
        old.BeginAnimation(OpacityProperty, fade);
    }
    void TintTransition(Image old)
    {
        if (old == null) return;
        host.Children.Add(old);
        FadeLayer(host, old, 236);
    }
    static void Tint(Border box, string key)
    {
        var before = box.Background as SolidColorBrush;
        var after = (SolidColorBrush)B(key);
        if (!motion || before == null || before.Color == after.Color) { box.Background = after; return; }
        var ink = after.Clone();
        box.Background = ink;
        ink.BeginAnimation(SolidColorBrush.ColorProperty,
            new ColorAnimation(before.Color, after.Color, TimeSpan.FromMilliseconds(180)) {
                EasingFunction = smooth, FillBehavior = FillBehavior.Stop
            });
    }

    void MotionOptions(StackPanel list)
    {
        list.Children.Add(Option("减少动态效果", reduce, value =>
        {
            reduce = value;
            motion = !value && SystemParameters.ClientAreaAnimation;
            if (!motion)
            {
                ClearTransition();
                ResetStripAnimation();
            }
        }));
        list.Children.Add(SegmentOption("移开后收起", new[] { "0.6 秒", "1.2 秒", "2.5 秒" },
            waitIndex, i => { waitIndex = i; Save(); }));
    }
    Grid SegmentOption(string title, string[] names, int selectedIndex, Action<int> change)
    {
        var row = G(38);
        Put(row, T(title, 12.5, white), 3);
        var track = Box("#253241", 9);
        track.Width = 190;
        track.Height = 30;
        Put(row, track, 4, true);
        var segment = new Grid();
        track.Child = segment;
        var active = Box("#2B4351", 7);
        double width = (track.Width - 4) / names.Length;
        active.Width = width;
        active.Height = 26; if(glass)Frost.Selector(active);
        var shift = new TranslateTransform(width * selectedIndex, 0);
        active.RenderTransform = shift;
        Put(segment, active, 2);
        var labels = new TextBlock[names.Length];
        var options = new Border[names.Length];
        var tabs = new TabMotion(shift,width,labels,B(glass?white:mint),B(glass?dim:white),()=>motion);
        Action paint = () =>
        {
            for (int i = 0; i < names.Length; i++)
            {
                bool selected = i == selectedIndex;
                System.Windows.Automation.AutomationProperties.SetItemStatus(options[i],
                    selected ? "已选择" : "");
            }
        };
        Action<int> select = index =>
        {
            if (selectedIndex == index) return;
            selectedIndex = index;
            change(index);
            paint();
            tabs.Select(index);
        };
        for (int i = 0; i < names.Length; i++)
        {
            int index = i;
            var item = options[i] = Box("Transparent", 7);
            item.Focusable = true;
            item.Width = width;
            item.Height = 26;
            item.BorderThickness = new Thickness(1);
            item.GotKeyboardFocus += (s, e) => item.BorderBrush = B(mint);
            item.LostKeyboardFocus += (s, e) => item.BorderBrush = null;
            var label = labels[i] = T(names[i], 12, white);
            label.HorizontalAlignment = HorizontalAlignment.Center;
            item.Child = label;
            System.Windows.Automation.AutomationProperties.SetName(item, title + " " + names[i]);
            Press(item, () => select(index), .99, 1);
            tabs.Feedback(item,index);
            item.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Left || e.Key == Key.Right)
                {
                    int next = Math.Max(0, Math.Min(names.Length - 1, index + (e.Key == Key.Left ? -1 : 1)));
                    options[next].Focus();
                    select(next);
                }
                else if (e.Key == Key.Space || e.Key == Key.Enter) select(index);
                else return;
                e.Handled = true;
            };
            Put(segment, item, 2 + width * i);
        }
        paint();
        tabs.Select(selectedIndex,false);
        return row;
    }

}
