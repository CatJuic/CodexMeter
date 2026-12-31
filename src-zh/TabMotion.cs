using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;

// The selector is the only moving background. All captions stay at their
// original coordinates. A new choice retargets from the on-screen values.
sealed class TabMotion
{
    const int DurationMs = 185;
    static readonly IEasingFunction curve = new CubicEase { EasingMode=EasingMode.EaseOut };
    readonly TranslateTransform marker;
    readonly double step;
    readonly TextBlock[] words;
    readonly SolidColorBrush lit,rest;
    Color active{get{return lit.Color;}}
    Color normal{get{return rest.Color;}}
    Color hover{get{return Color.FromRgb((byte)((normal.R*2+active.R)/3),(byte)((normal.G*2+active.G)/3),(byte)((normal.B*2+active.B)/3));}}
    readonly Func<bool> animate;
    int current = -1;
    bool retargeting;

    public TabMotion(TranslateTransform transform, double spacing, TextBlock[] captions,
        Brush selected, Brush idle, Func<bool> allowMotion)
    {
        marker=transform;
        step=spacing;
        words=captions;
        lit=(SolidColorBrush)selected;rest=(SolidColorBrush)idle;
        animate=allowMotion;
        marker.Changed+=(s,e)=>FollowMarker();
    }

    // The physical position is the single source for the accent. A jump over
    // several options never lights both endpoints or selects an interim page.
    void FollowMarker()
    {
        if (retargeting || current<0) return;
        double center=marker.X/step;
        for (int i=0;i<words.Length;i++)
        {
            double weight=Math.Max(0,Math.Min(1,(.5-Math.Abs(center-i))*3));
            Color ink=weight==0?normal:weight==1?active:
                Color.FromRgb((byte)Math.Round(normal.R+(active.R-normal.R)*weight),
                    (byte)Math.Round(normal.G+(active.G-normal.G)*weight),
                    (byte)Math.Round(normal.B+(active.B-normal.B)*weight));
            Paint(i,ink,0);
        }
    }

    void Paint(int i, Color to, int ms)
    {
        var old=(SolidColorBrush)words[i].Foreground;
        if(Frost.IsInk(lit) && (to==active||to==normal)){
            words[i].Foreground=to==active?lit:rest;return;
        }
        var from=old.Color;
        if (from==to && !old.HasAnimatedProperties) return;
        if (ms==0 && old!=lit && old!=rest && !old.IsFrozen && !old.HasAnimatedProperties)
        {
            old.Color=to;
            return;
        }
        var brush=new SolidColorBrush(to);
        words[i].Foreground=brush;
        if (ms>0 && from!=to)
            brush.BeginAnimation(SolidColorBrush.ColorProperty,
                new ColorAnimation(from,to,TimeSpan.FromMilliseconds(ms)){EasingFunction=curve,FillBehavior=FillBehavior.Stop});
    }

    public void Feedback(FrameworkElement hit, int i, Func<bool> allowed=null)
    {
        bool highlighted=false;
        hit.MouseEnter+=(s,e)=>{
            if (i==current || Math.Abs(marker.X-current*step)>.1 || (allowed!=null && !allowed())) return;
            highlighted=true;
            Paint(i,hover,animate()?80:0);
        };
        hit.MouseLeave+=(s,e)=>{
            if (highlighted && i!=current && Math.Abs(marker.X-current*step)<.1) Paint(i,normal,animate()?95:0);
            highlighted=false;
        };
    }

    public void Select(int index, bool transition=true)
    {
        bool run=transition && animate() && current>=0 && words[index].IsVisible;
        if (current==index && run) return;
        retargeting=true;
        current=index;
        double from=marker.X, to=index*step;
        marker.BeginAnimation(TranslateTransform.XProperty,null);
        marker.X=to;
        if (run && Math.Abs(from-to)>.01)
            marker.BeginAnimation(TranslateTransform.XProperty,
                new DoubleAnimation(from,to,TimeSpan.FromMilliseconds(DurationMs)){EasingFunction=curve,FillBehavior=FillBehavior.Stop});
        retargeting=false;
        FollowMarker();
    }

    // Move a single opaque page as one unit. Keep the distance short enough
    // that the user's eye never has to follow text across the entire panel.
    public static void Enter(FrameworkElement page, double direction, double vertical, bool enabled)
    {
        if (!enabled || (direction==0 && vertical==0)) { page.RenderTransform=Transform.Identity; return; }
        bool y=vertical!=0;
        double offset=y?Math.Sign(vertical)*5:Math.Sign(direction)*10;
        var shift=new TranslateTransform();
        page.RenderTransform=shift;
        shift.BeginAnimation(y?TranslateTransform.YProperty:TranslateTransform.XProperty,
            new DoubleAnimation(offset,0,TimeSpan.FromMilliseconds(DurationMs)){EasingFunction=curve,FillBehavior=FillBehavior.Stop});
    }

    // Only composite the progress bar. Width animations would invalidate the
    // parent list's layout on every frame of the tab change.
    public static void Fill(Border bar, double width, double ratio, bool enabled)
    {
        ratio=Math.Max(0,Math.Min(1,ratio));
        var scale=bar.RenderTransform as ScaleTransform;
        if (scale==null || scale.IsFrozen)
        {
            bar.Width=width;
            bar.RenderTransform=new ScaleTransform(ratio,1);
            return;
        }
        if (Math.Abs((double)scale.GetAnimationBaseValue(ScaleTransform.ScaleXProperty)-ratio)<.0001 && enabled) return;
        double start=scale.ScaleX;
        scale.BeginAnimation(ScaleTransform.ScaleXProperty,null);
        scale.ScaleX=ratio;
        if (enabled && bar.IsVisible && Math.Abs(start-ratio)>.0001)
            scale.BeginAnimation(ScaleTransform.ScaleXProperty,
                new DoubleAnimation(start,ratio,TimeSpan.FromMilliseconds(220)){EasingFunction=curve,FillBehavior=FillBehavior.Stop});
    }
}

// Preserve the measured rows of the three fixed filters. Collapsed lists
// cannot paint, accept clicks or contribute to the current scrolling range.
sealed class FilterViews<T>
{
    readonly StackPanel[] bodies = new StackPanel[3];
    readonly System.Collections.Generic.Dictionary<string,T>[] data =
        new System.Collections.Generic.Dictionary<string,T>[3];
    readonly Grid layer = new Grid();
    int selected = -1;

    public FilterViews(ScrollViewer scroll)
    {
        scroll.Content=layer;
    }

    public void Show(int index,out StackPanel panel,out System.Collections.Generic.Dictionary<string,T> lines)
    {
        if (index!=selected)
        {
            if (selected>=0) bodies[selected].Visibility=Visibility.Collapsed;
            if (bodies[index]==null)
            {
                data[index]=new System.Collections.Generic.Dictionary<string,T>();
                bodies[index]=new StackPanel();
                layer.Children.Add(bodies[index]);
            }
            bodies[index].Visibility=Visibility.Visible;
            selected=index;
        }
        panel=bodies[index];
        lines=data[index];
    }
}
