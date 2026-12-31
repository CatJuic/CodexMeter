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
using Path=System.IO.Path;

[assembly: System.Reflection.AssemblyTitle("Codex Meter · 用量监控")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.2.0")]

class Gauge:FrameworkElement{
 public static readonly DependencyProperty RatioProperty=DependencyProperty.Register("Ratio",typeof(double),typeof(Gauge),new FrameworkPropertyMetadata(0.0,FrameworkPropertyMetadataOptions.AffectsRender));
 public double Ratio{get{return (double)GetValue(RatioProperty);}set{SetValue(RatioProperty,value);}}
 public bool Caution;
 public Brush LowInk;
 static Point At(double a,double r,double c){return new Point(c+r*Math.Sin(a),c-r*Math.Cos(a));}
 // Draw just the large gauge at physical pixel resolution. Signed distances
 // give both the circular edges and the two round caps the same coverage.
 // The central percentage stays a native WPF TextBlock above this bitmap.
 WriteableBitmap band;
 int[] pixels;
 static double Coverage(double distance,double half){
    return Math.Max(0,Math.Min(1,.5+(half-distance)/1.18));
 }
 static int ByteOf(double v){return Math.Min(255,Math.Max(0,(int)(v+.5)));}
 void PaintRing(DrawingContext dc,double r,double th,Brush rail,Brush fill,double ratio){
    var dpi=VisualTreeHelper.GetDpi(this);
    int w=(int)Math.Round(RenderSize.Width*dpi.DpiScaleX),h=(int)Math.Round(RenderSize.Height*dpi.DpiScaleY);
    if(w<2||h<2)return;
    if(band==null||band.PixelWidth!=w||band.PixelHeight!=h){
        band=new WriteableBitmap(w,h,96*dpi.DpiScaleX,96*dpi.DpiScaleY,PixelFormats.Pbgra32,null);
        pixels=new int[w*h];
    }else Array.Clear(pixels,0,pixels.Length);
    var track=((SolidColorBrush)rail).Color;
    var grad=fill as LinearGradientBrush;
    Color from=grad==null?((SolidColorBrush)fill).Color:grad.GradientStops[0].Color;
    Color to=grad==null?from:grad.GradientStops[1].Color;
    double scale=Math.Min(w,h)/Width,rad=r*scale,half=th*scale/2;
    double theta=ratio*2*Math.PI,s=Math.Sin(theta),c=Math.Cos(theta);
    double endX=rad*s,endY=-rad*c;
    double trackAlpha=track.A/255.0*(LowInk==null?1:.46);
    double bound=rad+half+1,inner=Math.Max(0,rad-half-1);
    for(int j=0;j<h;j++){
        double y=j+.5-h*.5;
        for(int i=0;i<w;i++){
            double x=i+.5-w*.5,d2=x*x+y*y;
            if(d2>bound*bound||d2<inner*inner)continue;
            double distance=Math.Abs(Math.Sqrt(d2)-rad);
            double baseMask=Coverage(distance,half);
            if(baseMask<=0)continue;
            bool beforeEnd=x*c+y*s<=0;
            bool inside=ratio>=1 || (ratio<=.5 ? x>=0 && beforeEnd : x>=0 || beforeEnd);
            if(!inside){
                double dx=x-endX,dy=y-endY;
                distance=Math.Sqrt(Math.Min(x*x+(y+rad)*(y+rad),dx*dx+dy*dy));
            }
            double arc=ratio<=0?0:Math.Min(baseMask,Coverage(distance,half));
            double k=Math.Max(0,Math.Min(1,.5+(.9612617*x+.2756374*y)/(2*rad)));
            double a=arc*(from.A+(to.A-from.A)*k)/255.0;
            double b=(baseMask-a)*trackAlpha;
            pixels[j*w+i]=(ByteOf((a+b)*255)<<24)|
                (ByteOf((from.R+(to.R-from.R)*k)*a+track.R*b)<<16)|
                (ByteOf((from.G+(to.G-from.G)*k)*a+track.G*b)<<8)|
                ByteOf((from.B+(to.B-from.B)*k)*a+track.B*b);
        }
    }
    band.WritePixels(new Int32Rect(0,0,w,h),pixels,w*4,0);
    dc.DrawImage(band,new Rect(RenderSize));
 }
 protected override void OnRender(DrawingContext dc){
 double c=Width/2;bool tiny=c<25;double r=c-(tiny?2:8),th=tiny?3:Meter.glass?8:6;
 var center=new Point(c,c);var ink=LowInk??Meter.B(Caution?"#FFC77E":"#72E5C1");
 if(!tiny&&!Meter.glass)for(int i=0;i<48;i++){double theta=Math.PI*i/24;
 dc.DrawLine(new Pen(Meter.B(i%4==0?"#9CB9BE":"#4B636E"),1.1),At(theta,c-1,c),At(theta,c-(i%4==0?5:3),c));}
 if(!tiny){
    double ratio=Math.Max(0,Math.Min(1,Ratio));
    PaintRing(dc,r,th,LowInk??Meter.B("#314454"),LowInk!=null||Caution?ink:Meter.Grad("#60EAC5","#67B9FB"),ratio);
    if(!Meter.glass && ratio>0)dc.DrawEllipse(Meter.B("#EEFFFB"),new Pen(ink,1.4),At(ratio*2*Math.PI,r,c),3.3,3.3);
    return;
 }
 if(LowInk!=null)dc.PushOpacity(.46);
 dc.DrawEllipse(null,new Pen(LowInk??Meter.B("#314454"),th),center,r,r);
 if(LowInk!=null)dc.Pop();
 var p=new Pen(LowInk!=null||Caution?ink:Meter.Grad("#60EAC5","#67B9FB"),th){StartLineCap=PenLineCap.Round,EndLineCap=PenLineCap.Round};
 double angle=Math.Min(.99999,Ratio)*2*Math.PI;
 if(angle<=0)return;
 var g=new StreamGeometry();using(var w=g.Open()){
 w.BeginFigure(At(0,r,c),false,false);w.ArcTo(At(angle,r,c),new Size(r,r),0,angle>Math.PI,SweepDirection.Clockwise,true,false);}
 dc.DrawGeometry(null,p,g);
 }
}
partial class Meter:Window{
 const double W=366,CW=240,CH=52;
 const string white="#F5F8FF",mint="#70E5C1",dim="#A5B6C9",warm="#FFCB83";
 static int theme=2;
 internal static bool glass;
 Frost frost;
    readonly GlassTuning tuning=new GlassTuning();
 int waitIndex=1;
 static readonly int[] waits={600,1200,2500};
 static string Paint(string x){
 if(!glass&&theme==0||x=="Transparent")return x;
 int k;
 switch(x){
 case "#111D29":case "#0E151F":case "#101D28":k=0;break;
 case "#10141F":case "#121A2C":case "#090F19":k=1;break;
 case "#19343C":case "#172836":case "#16313A":case "#344654":case "#233546":k=2;break;
 case "#1B263D":k=3;break;
 case "#F5F8FF":k=4;break;
 case "#A5B6C9":case "#9CB9BE":case "#4B5A6B":k=5;break;
 case "#70E5C1":case "#72E5C1":case "#60EAC5":case "#2DAC91":k=6;break;
 case "#67B9FB":case "#66ADD8":k=7;break;
 case "#253241":case "#314454":case "#283441":case "#3A5260":k=8;break;
 case "#394954":case "#374957":case "#466072":case "#4B636E":case "#485868":k=9;break;
 case "#2B4351":k=10;break;
 case "#FFC77E":case "#FFCB83":k=11;break;
 default:return x;}
 return "#"+(glass?Frost.ColorsBlue:palettes[theme])[k];}
 static Brush Raw(string hex){return (Brush)new BrushConverter().ConvertFrom("#"+hex);}
 static bool reduce;
 static void Press(FrameworkElement b,Action click,double down=.94,double hover=1.025){
 b.Cursor=Cursors.Hand;
 var scale=new ScaleTransform(1,1);b.RenderTransformOrigin=new Point(.5,.5);b.RenderTransform=scale;
 Action<double,int> go=(dest,ms)=>{Ease(scale,ScaleTransform.ScaleXProperty,dest,ms);Ease(scale,ScaleTransform.ScaleYProperty,dest,ms);};
 b.MouseEnter+=(s,e)=>go(b.IsMouseCaptured?down:hover,170);
 b.MouseLeave+=(s,e)=>go(1,210);
 b.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;b.CaptureMouse();go(down,90);};
 b.LostMouseCapture+=(s,e)=>go(b.IsMouseOver?hover:1,200);
 b.MouseLeftButtonUp+=(s,e)=>{e.Handled=true;if(!b.IsMouseCaptured)return;var pt=e.GetPosition(b);bool ok=pt.X>=0&&pt.Y>=0&&pt.X<b.ActualWidth&&pt.Y<b.ActualHeight;b.ReleaseMouseCapture();go(ok?hover:1,240);if(ok)click();};
 }
 ScrollViewer prefs;bool settingsOpen;
 void Preferences(){
 var list=new StackPanel{Margin=new Thickness(2,5,2,6)};
 var title=G(35);list.Children.Add(title);Put(title,T("用量监控设置",14,white,true),0);
 var close=Btn("M3 9 L7 13 15 5","完成",()=>ToggleSettings(false));Put(title,close,0,true);
 list.Children.Add(WeeklyOption());
        ThemePicker(list);
        MotionOptions(list);
 list.Children.Add(Option("任务栏常驻用量",stripMode,b=>SetSurface(b)));
 if(stripMode)list.Children.Add(PositionOption());
 list.Children.Add(StartupOption());
 list.Children.Add(Option(stripMode?"点 × 收起面板":"点 × 收至系统托盘",toTray,b=>{toTray=b;CloseHint();}));
 if(!stripMode)list.Children.Add(Option("显示普通任务栏图标",onTaskbar,b=>{onTaskbar=b;ShowInTaskbar=b;}));
 var note=T(stripMode?"关闭「任务栏常驻用量」可切回桌面悬浮窗。":"右键托盘图标也可以切换显示方式。",11.5,dim);note.Margin=new Thickness(3,7,0,0);list.Children.Add(note);
 prefs.Content=list;
 }
    void ToggleSettings(bool show)
    {
        if (sliding || settingsOpen == show) return;
        SwapPage(() =>
        {
            settingsOpen = show;
            Fit();
            scroll.Visibility = show ? Visibility.Collapsed : Visibility.Visible;
            prefs.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            UpdateRankingBar();
            if (show) Preferences();
        }, 0, show ? 22 : -18);
        CheckLeave();
    }
    void BindFrost(Border card,Border selected)
    {
        if(frost==null)frost=new Frost(this,host,()=>sliding||stripCrop!=null,tuning);
        frost.Bind(glass,expanded,compact);
        if(glass){Frost.Tile(card);Frost.Selector(selected);}
    }
    void Choose(int n)
    {
        if (n<0?glass:!glass&&n==theme) return;
        var previous = CaptureLayer(expanded);
        double offset = prefs.VerticalOffset;
        ClearTransition();
        glass=n<0;
        if(!glass)theme=n;
        Save();
        bool enabled = motion;
        motion = false;
        host.Children.Clear();
        lines.Clear();
        selector = new TranslateTransform();
        knob = new TranslateTransform();
        settingsOpen = false;
        Construct();
        Settle();
        ToggleSettings(true);
        prefs.ScrollToVerticalOffset(offset);
        motion = enabled;
        TintTransition(previous);
    }

 public static Brush B(string color){color=Paint(color);if(glass){var ink=Frost.Ink(color);if(ink!=null)return ink;}var b=(SolidColorBrush)new BrushConverter().ConvertFrom(color);b.Freeze();return b;}
 public static Brush Grad(string a,string b){return new LinearGradientBrush(Frost.Decoration((SolidColorBrush)B(a)),Frost.Decoration((SolidColorBrush)B(b)),16);}
 static TextBlock T(string value,double size,string color,bool bold=false){
 return new TextBlock{Text=value,FontSize=size,FontWeight=bold?FontWeights.SemiBold:FontWeights.Normal,Foreground=B(color),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};}
 static Border Box(string color,double radius){return new Border{CornerRadius=new CornerRadius(Frost.Round(radius)),Background=B(color)};}
 static Grid G(double h){return new Grid{Height=h};}
 static void Put(Panel g,FrameworkElement u,double x,bool right=false,double y=0){
 u.HorizontalAlignment=right?HorizontalAlignment.Right:HorizontalAlignment.Left;
 u.Margin=new Thickness(right?0:x,Math.Max(0,y),right?x:0,Math.Max(0,-y));g.Children.Add(u);}
 static Canvas Sign(string path,string color,double w=18){
 var c=new Canvas{Width=w,Height=18};c.Children.Add(new System.Windows.Shapes.Path{Data=Geometry.Parse(path),Stroke=B(color),StrokeThickness=1.7,StrokeLineJoin=PenLineJoin.Round,StrokeStartLineCap=PenLineCap.Round,StrokeEndLineCap=PenLineCap.Round});return c;}
 static bool motion=true;
 static void Ease(Animatable u,DependencyProperty dp,double to,int ms){
 double from=(double)u.GetValue(dp);u.BeginAnimation(dp,null);u.SetValue(dp,to);
 if(motion&&Math.Abs(to-from)>.00001)u.BeginAnimation(dp,Travel(from, to, ms, spring));}
 static void Ease(UIElement u,DependencyProperty dp,double to,int ms){
 double from=(double)u.GetValue(dp);u.BeginAnimation(dp,null);u.SetValue(dp,to);
 if(motion&&Math.Abs(to-from)>.00001)u.BeginAnimation(dp,Travel(from, to, ms, spring));}
    static void Pop(TextBlock t, string value)
    {
        if (t.Text == value) return;
        var owner=Window.GetWindow(t) as Meter;
        bool animate=motion && t.IsVisible && t.Text.Length!=0 && owner!=null && owner.stripCrop==null;
        t.Text = value;
        if (!animate) return;
        var move = new TranslateTransform();
        t.RenderTransform = move;
        move.BeginAnimation(TranslateTransform.YProperty, Travel(3.5, 0, 260, spring));
        t.BeginAnimation(OpacityProperty, Travel(.52, 1, 165, smooth));
    }

 static void Hover(Border box,string color){
 var tint=((SolidColorBrush)B(color)).Color;var zero=Color.FromArgb(0,tint.R,tint.G,tint.B);var brush=new SolidColorBrush(zero);box.Background=brush;
 Action<bool> set=on=>{var dest=on?tint:zero;
 if(!motion)brush.Color=dest;else brush.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(dest,TimeSpan.FromMilliseconds(on?110:210)));};
 box.MouseEnter+=(o,e)=>set(true);box.MouseLeave+=(o,e)=>set(false);}
 static Border Btn(string icon,string hint,Action action){
 var b=Box("Transparent",8);b.Width=28;b.Height=28;b.ToolTip=hint;b.Cursor=Cursors.Hand;b.Child=Sign(icon,dim);Hover(b,"#344654");
 Press(b,action,.88,1.055);return b;}
 static string N(long n){
 if(n<0)return "—";
 if(n<10000)return n.ToString(CultureInfo.InvariantCulture);
 if(n<100000000){
 decimal wan=Math.Round(n/10000m,2,MidpointRounding.AwayFromZero);
 return wan>=10000m?"约1亿":wan.ToString("0.##",CultureInfo.InvariantCulture)+"万";
 }
 return (n/100000000m).ToString("0.##",CultureInfo.InvariantCulture)+"亿";
 }
 static string Exact(long n){return n<0?"暂无数据":n.ToString("N0");}
 static string file=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"position.txt");
 List<Row> rows=new List<Row>(); Limits quota;
 bool mini,today=true,busy,fetching,failed,auto=true,sliding,dragging,manualFold,testing;string error="";DateTime last,request;
 DispatcherTimer tick=new DispatcherTimer(),fold=new DispatcherTimer(),open=new DispatcherTimer();
 Grid host=new Grid(),big,small,meterFace,numberLayer;Border expanded,compact,dayTab,allTab,autoButton,pin,refresh;StackPanel listing;
 TextBlock stamp,percent,reset,label,totals,caption,side,miniInfo,miniPct,dayText,pinText,allText,modeLabel,tokenTag;
 bool pinnedOnly;
 Gauge dial,smallDial;Ellipse ripple;ScrollViewer scroll;TranslateTransform selector=new TranslateTransform(),knob=new TranslateTransform();
 Border switchBack;double H=630,anchorX,anchorY;bool initial=true;
 FilterViews<Line> viewLists;
 Dictionary<string,Line> lines=new Dictionary<string,Line>();
 class Line{public Border box,fill;public TextBlock rank,name,val;public Row r;public double length=0;public long max;public string order;public double rankWidth;}
 enum TokenOrder { Default, Most, Least }
 TokenOrder tokenOrder;
 Grid rankingBar;
 const string pinPath="M6 2H13 M7 2V7L4 11H15L12 7V2 M9.5 11V16";
 void Construct(){
 Content=host;
 expanded=Box("#0E151F",19);expanded.Background=Grad("#111D29","#10141F");expanded.BorderThickness=new Thickness(1);expanded.BorderBrush=B("#394954");host.Children.Add(expanded);
 var stack=new StackPanel{Margin=new Thickness(15,0,15,0)};expanded.Child=stack;
 big=G(49);stack.Children.Add(big);Drag(big);
 Put(big,Sign("M1 10 L6 10 10 2 15 16 19 7 22 10 25 10",glass?white:mint,26),2);
 Put(big,T("Codex",16,white,true),36);
 autoButton=Btn("M0 0","",()=>{auto=!auto;UpdateSwitch();Save();CheckLeave();});
 autoButton.Width=96;var modeGrid=G(26);autoButton.Child=modeGrid;modeLabel=T("自动收起",12,dim);Put(modeGrid,modeLabel,5);
 switchBack=Box("#485868",8);switchBack.Height=15;switchBack.Width=27;
 var nub=Box("#FFFFFF",7);nub.Height=nub.Width=11;nub.HorizontalAlignment=HorizontalAlignment.Left;nub.RenderTransform=knob;switchBack.Child=nub;Put(modeGrid,switchBack,5,true);
 Put(big,autoButton,99,true);Put(big,Btn("M2 5H5M9 5H16M2 13H9M13 13H16M5 5A2 2 0 1 0 9 5A2 2 0 1 0 5 5M9 13A2 2 0 1 0 13 13A2 2 0 1 0 9 13","用量监控设置",()=>ToggleSettings(!settingsOpen)),198,true);
 pin=Btn(pinPath,"",()=>{Topmost=!Topmost;UpdateSwitch();Save();});Put(big,pin,62,true);
 Put(big,Btn("M3 12L9 6 15 12","立即收起",()=>{manualFold=true;Slide(true);}),31,true);
 closeButton=Btn("M4 4L14 14M4 14L14 4","",()=>{if(toTray&&tray!=null)HideMeter();else Close();});CloseHint();Put(big,closeButton,0,true);
 var card=G(110);stack.Children.Add(card);
 var deck=Box("#172836",15);deck.Background=Grad("#19343C","#1B263D");deck.BorderBrush=B("#374957");deck.BorderThickness=new Thickness(1);card.Children.Add(deck);
 var face=G(108);face.Margin=new Thickness(1);face.Background=Brushes.Transparent;card.Children.Add(face);face.Cursor=Cursors.Hand;face.ToolTip="点击查看 Codex 账号额度和重置时间";
 Press(face,()=>{try{Process.Start(new ProcessStartInfo("https://chatgpt.com/codex/settings/usage"){UseShellExecute=true});}catch{}},.979,1.008);
 meterFace=G(88);meterFace.Width=88;meterFace.VerticalAlignment=VerticalAlignment.Center;Put(face,meterFace,12);
 dial=new Gauge{Width=88,Height=88,VerticalAlignment=VerticalAlignment.Center};meterFace.Children.Add(dial);
 numberLayer=G(88);meterFace.Children.Add(numberLayer);
 percent=T("—",20,white,true);percent.Width=74;percent.TextAlignment=TextAlignment.Center;numberLayer.Children.Add(percent);
 var details=G(108);face.Children.Add(details);
 label=T("周额度剩余",15,white,true);Put(details,label,116,false,-51);
 reset=T("",12.5,dim);Put(details,reset,116,false,0);
 side=T("",11.5,mint);Put(details,side,116,false,48);
 var arrow=Sign("M4 14L14 4M5 4H14V13",dim);Put(details,arrow,13,true,-56);
 var arrowT=new TranslateTransform();arrow.RenderTransform=arrowT;
 face.MouseEnter+=(s,e)=>Ease(arrowT,TranslateTransform.XProperty,3,170);face.MouseLeave+=(s,e)=>Ease(arrowT,TranslateTransform.XProperty,0,180);
 var lower=new StackPanel();stack.Children.Add(lower);
 reveal=new UIElement[]{big,deck,details,lower};
 var top=G(63);lower.Children.Add(top);
 caption=T("",11.5,dim);Put(top,caption,3,false,-27);
 var tally=new StackPanel{Orientation=Orientation.Horizontal,VerticalAlignment=VerticalAlignment.Center};
 totals=T("",21,white,true);tokenTag=T("Tokens",12,dim);tokenTag.Margin=new Thickness(8,5,0,0);
 tally.Children.Add(totals);tally.Children.Add(tokenTag);Put(top,tally,2,false,17);
 var tabs=Box(glass?"#253241":"#090F19",10);tabs.Height=33;tabs.Width=164;Put(top,tabs,0,true);
 var pane=G(33);tabs.Child=pane;var active=Box("#2B4351",8);active.Height=27;active.Width=52;active.RenderTransform=selector;Put(pane,active,3);
 dayText=T("今日",12.5,mint,true);pinText=T("置顶",12.5,white,true);allText=T("累计",12.5,white,true);
 primaryTabs = new TabMotion(selector,53,new[]{dayText,pinText,allText},B(glass?white:mint),B(dim),()=>motion);
        dayTab=Tab(dayText,0,"当前置顶会话今天的用量");allTab=Tab(allText,2,"当前置顶和曾经置顶的用量，同一会话只计一次");
 Put(pane,dayTab,3);Put(pane,Tab(pinText,1,"只看当前置顶会话的累计用量"),56);Put(pane,allTab,109);
 scroll=new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto};
 viewLists=new FilterViews<Line>(scroll);viewLists.Show(Mode,out listing,out lines);lower.Children.Add(scroll);prefs=new ScrollViewer{HorizontalScrollBarVisibility=ScrollBarVisibility.Disabled,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Visibility=Visibility.Collapsed};lower.Children.Add(prefs);
        SetupPages(lower, scroll, prefs);
        // Keep the controls at the top while scrolling through a long history.
        rankingBar=G(38);
        Put(rankingBar,T("Token 排行",12.5,white),3);
        Put(rankingBar,RankRail.Create("Token 排行",new[]{"默认","最多","最少"},(int)tokenOrder,190,30,
            B("#253241"),B(mint),B(white),()=>motion,()=>true,i=>PickOrder((TokenOrder)i)),4,true);
        pageContent.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        pageContent.RowDefinitions.Add(new RowDefinition());
        Grid.SetRow(scroll, 1);
        Grid.SetRow(prefs, 1);
        pageContent.Children.Add(rankingBar);
 var foot=G(41);lower.Children.Add(foot);var divider=Box("#283441",0);divider.Height=1;divider.VerticalAlignment=VerticalAlignment.Top;foot.Children.Add(divider);
 stamp=T("",11.5,dim);Put(foot,stamp,3);
 refresh=Btn("M15 8 A6 6 0 1 0 14 13 M15 3V8H10","刷新项目和账号额度",()=>Refresh(true));Put(foot,refresh,0,true);
 compact=Box("#101D28",26);compact.BorderThickness=new Thickness(1);compact.BorderBrush=B("#466072");compact.Background=Grad("#16313A","#121A2C");compact.Height=CH;compact.Width=CW;compact.HorizontalAlignment=HorizontalAlignment.Left;compact.VerticalAlignment=VerticalAlignment.Top;host.Children.Add(compact);
 small=G(50);compact.Child=small;
 moveTint=HintTint();openTint=HintTint();
 moveZone=new Grid{Width=103,HorizontalAlignment=HorizontalAlignment.Left,Background=Brushes.Transparent,Cursor=Cursors.SizeAll};
 expandZone=new Grid{Margin=new Thickness(103,0,0,0),Background=Brushes.Transparent,Cursor=Cursors.Hand};
 moveZone.Children.Add(moveTint);expandZone.Children.Add(openTint);
 ripple=new Ellipse{Width=31,Height=31,Stroke=B(mint),StrokeThickness=1.4,Opacity=0,RenderTransformOrigin=new Point(.5,.5)};Put(small,ripple,10.5);
 smallDial=new Gauge{Width=32,Height=32,VerticalAlignment=VerticalAlignment.Center};Put(small,smallDial,10);
 pulseMark=Sign("M2 10H5L8 4 11 14 14 9H16",mint);Put(small,pulseMark,17);
 moveMark=Sign("M9 1V17M1 9H17 M6 4L9 1 12 4 M6 14L9 17 12 14 M4 6L1 9 4 12 M14 6L17 9 14 12",mint);
 moveMark.Opacity=0;moveMark.RenderTransformOrigin=new Point(.5,.5);moveMark.RenderTransform=gripSize=new ScaleTransform(.68,.68);Put(small,moveMark,17);
 miniPct=T("—",16,white,true);Put(small,miniPct,50);
 var sep=Box("#3A5260",1);sep.Height=18;sep.Width=1;Put(small,sep,102);
 miniInfo=T("",12,white,true);Put(small,miniInfo,114);
 var chevron=Sign("M3.5 6L9 11.5 14.5 6",mint);chevron.RenderTransformOrigin=new Point(.5,.5);
 var arrowMotion=new TransformGroup();arrowMotion.Children.Add(direction=new ScaleTransform());arrowMotion.Children.Add(arrowShift=new TranslateTransform());
 chevron.RenderTransform=arrowMotion;Put(small,chevron,10,true);
 small.Children.Add(moveZone);small.Children.Add(expandZone);
 moveZone.MouseEnter+=(s,e)=>{open.Stop();manualFold=false;HintMove(true);};
 moveZone.MouseLeave+=(s,e)=>HintMove(false);
 moveZone.MouseLeftButtonDown+=(s,e)=>{e.Handled=true;if(!sliding)MoveWindow(moveZone);};
 expandZone.MouseEnter+=(s,e)=>{HintOpen(true);CheckLeave();};
 expandZone.MouseLeave+=(s,e)=>{open.Stop();HintOpen(false);if(!sliding)manualFold=false;};
 Press(expandZone,()=>{if(mini&&!sliding&&!dragging){manualFold=false;Slide(false);}},1,1);
 UpdateSwitch();RenderRows();ShowLimit();
 BindFrost(deck,active);
 }
 Grid moveZone,expandZone;Border moveTint,openTint;Canvas pulseMark,moveMark;
 ScaleTransform gripSize,direction;TranslateTransform arrowShift;
 static Border HintTint(){
 return new Border{Background=B(mint),Opacity=0,CornerRadius=new CornerRadius(21),Margin=new Thickness(4),IsHitTestVisible=false};
 }
 void HintMove(bool on){
 Ease(moveTint,OpacityProperty,on?(dragging?.18:.11):0,150);
 Ease(pulseMark,OpacityProperty,on?0:1,100);
 Ease(moveMark,OpacityProperty,on?1:0,125);
 double size=on?(dragging?.83:1):.68;
 Ease(gripSize,ScaleTransform.ScaleXProperty,size,170);Ease(gripSize,ScaleTransform.ScaleYProperty,size,170);
 }
 void HintOpen(bool on){
 Ease(openTint,OpacityProperty,on?.12:0,140);
 Ease(arrowShift,TranslateTransform.YProperty,on?direction.ScaleY*2.8:0,180);
 }
 void MoveWindow(Grid g){
 dragging=true;open.Stop();fold.Stop();
 if(mini)HintMove(true);
 var cursor=g.Cursor;
 try{g.Cursor=Cursors.SizeAll;DragMove();}catch(InvalidOperationException){}finally{g.Cursor=cursor;dragging=false;}
 if(mini){Place(VisibleX,VisibleY);Fit();frost.Refresh();HintMove(moveZone.IsMouseOver);manualFold=expandZone.IsMouseOver;}
 else{anchorSet=false;Keep();}
 Save();CheckLeave();
 }
 void Drag(Grid g){
 g.Background=Brushes.Transparent;g.Cursor=Cursors.Arrow;
 g.MouseLeftButtonDown+=(s,e)=>{if(sliding)return;
 if(e.ClickCount>1){manualFold=!mini;Slide(!mini);return;}
 MoveWindow(g);};
 }
 void UpdateSwitch(){
 pin.Child=Sign(pinPath,Topmost?mint:dim);pin.ToolTip=Topmost?"取消窗口置顶":"窗口置顶";
 autoButton.ToolTip=auto?"移开鼠标后自动收起，点其他窗口、任务栏或桌面空白处即可收起":"移开鼠标保持展开，点其他窗口、任务栏或桌面空白处即可收起";
 if(glass)switchBack.Background=Frost.Toggle(auto);else Tint(switchBack, auto ? "#2DAC91" : "#4B5A6B");modeLabel.Foreground=B(auto?white:dim);Ease(knob,TranslateTransform.XProperty,auto ? 14 : 2, 230);
 }
 Border Tab(TextBlock text,int mode,string hint){
 var b=Box("Transparent",8);b.Width=52;b.Height=27;b.Cursor=Cursors.Hand;text.HorizontalAlignment=HorizontalAlignment.Center;b.Child=text;
 b.ToolTip=hint;primaryTabs.Feedback(b,mode);Press(b,()=>PickView(mode),.99,1);return b;
 }
    void PickView(int mode)
    {
        if (sliding || (Mode == mode && !settingsOpen)) return;
        double slide = settingsOpen ? 0 : Math.Sign(mode - Mode) * 24;
        SwapPage(() =>
        {
            if (settingsOpen)
            {
                settingsOpen = false;
                prefs.Visibility = Visibility.Collapsed;
                scroll.Visibility = Visibility.Visible;
                Fit();
            }
            today = mode == 0;
            pinnedOnly = mode == 1;
            scroll.ScrollToTop();
            RenderRows();
        }, slide, slide == 0 ? -18 : 0);
        Save();
        CheckLeave();
    }
 int Mode{get{return today?0:pinnedOnly?1:2;}}
 IEnumerable<Row> Scope(){return rows.Where(r=>Mode==2||!r.History);}
    void UpdateRankingBar()
    {
        rankingBar.Visibility = Mode == 2 && !settingsOpen ? Visibility.Visible : Visibility.Collapsed;
    }
    void PickOrder(TokenOrder order)
    {
        if (tokenOrder == order) return;
        tokenOrder = order;
        scroll.ScrollToTop();
        RenderRows();
        // Sorting never displaces the controls that initiated it.
        TabMotion.Enter(scroll,0,1,motion && IsVisible && !mini && !sliding);
    }
    List<Row> VisibleRows()
    {
        var view = Scope().Where(r => r.Total >= 0);
        // Sort the full, unrounded counters. LINQ keeps the original pin order on ties.
        if (Mode == 2 && tokenOrder == TokenOrder.Most) return view.OrderByDescending(r => r.Total).ToList();
        if (Mode == 2 && tokenOrder == TokenOrder.Least) return view.OrderBy(r => r.Total).ToList();
        return view.ToList();
    }
 long SumTokens(){return Scope().Sum(r=>Math.Max(0L,Count(r)));}
 long Count(Row r){return today?r.Today:r.Total;}
 void RenderRows(List<Row> view=null){
 viewLists.Show(Mode,out listing,out lines);
 UpdateRankingBar();
 if(view==null)view=VisibleRows();
 int active=view.Count(r=>!r.History),past=view.Count-active;
 long sum=SumTokens();caption.Text=Mode==2?"置顶 "+active+"  ·  历史 "+past:(today?"今日置顶  ·  ":"当前置顶  ·  ")+active;
 totals.Text=N(sum);totals.ToolTip=Exact(sum)+" tokens（含缓存输入）"+
 (Mode==2?"\n当前置顶  "+Exact(view.Where(r=>!r.History).Sum(r=>r.Total))+"\n历史置顶  "+Exact(view.Where(r=>r.History).Sum(r=>r.Total))+"\n取消置顶时保留最后读数，重新置顶不重复计入。":"")+
 (Scope().Any(r=>Count(r)<0)?"\n有会话缺少用量记录，未计入合计。":"");
 primaryTabs.Select(Mode);
 long max=Math.Max(1,view.Count==0?1:view.Max(r=>Count(r)));
 bool rebuild=listing.Children.Count!=view.Count||view.Count==0||view.Where((r,i)=>!lines.ContainsKey(r.Id)||listing.Children[i]!=lines[r.Id].box).Any();
 if(rebuild){
     listing.Children.Clear();
     // Preserve the active row controls when only the order changed.
     var ids=new HashSet<string>(view.Select(r=>r.Id));
     foreach(var id in lines.Keys.Where(id=>!ids.Contains(id)).ToArray()) lines.Remove(id);
 }
 int rank=0;
 bool ranked=Mode==2&&tokenOrder!=TokenOrder.Default;
 double rankWidth=ranked?Math.Max(16,7*view.Count.ToString(CultureInfo.InvariantCulture).Length):0;
 foreach(var r in view){
 Line entry;
 if(!lines.TryGetValue(r.Id,out entry)){
 entry=new Line();var g=G(32);entry.box=Box("Transparent",7);entry.box.Child=g;Hover(entry.box,"#233546");lines.Add(r.Id,entry);
 entry.rank=T("",11.5,mint,true);entry.rank.TextAlignment=TextAlignment.Right;Put(g,entry.rank,3);
 entry.name=T("",13,white);Put(g,entry.name,5);
 var nudge=new TranslateTransform();entry.name.RenderTransform=nudge;
 var line=Box("#253241",3);line.Height=glass?6:5;line.Width=64;Put(g,line,173);var stretch=new ScaleTransform(1,1);line.RenderTransformOrigin=new Point(.5,.5);line.RenderTransform=stretch;
 entry.box.MouseEnter+=(o,e)=>{Ease(stretch,ScaleTransform.ScaleYProperty,1.6,160);stamp.Text=entry.r.History?"历史置顶    "+Exact(entry.r.Total)+" tokens":"今日 "+Exact(entry.r.Today)+"    累计 "+Exact(entry.r.Total);};
 entry.box.MouseLeave+=(o,e)=>{Ease(stretch,ScaleTransform.ScaleYProperty,1,200);Status();};
 Press(entry.box,()=>{var tip=new ToolTip{Content=entry.box.ToolTip,PlacementTarget=entry.box,Placement=System.Windows.Controls.Primitives.PlacementMode.Bottom,StaysOpen=true,Background=B(glass?"#10141F":"#1B263D"),Foreground=B(white),BorderBrush=B("#394954"),Padding=new Thickness(12,8,12,8)};tip.IsOpen=true;var timeout=new DispatcherTimer{Interval=TimeSpan.FromSeconds(3)};timeout.Tick+=(a,b)=>{timeout.Stop();tip.IsOpen=false;};timeout.Start();},.982,1);
 entry.box.MouseEnter+=(o,e)=>Ease(nudge,TranslateTransform.XProperty,3,180);
 entry.box.MouseLeave+=(o,e)=>Ease(nudge,TranslateTransform.XProperty,0,180);
 
 entry.fill=Box(mint,3);entry.fill.Background=Grad("#66ADD8","#70E5C1");line.Child=entry.fill;entry.fill.Width=0;entry.fill.HorizontalAlignment=HorizontalAlignment.Left;
 entry.val=T("",13,white,true);Put(g,entry.val,5,true);
 ToolTipService.SetInitialShowDelay(entry.box,650);ToolTipService.SetShowDuration(entry.box,45000);
 }
 if(rebuild)listing.Children.Add(entry.box);
 string order=ranked?(++rank).ToString(CultureInfo.InvariantCulture):"";
 // Rows are immutable snapshots after Data.Read. Returning to the same
 // view need not invalidate text measurement for every off-screen item.
 if(ReferenceEquals(entry.r,r) && entry.max==max && entry.order==order && entry.rankWidth==rankWidth)continue;
 entry.order=order;entry.max=max;entry.rankWidth=rankWidth;
 entry.rank.Width=rankWidth;
 entry.rank.Text=order;
 double nameLeft=ranked?rankWidth+11:5;
 entry.name.Margin=new Thickness(nameLeft,0,0,0);
 entry.name.Width=168-nameLeft;
 entry.name.Text=(r.History?"历史 · ":"")+r.Name;entry.name.Foreground=B(r.History?dim:white);long count=Count(r);
 entry.length=count<=0?0:Math.Max(2,64.0*count/max);
 TabMotion.Fill(entry.fill,64,entry.length/64,motion);
 bool grew=entry.r!=null&&entry.r.Total>=0&&entry.r.Total<r.Total;
 entry.r=r;entry.val.Text=N(count);
 var ink=new SolidColorBrush(((SolidColorBrush)B(count>0?white:dim)).Color);entry.val.Foreground=glass?B(count>0?white:dim):ink;
 if(grew&&motion&&!glass)ink.BeginAnimation(SolidColorBrush.ColorProperty,new ColorAnimation(((SolidColorBrush)B(mint)).Color,ink.Color,TimeSpan.FromMilliseconds(1400)));
 entry.box.ToolTip=r.Name+(r.History?"\n历史置顶 · 保留用量  "+Exact(r.Total):"\n今日  "+Exact(r.Today)+"     累计  "+Exact(r.Total))+(r.Snapshot?"\n正在使用上次记录":"")+"\n累计输入  "+Exact(r.Input)+"\n其中缓存  "+Exact(r.Cache)+"\n累计输出  "+Exact(r.Output);
 }
 if(view.Count==0)listing.Children.Add(T(last==DateTime.MinValue?"正在读取本地记录…":"暂无可用记录",12,dim));
 Status();ShowLimit();
 }
 void Status(){
 var unknown=Scope().Where(r=>Count(r)<0).ToList();
 string prefix=unknown.Count>0?unknown.Count+" 条未计入  ·  ":Scope().Any(r=>r.Snapshot)?"含上次记录  ·  ":"";
 stamp.ToolTip=unknown.Count==0?null:"缺少可核实用量的会话\n"+String.Join("\n",unknown.Select(r=>r.Id));
 stamp.Text=error!=""?error:last==DateTime.MinValue?"正在读取本机记录":prefix+"本机 "+last.ToString("HH:mm:ss")+"   ·   每 5 秒更新";stamp.Foreground=B(error==""?dim:warm);}
 bool HasLimit{get{return quota!=null&&quota.End>DateTime.Now&&quota.Left>=0&&quota.Left<=100;}}
 bool IsWeekly{get{return quota!=null&&quota.Label=="周额度剩余";}}
 string LimitText(bool low){
 string value=quota.Left.ToString("0.#");
 // Prevent rounding a low reading (e.g. 19.99) up to a red "20%".
 return (low&&value==weeklyThreshold.ToString()?"<":"")+value+"%";
 }
 void ShowLimit(){
 bool valid=HasLimit;
 bool low=valid&&IsWeekly&&quota.Left<weeklyThreshold;
 string val=valid?LimitText(low):"—";
 bool stale=failed||valid&&(DateTime.Now-quota.At).TotalMinutes>2;
 bool caution=stale||valid&&!IsWeekly&&quota.Left<15;
 Brush red=low?B(((SolidColorBrush)B("#111D29")).Color.R>128?"#BE1231":"#FF8686"):null;
 string info=(today?"今日 ":pinnedOnly?"置顶 ":"累计 ")+(last==DateTime.MinValue?"—":N(SumTokens()));
 Pop(miniInfo,error==""?info:"本地数据异常");Pop(miniPct,stale&&valid?"~"+val:val);miniPct.Foreground=red??B(caution?warm:white);
 label.Text=valid?quota.Label:"账号额度剩余";Pop(percent,val);percent.Foreground=red??B(white);
 percent.ToolTip=miniPct.ToolTip=low?"周剩余额度低于 "+weeklyThreshold+"%":null;
 ripple.Stroke=red??B(mint);
 ((System.Windows.Shapes.Path)pulseMark.Children[0]).Stroke=red??B(mint);
 foreach(var gauge in new[]{dial,smallDial}){
 gauge.LowInk=red;gauge.Caution=caution;gauge.InvalidateVisual();
 double to=valid?quota.Left/100:0;if(Math.Abs((double)gauge.GetAnimationBaseValue(Gauge.RatioProperty)-to)>.0001)Ease(gauge,Gauge.RatioProperty,to,670);}
 reset.Text=valid?quota.Reset:failed?"暂时无法读取额度":"正在查询账号额度…";
 side.Text=valid?(stale?"上次 ":"")+quota.At.ToString("HH:mm")+(stale?" 更新 · 重试中":" 更新")+(quota.Extra!=""?"  ·  "+quota.Extra:""):failed?"稍后自动重试":"";
 side.Width=207;side.Foreground=B(stale?warm:mint);
 PaintTile();
 }
 bool ready;
 double VisibleX{get{return Left+(mini&&ready?anchorX:0);}}
 double VisibleY{get{return Top+(mini&&ready?anchorY:0);}}
 void Save(){
 if((!IsLoaded&&!stripReady)||testing||sliding||smoke)return;
 try{File.WriteAllLines(file,tuning.Save(new[]{(stripMode?savedX:VisibleX).ToString(),(stripMode?savedY:VisibleY).ToString(),(stripMode||mini).ToString(),today.ToString(),Topmost.ToString(),auto.ToString(),theme.ToString(),reduce.ToString(),waitIndex.ToString(),toTray.ToString(),onTaskbar.ToString(),pinnedOnly.ToString(),stripMode.ToString(),byStart.ToString(),weeklyThreshold.ToString()},glass));}catch{}
 }
 static double Bound(double n,double lo,double hi){return Math.Max(lo,Math.Min(hi,n));}
 void Keep(){var a=SystemParameters.WorkArea;Left=Bound(Left,a.Left,a.Right-W);Top=Bound(Top,a.Top,a.Bottom-H);}
 // The transparent host stays stationary. Only the painted geometry participates in hit testing.
 void Place(double x,double y){
 var a=SystemParameters.WorkArea;
 x=Bound(x,a.Left,a.Right-CW);y=Bound(y,a.Top,a.Bottom-CH);
 Left=Bound(x-(x+CW/2>a.Left+a.Width/2?W-CW:0),a.Left,a.Right-W);
 Top=Bound(y-(y+CH/2>a.Top+a.Height/2?H-CH:0),a.Top,a.Bottom-H);
 anchorX=Bound(x-Left,0,W-CW);anchorY=Bound(y-Top,0,H-CH);
 anchorSet=true;
 }
 void Fit(){
 if(sliding)return;
 double x=VisibleX,y=VisibleY;
        double newH = DisplayHeight(270 + Math.Max(9, Math.Min(16, rows.Count(r => r.Total >= 0))) * 32, 800);
 bool resize=!ready||newH!=H;
 H=newH;pageViewport.Height=Math.Max(32,H-265);
 if(resize){Width=W;Height=H;if(mini)Place(x,y);else if(UseStrip)PositionPanel();else Keep();}
 ready=true;
 anchorX=Bound(anchorX,0,W-CW);anchorY=Bound(anchorY,0,H-CH);
 direction.ScaleY=anchorY>(H-CH)/2?-1:1;
 compact.Margin=new Thickness(anchorX,anchorY,0,0);if(mini&&!sliding)host.Clip=new RectangleGeometry(new Rect(anchorX,anchorY,CW,CH),26,26);
 }
 void Settle(){
 sliding=false;host.Clip=null;expanded.Opacity=mini?0:1;compact.Opacity=mini?1:0;
 compact.Visibility=mini?Visibility.Visible:Visibility.Collapsed;expanded.Visibility=mini?Visibility.Collapsed:Visibility.Visible;
 Fit();frost.Refresh();Save();CheckLeave();WatchDesktop();
 }
 DispatcherTimer finish=new DispatcherTimer();
 bool anchorSet;
 Canvas overlay;UIElement[] reveal;ScaleTransform gaugeZoom;TranslateTransform gaugePos,panelPos;
 static string measure;
 List<double> times=new List<double>();
 double progress,velocity;Stopwatch clock=new Stopwatch();double stampMs;
 RectangleGeometry crop;Grid shell;
 Brush fullBg,miniBg,fullEdge,miniEdge;LinearGradientBrush coat;
 static double Fade(double x,double a,double b){x=Bound((x-a)/(b-a),0,1);return x*x*(3-2*x);}
 static Color Mix(Color a,Color b,double v){return Color.FromArgb((byte)(a.A+(b.A-a.A)*v),(byte)(a.R+(b.R-a.R)*v),(byte)(a.G+(b.G-a.G)*v),(byte)(a.B+(b.B-a.B)*v));}
 void Stage(){
 frost.Follow();
 // One solid silhouette for the whole transition, without cross-fading two rounded edges.
 fullBg=expanded.Background;miniBg=compact.Background;fullEdge=expanded.BorderBrush;miniEdge=compact.BorderBrush;
 compact.Background=expanded.Background=compact.BorderBrush=expanded.BorderBrush=null;
 coat=((LinearGradientBrush)miniBg).Clone();
 shell=new Grid{Background=coat,Cursor=Cursors.Arrow};host.Children.Insert(0,shell);
 crop=new RectangleGeometry();host.Clip=crop;
 overlay=new Canvas{IsHitTestVisible=false};host.Children.Add(overlay);
 var edge=new System.Windows.Shapes.Path{Data=crop,Stroke=fullEdge,StrokeThickness=2};overlay.Children.Add(edge);
 // Keep the real dial in the card. The card and all rows share the moving clip origin.
 expanded.BeginAnimation(OpacityProperty,null);expanded.Opacity=1;
 expanded.RenderTransform=panelPos=new TranslateTransform();
 var tr=new TransformGroup();tr.Children.Add(gaugeZoom=new ScaleTransform(1,1,44,44));tr.Children.Add(gaugePos=new TranslateTransform());
 meterFace.RenderTransform=tr;smallDial.Visibility=Visibility.Hidden;
 ripple.BeginAnimation(OpacityProperty,null);ripple.Opacity=0;
 compact.Margin=new Thickness(anchorX,anchorY,0,0);if(mini&&!sliding)host.Clip=new RectangleGeometry(new Rect(anchorX,anchorY,CW,CH),26,26);
 expanded.Visibility=compact.Visibility=Visibility.Visible;
 expanded.IsHitTestVisible=compact.IsHitTestVisible=false;
 ToolTipService.SetIsEnabled(expanded,false);
 }
 void PaintFrame(){
 double p=Bound(progress,0,1);
 double wide=Fade(p,.10,.58),growth=p*Fade(p,.09,.45),x=anchorX*(1-wide),y=anchorY*(1-growth);
 double width=CW+(W-CW)*wide,h=CH+(H-CH)*growth,r=Frost.Radius+(26-Frost.Radius)*(1-Fade(p,0,.27));
 crop.Rect=new Rect(x,y,width,h);crop.RadiusX=crop.RadiusY=r;
 for(int i=0;i<2;i++)coat.GradientStops[i].Color=Mix(((LinearGradientBrush)miniBg).GradientStops[i].Color,((LinearGradientBrush)fullBg).GradientStops[i].Color,p);
 panelPos.X=x;panelPos.Y=y;
 compact.Opacity=1-Fade(p,.01,.12);
 // Morph between the two local centers (27,26) and (73,105) before revealing text.
 double mix=Fade(p,.10,.50);
 gaugeZoom.ScaleX=gaugeZoom.ScaleY=(32+56*mix)/88;
 gaugePos.X=-46*(1-mix);gaugePos.Y=-79*(1-mix);
 numberLayer.Opacity=Fade(p,.12,.35);
 double alpha=Fade(p, .38, .78);
 foreach(var part in reveal)part.Opacity=alpha;
 }
 void EndMotion(){
 CompositionTarget.Rendering-=OnFrame;finish.Stop();clock.Stop();
 if(measure!=null&&times.Count>1){
 try{File.AppendAllText(measure,(mini?"close ":"open ")+String.Join(",",times.Select(t=>Math.Round(t,1).ToString(CultureInfo.InvariantCulture)))+Environment.NewLine);}catch{}}
 host.Children.Remove(shell);host.Children.Remove(overlay);shell=null;overlay=null;
 expanded.Background=fullBg;compact.Background=miniBg;expanded.BorderBrush=fullEdge;compact.BorderBrush=miniEdge;
 expanded.IsHitTestVisible=compact.IsHitTestVisible=true;ToolTipService.SetIsEnabled(expanded,true);
 expanded.RenderTransform=meterFace.RenderTransform=Transform.Identity;
 numberLayer.Opacity=1;
 foreach(var part in reveal)part.Opacity=1;
 smallDial.Visibility=Visibility.Visible;
 anchorSet=true;Settle();
 if(mini&&settingsOpen)ToggleSettings(false);
 }
 void OnFrame(object sender,EventArgs ev){
 if(!sliding)return;
 double now=clock.Elapsed.TotalSeconds,dt=Math.Min(.055,now-stampMs);
 if(measure!=null)times.Add(now*1000);
 stampMs=now;double target=mini?0:1,w=mini ? 23.8 : 21.2;
 // Analytic critically damped spring. Keep velocity when the pointer reverses direction.
 double x=progress-target,m=velocity+w*x,k=Math.Exp(-w*dt);
 progress=target+(x+m*dt)*k;velocity=(velocity-w*m*dt)*k;
 if((Math.Abs(target-progress)<.002&&Math.Abs(velocity)<.04)||!motion){progress=target;EndMotion();return;}
 PaintFrame();
 }
 void Slide(bool toMini){
 if(UseStrip){if(toMini)HideMeter();else OpenStripPanel(false);return;}
 if(dragging||mini==toMini)return;open.Stop();fold.Stop();
 StopDesktopWatch();
 if(sliding){mini=toMini;if(!mini)WatchDesktop();return;}
 sliding=true;
 var area=SystemParameters.WorkArea;
 bool right=Left+Width/2>area.Left+area.Width/2,bottom=Top+Height/2>area.Top+area.Height/2;
 if(!anchorSet){anchorX=right?W-CW:0;anchorY=bottom?H-CH:0;compact.Margin=new Thickness(anchorX,anchorY,0,0);if(mini&&!sliding)host.Clip=new RectangleGeometry(new Rect(anchorX,anchorY,CW,CH),26,26);}
  mini=toMini;progress=mini?1:0;velocity=0;
 times.Clear();Stage();PaintFrame();stampMs=0;clock.Restart();
 if(!motion){EndMotion();return;}
 if(!mini)WatchDesktop();
 if(testing)finish.Start();else CompositionTarget.Rendering+=OnFrame;
 }
 void CheckLeave(){
 fold.Stop();open.Stop();
 if (stripClosing || dragging || sliding || testing || !IsLoaded||!IsVisible||settingsOpen)return;
 if(mini){if(!IsMouseOver)manualFold=false;if(CanOpen(expandZone.IsMouseOver))open.Start();}
 else if(auto&&!IsMouseOver&&(tileRoot==null||!tileRoot.IsMouseOver)){fold.Interval=TimeSpan.FromMilliseconds(initial?5200:waits[waitIndex]);fold.Start();}
 }
 bool CanOpen(bool overRight){return mini&&overRight&&!manualFold&&!dragging&&!sliding&&!expandZone.IsMouseCaptured;}
 // A hover-opened panel need never get focus. Check the primary button only
 // while opening or expanded. Resolve the hit window only on a new press.
 [DllImport("user32.dll")] static extern short GetAsyncKeyState(int key);
 [DllImport("user32.dll")] static extern IntPtr WindowFromPoint(System.Drawing.Point pt);
 [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,uint flag);
 [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd,System.Text.StringBuilder name,int size);
 [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h,uint id,ref Guid iid,[MarshalAs(UnmanagedType.Interface)]out Accessibility.IAccessible result);
 static string WindowClass(IntPtr hwnd){
 var name=new System.Text.StringBuilder(64);GetClassName(hwnd,name,name.Capacity);return name.ToString();
 }
 static bool DesktopSurface(string root,string leaf){
 return (root=="Progman"||root=="WorkerW")&&(leaf==root||leaf=="SHELLDLL_DefView"||leaf=="SysListView32");
 }
 static bool BlankDesktop(IntPtr hwnd,System.Drawing.Point pt){
 try{
 if(WindowFromPoint(pt)!=hwnd)return false;
 if(WindowClass(hwnd)!="SysListView32")return true;
 // Query the desktop list directly: CHILDID_SELF is the background, positive IDs are icons.
 var iid=typeof(Accessibility.IAccessible).GUID;Accessibility.IAccessible list;
 if(AccessibleObjectFromWindow(hwnd,0xFFFFFFFC,ref iid,out list)!=0||list==null)return false;
 object hit=list.accHitTest(pt.X,pt.Y);
 return hit is int&&(int)hit==0&&WindowFromPoint(pt)==hwnd;
 }catch(Exception){return false;}
 }
 readonly DispatcherTimer desktopWatch=new DispatcherTimer(DispatcherPriority.Input);
 bool primaryDown;int watchVersion,primaryKey;
 void StopDesktopWatch(){desktopWatch.Stop();watchVersion++;}
 void WatchDesktop(){
 StopDesktopWatch();
 if (stripClosing || !IsLoaded || !IsVisible || mini || testing||smoke)return;
 primaryKey=System.Windows.Forms.SystemInformation.MouseButtonsSwapped?2:1;
 primaryDown=GetAsyncKeyState(primaryKey)<0;desktopWatch.Start();
 }
    // Hover-opened panels may never receive focus. Deactivation only helps
    // catch a short press. A focus change by itself must not dismiss anything.
    void ObservePress(object sender, EventArgs args)
    {
        if (!desktopWatch.IsEnabled) return;
        bool down = GetAsyncKeyState(primaryKey) < 0;
        bool pressed = down && !primaryDown;
        primaryDown = down;
        if (!pressed || dragging || mini || Mouse.Captured != null) return;
        CheckPressPoint(System.Windows.Forms.Cursor.Position);
    }

    static readonly int panelProcessId = Process.GetCurrentProcess().Id;

    void CheckPressPoint(System.Drawing.Point pt)
    {
        var hwnd = WindowFromPoint(pt);
        if (hwnd == IntPtr.Zero) return;
        CheckPressTarget(hwnd, pt);
    }

    void CheckPressTarget(IntPtr hwnd, System.Drawing.Point pt)
    {
        // The popup, its menus and its taskbar child can all have different
        // HWNDs. The taskbar child even has an Explorer-owned root.
        var root = GetAncestor(hwnd, 2); // GA_ROOT
        int pid = StripLayout.Pid(hwnd);
        if (root == IntPtr.Zero || pid == 0 || pid == panelProcessId || StripLayout.Pid(root) == panelProcessId)
            return;
        string kind = WindowClass(root);
        if (kind.Length == 0 || kind == "NotifyIconOverflowWindow" || kind == "TopLevelWindowForOverflowXamlIsland")
            return;
        // Explorer can report the taskbar itself even over a hosted tile.
        // Only our own tile toggles on release. Blank space dismisses on press.
        if ((kind == "Shell_TrayWnd" || kind == "Shell_SecondaryTrayWnd") &&
            UseStrip && tileBounds.Contains(pt))
            return;

        int version = watchVersion;
        if (kind != "Progman" && kind != "WorkerW")
        {
            // Let Windows deliver the click normally, including to the already
            // active window. Don't hide inline during WM_ACTIVATE.
            Dispatcher.BeginInvoke(DispatcherPriority.Input, (Action)(() => FoldFromOutside(version)));
            return;
        }
        if (!DesktopSurface(kind, WindowClass(hwnd))) return;
        Task.Run(() => BlankDesktop(hwnd, pt)).ContinueWith(t =>
        {
            if (t.Status == TaskStatus.RanToCompletion && t.Result && !Dispatcher.HasShutdownStarted)
                Dispatcher.BeginInvoke(DispatcherPriority.Input, (Action)(() => FoldFromOutside(version)));
        });
    }

    void FoldFromOutside(int version)
    {
        if (version != watchVersion || !desktopWatch.IsEnabled || quitting || stripClosing ||
            !IsVisible || mini || dragging || Mouse.Captured != null) return;
        manualFold = true;
        Slide(true);
    }

    void Timers()
    {
        desktopWatch.Interval = TimeSpan.FromMilliseconds(15);
        desktopWatch.Tick += ObservePress;
        Deactivated += ObservePress;
        Loaded+=(s,e)=>WatchDesktop();IsVisibleChanged+=(s,e)=>WatchDesktop();Closed+=(s,e)=>StopDesktopWatch();
        finish.Interval=TimeSpan.FromMilliseconds(12);finish.Tick+=OnFrame;
        open.Interval=TimeSpan.FromMilliseconds(260);open.Tick+=(s,e)=>{open.Stop();if(CanOpen(expandZone.IsMouseOver)&&Mouse.LeftButton==MouseButtonState.Released)Slide(false);};
        fold.Tick+=(s,e)=>{fold.Stop();initial=false;if(!IsMouseOver&&auto)Slide(true);};
        MouseEnter+=(s,e)=>{initial=false;CheckLeave();};
        MouseLeave+=(s,e)=>{if(!sliding)manualFold=false;CheckLeave();};
        PreviewKeyDown+=(s,e)=>{if(e.Key==Key.Escape&&!mini){if(settingsOpen)ToggleSettings(false);else{manualFold=true;Slide(true);}}};
    }
 void Pulse(){
 if(!mini||sliding||dragging||moveZone.IsMouseOver||!motion||!IsVisible)return;
 var burst=new ScaleTransform(1,1);ripple.RenderTransform=burst;
 Ease(burst,ScaleTransform.ScaleXProperty,1.53,920);Ease(burst,ScaleTransform.ScaleYProperty,1.53,920);
 ripple.Opacity=.75;Ease(ripple,OpacityProperty,0,950);
 }
 void Refresh(bool manual){
 if(sliding){return;}if(!busy){busy=true;Task.Run(()=>Data.Read()).ContinueWith(x=>Dispatcher.BeginInvoke((Action)(()=>{
 busy=false;if(x.IsFaulted){error="本地数据不可用，正在重试";Status();return;}
 error="";last=DateTime.Now;Pulse();var next=x.Result;bool change=rows.Count!=next.Count||!rows.SequenceEqual(next);rows=next;
 if(change||rows.Count==0){
    Fit();
    var view=VisibleRows();
    RenderRows(view);
 }else Status();
 })));}
 if(!fetching&&(manual||(DateTime.Now-request).TotalSeconds>=59)){
 if(manual&&motion){var spin=new RotateTransform(0,9,9);refresh.Child.RenderTransform=spin;Ease(spin,RotateTransform.AngleProperty,360,700);}
 fetching=true;request=DateTime.Now;Task.Run(()=>Data.Fetch()).ContinueWith(x=>Dispatcher.BeginInvoke((Action)(()=>{fetching=false;failed=x.IsFaulted;if(!failed)quota=x.Result;ShowLimit();})));}
 ShowLimit();
 }
 public Meter(){
 WindowStyle=WindowStyle.None;ResizeMode=ResizeMode.NoResize;AllowsTransparency=true;Background=null;Topmost=true;ShowActivated=false;Title="Codex 用量监控";
 FontFamily=new FontFamily("Segoe UI, Microsoft YaHei UI");UseLayoutRounding=true;TextOptions.SetTextFormattingMode(this,TextFormattingMode.Display);
 WindowStartupLocation=WindowStartupLocation.Manual;var a=SystemParameters.WorkArea;Left=a.Right-W-18;Top=a.Top+44;
 glass=false;
 try{var f=File.ReadAllLines(file);glass=tuning.Read(f,15);Left=double.Parse(f[0]);Top=double.Parse(f[1]);mini=bool.Parse(f[2]);today=bool.Parse(f[3]);Topmost=bool.Parse(f[4]);if(f.Length>=6)auto=bool.Parse(f[5]);if(f.Length>=7)theme=(int)Bound(int.Parse(f[6]),0,titles.Length-1);if(f.Length>=8)reduce=bool.Parse(f[7]);if(f.Length>=9)waitIndex=(int)Bound(int.Parse(f[8]),0,2);}catch{}
 try{var state=File.ReadAllLines(file);pinnedOnly=!today&&state.Length>=12&&bool.Parse(state[11]);}catch{}
 motion=!reduce&&SystemParameters.ClientAreaAnimation;
 ReadTrayOptions();Construct();Timers();Fit();Settle();
 Closed+=(s,e)=>{CompositionTarget.Rendering-=OnFrame;tick.Stop();fold.Stop();open.Stop();finish.Stop();Save();};
 tick.Interval=TimeSpan.FromSeconds(5);tick.Tick+=(s,e)=>Refresh(false);
 }
 void Snap(string name){
 var ui=host;System.Windows.Documents.TextElement.SetFontFamily(ui,FontFamily);ui.Measure(new Size(Width,Height));ui.Arrange(new Rect(0,0,Width,Height));ui.UpdateLayout();
 var img=new RenderTargetBitmap((int)Width,(int)Height,96,96,PixelFormats.Pbgra32);img.Render(ui);
 var enc=new PngBitmapEncoder();enc.Frames.Add(BitmapFrame.Create(img));using(var stream=File.Create(name+".png"))enc.Save(stream);}
 static void VerifySlide(){
 var w=new Meter();w.testing=true;w.mini=true;w.Place(1780,900);w.rows=Data.Read();w.Settle();w.RenderRows();
 double x=w.VisibleX,y=w.VisibleY;var frame=new DispatcherFrame();
 var check=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(800)};
 int count=0;check.Tick+=(o,e)=>{
 if(w.sliding||w.mini!=(count%2==1))throw new Exception("slide state");
 if(w.mini&&(Math.Abs(w.VisibleX-x)>1||Math.Abs(w.VisibleY-y)>1||w.compact.Width!=CW||w.compact.Height!=CH))throw new Exception("anchor changed");
 if(++count==6){check.Stop();frame.Continue=false;return;}w.Slide(!w.mini);
 };
 w.Slide(false);check.Start();Dispatcher.PushFrame(frame);w.Slide(false);w.progress=.48;w.velocity=2.1;w.Slide(true);if(!w.mini||w.velocity!=2.1)throw new Exception("reverse");w.EndMotion();
 }
 void VerifyCorners(){
 var a=SystemParameters.WorkArea;
 foreach(double x in new[]{a.Left,a.Right-CW})
 foreach(double y in new[]{a.Bottom-CH,a.Top}){
 mini=true;Place(x,y);Settle();sliding=true;Stage();
 host.Measure(new Size(W,H));host.Arrange(new Rect(0,0,W,H));host.UpdateLayout();
 for(int i=0;i<=100;i++){
 progress=i/100.0;PaintFrame();
 var center=dial.TranslatePoint(new Point(44,44),host);
 var text=percent.TranslatePoint(new Point(percent.ActualWidth/2,percent.ActualHeight/2),host);
 double radius=44*gaugeZoom.ScaleX;
 if(!crop.Rect.Contains(new Rect(center.X-radius,center.Y-radius,2*radius,2*radius)))throw new Exception("dial clipped "+i+" "+center+" "+crop.Rect);
 if((center-text).Length>1)throw new Exception("detached dial "+i+" "+center+" "+text);
 if(reveal[3].Opacity>0 && center.Y+radius>scroll.TranslatePoint(new Point(),host).Y)throw new Exception("dial crossed list "+i);
 if(x==a.Left && y==a.Bottom-CH && (i==0||i==30||i==62||i==75||i==94||i==100))Snap("corner"+i);
 }
 EndMotion();
 }
 }
 void VerifyZones(){
 var a=SystemParameters.WorkArea;
 foreach(double x in new[]{a.Left,a.Right-CW})
 foreach(double y in new[]{a.Bottom-CH,a.Top}){
 mini=true;Place(x,y);Settle();
 host.Measure(new Size(W,H));host.Arrange(new Rect(0,0,W,H));host.UpdateLayout();
 if(direction.ScaleY!=(y==a.Top?1:-1))throw new Exception("chevron direction");
 for(int column=2;column<239;column++){
 var hit=VisualTreeHelper.HitTest(host,new Point(anchorX+column+.5,anchorY+26)).VisualHit;
 // The detached renderer also hits decorative children. Resolve their input owner.
 while(hit is UIElement && !((UIElement)hit).IsHitTestVisible)hit=VisualTreeHelper.GetParent(hit);
 bool right=column>=104;
 if(hit!=(right?expandZone:moveZone)||CanOpen(hit==expandZone)!=right)throw new Exception("wrong zone "+column+" hit "+hit);
 }
 dragging=true;if(CanOpen(true))throw new Exception("drag expansion");dragging=false;
 manualFold=true;if(CanOpen(true))throw new Exception("manual fold");manualFold=false;
 if(x==a.Left&&y==a.Bottom-CH){
 HintMove(true);Snap("move"+theme);HintMove(false);
 HintOpen(true);Snap("open"+theme);HintOpen(false);
 }
 }
 }
 [STAThread] static void Main(string[] args){
 if(args.Length==1&&args[0]=="--test"){try{
 if(N(-1)!="—"||N(0)!="0"||N(9999)!="9999"||N(10000)!="1万"||N(123456)!="12.35万"||N(99999900)!="9999.99万"||N(100000000)!="1亿"||N(1650000000)!="16.5亿"||N(2000000000L)!="20亿"||N(2147483648L)!="21.47亿"||N(5000000000L)!="50亿")throw new Exception("中文单位转换错误");
 VerifySlide();theme=0;var m=new Meter();m.testing=true;motion=false;m.Content=null;m.rows=Data.Read();m.last=DateTime.Now;m.quota=Data.Fetch();m.mini=false;m.today=false;m.Settle();m.RenderRows();m.Snap("all");m.today=true;m.RenderRows();m.Snap("today");m.mini=true;m.Place(1808,0);m.Settle();m.Snap("mini");
 m.host.UpdateLayout();
 if(VisualTreeHelper.HitTest(m.host,new Point(25,m.H-38))!=null)throw new Exception("outside input"); if(VisualTreeHelper.HitTest(m.host,new Point(m.anchorX+32,m.anchorY+26))==null)throw new Exception("inside input");
 m.sliding=true;m.Stage(); foreach(double v in new[]{.94,.62,.3,.08,.025}){m.progress=v;m.PaintFrame();m.Snap("anim"+(int)(v*100));}m.EndMotion();
 m.mini=false;m.Settle();m.today=false;m.pinnedOnly=true;m.RenderRows();m.Snap("pinned");
 long active=m.SumTokens();m.pinnedOnly=false;m.RenderRows();
 if(m.SumTokens()!=active+m.rows.Where(r=>r.History&&r.Total>=0).Sum(r=>r.Total))throw new Exception("历史置顶合计不一致");
 m.Choose(2);m.ToggleSettings(false);m.today=false;m.RenderRows();m.VerifyCorners();m.VerifyZones();
 m.Choose(4);m.ToggleSettings(false);m.VerifyZones();
 m.mini=false;m.Settle();m.ToggleSettings(true);m.Snap("themes");for(int i=1;i<titles.Length;i++){m.Choose(i);m.ToggleSettings(false);m.Snap("style"+i);if(i==2){m.ToggleSettings(true);m.Snap("options");m.ToggleSettings(false);m.mini=true;m.Settle();m.Snap("pill");m.mini=false;m.Settle();}}m.failed=true;m.quota=null;m.mini=false;m.Settle();m.ShowLimit();m.Snap("offline");
 File.WriteAllLines("test.txt",new[]{SystemParameters.WorkArea.ToString(),m.rows.Count.ToString(),m.H.ToString()});
 }catch(Exception e){File.WriteAllText("test.txt",e.ToString());Environment.ExitCode=1;}return;}
 if(args.Length==1&&args[0]=="--measure")measure=Path.Combine(Environment.CurrentDirectory,"frames.txt");
 RunTray(args);
 }
}












