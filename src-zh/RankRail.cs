using System;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;

// Draw the fill, its edge and the clipped foreground in one pass. The text
// never moves. A sliding boundary can cut through a glyph without briefly
// making the entire word change color against the wrong surface.
sealed class RankRail : FrameworkElement
{
    static DependencyProperty State(string name){
        return DependencyProperty.Register(name,typeof(double),typeof(RankRail),
            new FrameworkPropertyMetadata(0d,FrameworkPropertyMetadataOptions.AffectsRender));
    }
    static readonly DependencyProperty Position=State("Position"), Stretch=State("Stretch"),
        Pressure=State("Pressure"), Heat=State("Heat");
    readonly string[] names;
    readonly Func<bool> motion,highlight;
    readonly Action<int> change;
    readonly Border[] zones;
    readonly SolidColorBrush ink,reverse,accent;
    readonly Pen rim,focus;
    readonly Brush shadow,glint;
    readonly FormattedText[,] text;
    int current,hot=-1,pressed=-1;
    double dpi;
    static SolidColorBrush Solid(Color c){var b=new SolidColorBrush(c);b.Freeze();return b;}
    static double Linear(byte component){
        double s=component/255.0;return s<=.04045?s/12.92:Math.Pow((s+.055)/1.055,2.4);
    }
    static double Light(Color c){return .05+.2126*Linear(c.R)+.7152*Linear(c.G)+.0722*Linear(c.B);}
    static double Contrast(Color a,Color b){double k=Light(a)/Light(b);return Math.Max(k,1/k);}
    static Color Mix(Color a,Color b,double t){
        return Color.FromRgb((byte)Math.Round(a.R+(b.R-a.R)*t),(byte)Math.Round(a.G+(b.G-a.G)*t),
            (byte)Math.Round(a.B+(b.B-a.B)*t));
    }
    static Color Against(Color color,Color back,double ratio){
        Color edge=Light(back)>.23?Colors.Black:Colors.White;
        for(int n=0;n<=32;n++){
            var c=Mix(color,edge,n/32.0);
            if(Contrast(c,back)>=ratio)return c;
        }
        return edge;
    }

    RankRail(string[] labels,int initial,Color track,Color tint,SolidColorBrush normalPen,Func<bool> animate,
        Func<bool> hover,Action<int> changed){
        IsHitTestVisible=false;names=labels;motion=animate;highlight=hover;change=changed;
        zones=new Border[names.Length];text=new FormattedText[2,names.Length];
        current=initial;SetValue(Position,(double)initial);
        if(Frost.IsInk(normalPen)){
            ink=reverse=normalPen;
            accent=Solid(Color.FromArgb(63,255,255,255));
            rim=new Pen(Brushes.Transparent,.75);focus=new Pen(ink,1);
            shadow=glint=Brushes.Transparent;
            return;
        }
        var normal=normalPen.Color;
        var face=Against(tint,track,3.2);
        accent=Solid(face);ink=Solid(Against(normal,track,5.0));
        reverse=Solid(Against(Light(face)>.23?Color.FromRgb(15,25,34):Colors.White,face,4.5));
        rim=new Pen(Solid(Mix(face,Colors.Black,.16)),.75);rim.Freeze();
        focus=new Pen(ink,1);focus.Freeze();
        shadow=Solid(Color.FromArgb(55,12,9,23));
        glint=Solid(Color.FromArgb(55,255,255,255));
    }
    internal static Border Create(string title,string[] labels,int initial,double width,double height,
        Brush background,Brush tint,Brush normal,Func<bool> animate,Func<bool> hover,Action<int> change){
        var shell=new Border{Width=width,Height=height,CornerRadius=new CornerRadius(9),Background=background};
        var panel=new Grid();shell.Child=panel;
        var rail=new RankRail(labels,initial,((SolidColorBrush)background).Color,
            ((SolidColorBrush)tint).Color,(SolidColorBrush)normal,animate,hover,change);
        panel.Children.Add(rail);
        double step=(width-4)/labels.Length;
        for(int i=0;i<labels.Length;i++){
            var zone=new Border{HorizontalAlignment=HorizontalAlignment.Left,Width=step,Height=height-2,
                Margin=new Thickness(2+i*step,0,0,0),Cursor=Cursors.Hand,Background=Brushes.Transparent,Focusable=true};
            AutomationProperties.SetName(zone,title+" "+labels[i]);
            panel.Children.Add(zone);rail.Bind(zone,i);
        }
        rail.Describe();
        return shell;
    }
    void Describe(){
        for(int i=0;i<names.Length;i++)
            AutomationProperties.SetItemStatus(zones[i],i==current?"已选择":"");
    }
    double Read(DependencyProperty property){return (double)GetValue(property);}
    void Glide(DependencyProperty property,double to,int ms,double bulge=0){
        double from=Read(property);
        if(!motion()||!IsVisible||ms==0||(Math.Abs(from-to)<.0001&&bulge==0)){
            SetValue(property,to);BeginAnimation(property,null);return;
        }
        // WPF can render once before the first clock tick. Keep the visible
        // value underneath the new animation, including on rapid reversal.
        SetValue(property,from);
        BeginAnimation(property,null);
        var time=TimeSpan.FromMilliseconds(ms);
        var a=new DoubleAnimationUsingKeyFrames{Duration=time,FillBehavior=FillBehavior.HoldEnd};
        a.KeyFrames.Add(new LinearDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.Zero)));
        if(bulge>0)a.KeyFrames.Add(new SplineDoubleKeyFrame(bulge,KeyTime.FromPercent(.35),new KeySpline(.2,0,.36,1)));
        a.KeyFrames.Add(new SplineDoubleKeyFrame(to,KeyTime.FromTimeSpan(time),new KeySpline(.23,.08,.20,1)));
        BeginAnimation(property,a);
    }
    void Choose(int index){
        if(index==current)return;
        double distance=Math.Abs(index-Read(Position));
        int ms=175+(int)(Math.Min(3,distance)*24);
        current=index;
        Glide(Heat,0,0);
        Glide(Position,index,ms);
        Glide(Stretch,0,ms,Math.Min(5.0,distance*2.3));
        Describe();
        change(index);
    }
    void Bind(Border zone,int index){
        zones[index]=zone;
        zone.MouseEnter+=(s,e)=>{
            if(zone.IsMouseCaptured){pressed=index;Glide(Pressure,1,65);}
            if(!highlight()||index==current)return;
            hot=index;Glide(Heat,1,90);
        };
        zone.MouseLeave+=(s,e)=>{
            if(hot==index)Glide(Heat,0,95);
            if(pressed==index)Glide(Pressure,0,70);
        };
        zone.MouseLeftButtonDown+=(s,e)=>{
            e.Handled=true;
            if(zone.CaptureMouse()){pressed=index;Glide(Pressure,1,68);}
        };
        zone.LostMouseCapture+=(s,e)=>{if(pressed==index)Glide(Pressure,0,110);};
        zone.MouseLeftButtonUp+=(s,e)=>{
            e.Handled=true;
            if(!zone.IsMouseCaptured)return;
            var point=e.GetPosition(zone);
            zone.ReleaseMouseCapture();
            if(point.X>=0&&point.X<zone.ActualWidth&&point.Y>=0&&point.Y<zone.ActualHeight)Choose(index);
        };
        zone.GotKeyboardFocus+=(s,e)=>InvalidateVisual();
        zone.LostKeyboardFocus+=(s,e)=>InvalidateVisual();
        zone.KeyDown+=(s,e)=>{
            int next=index;
            if(e.Key==Key.Left)next=Math.Max(0,index-1);
            else if(e.Key==Key.Right)next=Math.Min(names.Length-1,index+1);
            else if(e.Key!=Key.Enter&&e.Key!=Key.Space)return;
            e.Handled=true;
            if(next!=index)zones[next].Focus();
            Choose(next);
        };
    }
    void Write(DrawingContext dc,double step,int layer){
        for(int i=0;i<names.Length;i++){
            var word=text[layer,i];
            dc.DrawText(word,new Point(2+step*(i+.5)-word.Width/2,(ActualHeight-word.Height)/2));
        }
    }
    protected override void OnRender(DrawingContext dc){
        double px=VisualTreeHelper.GetDpi(this).PixelsPerDip;
        if(px!=dpi){
            dpi=px;
            var font=new Typeface(new FontFamily("Segoe UI, Microsoft YaHei UI"),FontStyles.Normal,FontWeights.SemiBold,FontStretches.Normal);
            for(int i=0;i<names.Length;i++)for(int n=0;n<2;n++)
                text[n,i]=new FormattedText(names[i],CultureInfo.CurrentUICulture,FlowDirection.LeftToRight,font,12.5,n==0?ink:reverse,dpi);
        }
        double step=(ActualWidth-4)/names.Length,h=ActualHeight;
        if(step<8||h<12)return;
        double pos=Read(Position),stretch=Read(Stretch),press=Read(Pressure);
        bool settled=Math.Abs(pos-current)<.002;
        if(settled&&hot>=0&&hot!=current&&Read(Heat)>.001){
            dc.PushOpacity(.095*Read(Heat));
            dc.DrawRoundedRectangle(accent,null,new Rect(3+hot*step,3,step-2,h-6),6,6);dc.Pop();
        }
        if(settled&&pressed>=0&&press>.001&&pressed!=current){
            dc.PushOpacity(.18*press);
            dc.DrawRoundedRectangle(accent,rim,new Rect(4+pressed*step,4,step-4,h-8),6,6);dc.Pop();
        }
        Write(dc,step,0);
        double inset=settled&&pressed==current?press:0;
        double left=Math.Max(2.25,2.5+step*pos-stretch*.5+inset);
        double right=Math.Min(ActualWidth-2.25,1.5+step*(pos+1)+stretch*.5-inset);
        var rect=new Rect(left,2.5+inset,right-left,h-5-2*inset);
        var under=rect;under.Offset(0,1.2*(1-inset));
        dc.DrawRoundedRectangle(shadow,null,under,6.8,6.8);
        dc.DrawRoundedRectangle(accent,rim,rect,6.8,6.8);
        dc.PushClip(new RectangleGeometry(rect,6.8,6.8));
        dc.DrawRectangle(glint,null,new Rect(left+5,rect.Top+.45,rect.Width-10,.7));
        Write(dc,step,1);dc.Pop();
        for(int i=0;i<zones.Length;i++)if(zones[i].IsKeyboardFocused)
            dc.DrawRoundedRectangle(null,focus,new Rect(2+i*step,1,step,h-2),8,8);
    }
}
