using System;

using Windows.UI.Composition;
using Windows.UI.Composition.Desktop;
using V2=System.Numerics.Vector2;
using V3=System.Numerics.Vector3;

using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;

public sealed class GlassTuning
{
    public int Transparency=86, Blur=100;
    static int Clamp(int value){return Math.Max(0,Math.Min(100,value));}
    internal void Normalize(){Transparency=Clamp(Transparency);Blur=Clamp(Blur);}
    internal bool Read(string[] lines,int pos){
        if(lines.Length<=pos || (lines[pos]!="Glass" && lines[pos]!="Color"))return false;
        int n;
        if(lines.Length>pos+1 && int.TryParse(lines[pos+1],out n))Transparency=Clamp(n);
        if(lines.Length>pos+2 && int.TryParse(lines[pos+2],out n))Blur=Clamp(n);
        return lines[pos]=="Glass";
    }
    internal string[] Save(string[] lines,bool enabled){
        if(!enabled && Transparency==86 && Blur==100)return lines;
        int pos=lines.Length;
        Array.Resize(ref lines,pos+3);
        lines[pos]=enabled?"Glass":"Color";
        lines[pos+1]=Transparency.ToString();lines[pos+2]=Blur.ToString();
        return lines;
    }

    static ControlTemplate track;
    const string markup=@"<ControlTemplate xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
         xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' TargetType='Slider'>
        <ControlTemplate.Resources>
          <ControlTemplate x:Key='Rail' TargetType='RepeatButton'>
            <Grid Background='Transparent'><Border Background='{TemplateBinding Background}' Height='5' CornerRadius='2.5'/></Grid>
          </ControlTemplate>
        </ControlTemplate.Resources>
        <Grid Background='Transparent'>
          <Border Height='5' CornerRadius='2.5' Margin='2,0' Background='#42636B77'/>
          <Track x:Name='PART_Track'>
            <Track.DecreaseRepeatButton><RepeatButton Focusable='False' Background='{TemplateBinding Foreground}'
              Template='{StaticResource Rail}' Command='Slider.DecreaseLarge'/></Track.DecreaseRepeatButton>
            <Track.Thumb><Thumb Width='17' Height='17' Focusable='False'>
              <Thumb.Template><ControlTemplate TargetType='Thumb'>
                <Ellipse Fill='White' Stroke='#40435970' StrokeThickness='1'/>
              </ControlTemplate></Thumb.Template>
            </Thumb></Track.Thumb>
            <Track.IncreaseRepeatButton><RepeatButton Focusable='False' Background='Transparent'
              Template='{StaticResource Rail}' Command='Slider.IncreaseLarge'/></Track.IncreaseRepeatButton>
          </Track>
        </Grid>
    </ControlTemplate>";
    internal FrameworkElement Controls(Brush text,Brush accent,Action refresh,Action save){
        if(track==null)track=(ControlTemplate)System.Windows.Markup.XamlReader.Parse(markup);
        var list=new StackPanel{Margin=new Thickness(3,0,7,6)};
        for(int i=0;i<2;i++){
            bool tint=i==0;
            string name=tint?"透明度":"磨砂程度";
            var row=new DockPanel{Height=34};
            var title=new TextBlock{Text=name,Width=94,FontSize=12.5,VerticalAlignment=VerticalAlignment.Center,Foreground=text};
            var percent=new TextBlock{Width=46,FontSize=12.5,VerticalAlignment=VerticalAlignment.Center,
                TextAlignment=TextAlignment.Right,Foreground=text};
            DockPanel.SetDock(percent,Dock.Right);
            row.Children.Add(title);row.Children.Add(percent);
            var s=new Slider{Minimum=0,Maximum=100,TickFrequency=1,SmallChange=1,LargeChange=10,
                IsSnapToTickEnabled=true,IsMoveToPointEnabled=true,Height=28,Template=track,
                Foreground=accent,Value=tint?Transparency:Blur,VerticalAlignment=VerticalAlignment.Center};
            System.Windows.Automation.AutomationProperties.SetName(s,name);
            percent.Text=s.Value+"%";
            bool pending=false;
            Action commit=()=>{if(pending){pending=false;save();}};
            s.ValueChanged+=(sender,args)=>{
                int v=Clamp((int)Math.Round(s.Value));
                if(tint)Transparency=v;else Blur=v;
                percent.Text=v+"%";
                refresh();
                pending=true;
                if(!s.IsMouseCaptureWithin)commit();
            };
            s.LostMouseCapture+=(sender,args)=>commit();
            s.Unloaded+=(sender,args)=>commit();
            row.Children.Add(s);list.Children.Add(row);
        }
        return list;
    }
}

// Only the input-transparent surface under this window carries the blur.
// Text, controls and charts remain on the native-resolution WPF surface.
internal sealed class Frost
{
    internal const double Radius=31;
    internal static double Round(double r){return r==19?Radius:r;}
    internal static readonly string[] ColorsBlue =
        "344155 202F41 25FFFFFF 19FFFFFF FCFDFF EFF4F9 A1DCFF 80D1FF 260D1722 66808A98 42FFFFFF FFD096".Split(' ');
    internal static readonly string[] ColorsMint =
        "344155 202F41 25FFFFFF 19FFFFFF FCFDFF EFF4F9 96F7E2 49D8C0 260D1722 66808A98 42FFFFFF FFD096".Split(' ');
    static Color C(string hex){return (Color)ColorConverter.ConvertFromString("#"+hex);}
    static LinearGradientBrush Blend(string a,string b,double angle){
        var paint=new LinearGradientBrush(C(a),C(b),angle);paint.Freeze();return paint;
    }
    internal static void Selector(Border tile){
        tile.Background=Blend("47FFFFFF","30FFFFFF",77);
        tile.BorderBrush=Brushes.Transparent;
    }
    internal static void Tile(Border tile){
        tile.BorderBrush=Brushes.Transparent;
        tile.Background=Blend("28FFFFFF","12FFFFFF",62);
    }
    internal static Brush Toggle(bool on){return on?BlueSwitch:OffSwitch;}
    static readonly Brush BlueSwitch=new SolidColorBrush(C("2286DB")),OffSwitch=new SolidColorBrush(C("95808A96"));
    // Each executable owns one panel. Its taskbar tile has a separate theme.
    // Share the same live ink for every label, unit, icon and plot on the panel.
    static readonly string[] night="FCFDFF EFF4F9 A1DCFF 80D1FF 96F7E2 49D8C0 FFD096".Split(' ');
    static readonly string[] day="10141C 242D3C 024A78 005A90 064F43 006453 825300".Split(' ');
    static readonly SolidColorBrush[] sourceInk=Array.ConvertAll(night,c=>new SolidColorBrush(C(c)));
    static readonly SolidColorBrush[] inks=Array.ConvertAll(sourceInk,Linked);
    static SolidColorBrush Linked(SolidColorBrush source){
        // A bound brush stays live even when a style attempts to freeze it.
        var b=new SolidColorBrush();
        System.Windows.Data.BindingOperations.SetBinding(b,SolidColorBrush.ColorProperty,
            new System.Windows.Data.Binding("Color"){Source=source,Mode=System.Windows.Data.BindingMode.OneWay});
        return b;
    }
    internal static SolidColorBrush Ink(string color){
        if(color==null || color.Length!=7)return null;
        int index=Array.IndexOf(night,color.Substring(1));
        return index<0?null:inks[index];
    }
    internal static bool IsInk(Brush b){return b!=null && Array.IndexOf(inks,b as SolidColorBrush)>=0;}
    internal static Color Decoration(SolidColorBrush b){
        int i=Array.IndexOf(inks,b);
        return i<0?b.Color:C(night[i]);
    }
    static bool darkInk;
    static void UseDarkInk(bool dark){
        if(darkInk==dark)return;
        darkInk=dark;
        var palette=dark?day:night;
        for(int i=0;i<sourceInk.Length;i++)sourceInk[i].Color=C(palette[i]);
    }
    readonly GlassTuning tuning;
    readonly DispatcherTimer tone=new DispatcherTimer(DispatcherPriority.Background);
    [DllImport("user32.dll")]static extern IntPtr GetDC(IntPtr hwnd);
    [DllImport("user32.dll")]static extern int ReleaseDC(IntPtr hwnd,IntPtr dc);
    [DllImport("gdi32.dll")]static extern uint GetPixel(IntPtr dc,int x,int y);
    [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleDC(IntPtr dc);
    [DllImport("gdi32.dll")]static extern IntPtr CreateCompatibleBitmap(IntPtr dc,int w,int h);
    [DllImport("gdi32.dll")]static extern IntPtr SelectObject(IntPtr dc,IntPtr obj);
    [DllImport("gdi32.dll")]static extern bool DeleteObject(IntPtr obj);
    [DllImport("gdi32.dll")]static extern bool DeleteDC(IntPtr dc);
    [DllImport("gdi32.dll")]static extern int SetStretchBltMode(IntPtr dc,int mode);
    [DllImport("gdi32.dll")]static extern bool StretchBlt(IntPtr dst,int x,int y,int w,int h,IntPtr src,int sx,int sy,int sw,int sh,int rop);
    // One mean for the whole panel. All GDI work stays off the dispatcher.
    // Only the scalar result is returned. The reduced surface is destroyed here.
    static double Brightness(Int32Rect r){
        int margin=Math.Min(14,Math.Min(r.Width,r.Height)/5);
        if(r.Width<=margin*2||r.Height<=margin*2)return -1;
        const int cols=8,rows=10;
        IntPtr screen=GetDC(IntPtr.Zero),dc=IntPtr.Zero,bmp=IntPtr.Zero,prior=IntPtr.Zero;
        if(screen==IntPtr.Zero)return -1;
        try{
            dc=CreateCompatibleDC(screen);bmp=CreateCompatibleBitmap(screen,cols,rows);
            if(dc==IntPtr.Zero||bmp==IntPtr.Zero)return -1;
            prior=SelectObject(dc,bmp);
            if(prior==IntPtr.Zero)return -1;
            SetStretchBltMode(dc,4);
            if(!StretchBlt(dc,0,0,cols,rows,screen,r.X+margin,r.Y+margin,r.Width-2*margin,r.Height-2*margin,0x00CC0020))return -1;
            double sum=0;int count=0;
            for(int i=0;i<cols;i++)for(int j=0;j<rows;j++){
                uint c=GetPixel(dc,i,j);
                if(c==0xffffffff)continue;
                sum+=(c&255)*.213+((c>>8)&255)*.715+((c>>16)&255)*.072;
                count++;
            }
            return count==0?-1:sum/count;
        }finally{
            if(prior!=IntPtr.Zero)SelectObject(dc,prior);
            if(bmp!=IntPtr.Zero)DeleteObject(bmp);
            if(dc!=IntPtr.Zero)DeleteDC(dc);
            ReleaseDC(IntPtr.Zero,screen);
        }
    }
    int epoch,opposite;
    bool reading,hasTone;
    async void CheckContrast(bool opening=false){
        if(!wanted||!active||!window.IsVisible||window.WindowState==WindowState.Minimized||reading)return;
        if(!opening && (!clipped||moving()))return;
        if(tuning.Transparency<=43){UseDarkInk(true);opposite=0;return;}
        ScreenBounds box;
        if(!GetWindowRect(handle,out box))return;
        var bounds=opening && moving()?new Int32Rect(box.Left,box.Top,box.Right-box.Left,box.Bottom-box.Top):
            new Int32Rect(box.Left+previous.X,box.Top+previous.Y,previous.Width,previous.Height);
        int stamp=epoch;
        reading=true;
        double mean;
        try{mean=await System.Threading.Tasks.Task.Run(()=>Brightness(bounds));}
        catch(Exception){return;}
        finally{reading=false;}
        if(stamp!=epoch||!wanted||!active||!window.IsVisible||mean<0||window.Dispatcher.HasShutdownStarted)return;
        if(opening && moving())mean=255-(255-mean)*tuning.Transparency/100.0;
        // A wide dead band avoids flipping on graph updates or small scene changes.
        // For a marginal change require two consecutive readings.
        bool next=mean>(hasTone?(darkInk?108:144):126);
        bool confirm=hasTone && next!=darkInk && mean>=92 && mean<=165;
        hasTone=true;
        if(confirm && ++opposite<2)return;
        opposite=0;UseDarkInk(next);
    }
    void CheckSoon(){
        if(!active||!window.IsVisible)return;
        tone.Interval=TimeSpan.FromMilliseconds(90);
        if(!tone.IsEnabled)tone.Start();
    }
    internal void Adjust(){
        if(!wanted)return;
        epoch++;opposite=0;
        Paint(!unavailable);
        if(tuning.Transparency<=43 || unavailable)UseDarkInk(true);
        try{Update();CheckSoon();}catch(COMException){Fallback();}
    }
    internal Brush Shell(){
        // Leave one alpha step for mouse hit-testing on a layered HWND.
        var white=Color.FromArgb((byte)Math.Max(1,Math.Round((100-tuning.Transparency)*2.55)),255,255,255);
        var b=new LinearGradientBrush(white,white,90);b.Freeze();return b;
    }
    readonly Window window;
    FrameworkElement visual;
    readonly Func<bool> moving;
    Border frame,pill;
    bool wanted,active,hooked,queued,clipped,unavailable;
    IntPtr handle;
    Int32Rect previous;
    int diameter;
    Behind layer;
    HwndSource panel;
    [StructLayout(LayoutKind.Sequential)]
    struct ScreenBounds {public int Left,Top,Right,Bottom;}
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr h,out ScreenBounds bounds);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr h,IntPtr after,int x,int y,int width,int height,uint flags);
    [DllImport("user32.dll")] static extern bool ShowWindow(IntPtr h,int command);
    // Composition visuals on the panel HWND would cover its content. This
    // non-activating, input-transparent surface sits immediately underneath.
    sealed class Behind : IDisposable {
        readonly HwndSource source;
        readonly FrostLayer material;
        internal IntPtr Handle { get {return source.Handle;} }
        internal Behind(int w,int h,bool top) {
            var options=new HwndSourceParameters("LocalWidgets.Frost",w,h){
                WindowStyle=unchecked((int)0x80000000),
                ExtendedWindowStyle=0x080000A0|(top?8:0),
                UsesPerPixelOpacity=true
            };
            source=new HwndSource(options);
            try {material=new FrostLayer(source.Handle);}
            catch{source.Dispose();throw;}
        }
        internal void Alpha(float value){material.sprite.Opacity=value;}
        internal void Size(Int32Rect r,int d){material.Size(r.X,r.Y,r.Width,r.Height,d/2f);}
        public void Dispose(){try{material.Dispose();}finally{source.Dispose();}}
    }
    internal Frost(Window owner,FrameworkElement root,Func<bool> animate,GlassTuning values){
        tuning=values;
        tone.Tick+=(s,e)=>{
            tone.Interval=TimeSpan.FromMilliseconds(950);
            CheckContrast();
        };
        window=owner;visual=root;moving=animate;
        window.IsVisibleChanged+=(s,e)=>{
            if(window.IsVisible) {unavailable=false;Refresh();}
            else {StopFollowing();Clear();}
        };
        window.SourceInitialized+=(s,e)=>window.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle,(Action)Warm);
        window.SizeChanged+=(s,e)=>Refresh();
        window.DpiChanged+=(s,e)=>Refresh();
        window.StateChanged+=(s,e)=>{if(window.WindowState==WindowState.Minimized)Clear();else Refresh();};
        window.Closed+=(s,e)=>{StopFollowing();Clear();DisposeLayer();handle=IntPtr.Zero;};
    }
    internal bool Owns(Window w){return w==window;}
    internal void Bind(bool glass, Border full,Border compact=null){
        if(visual==frame)visual=full;
        wanted=glass;frame=full;pill=compact;unavailable=false;
        if(!glass){StopFollowing();Clear();DisposeLayer();return;}
        Paint(true);
        Refresh();
    }
    void Paint(bool clear){
        Brush fill=clear?Shell():Blend("FFF4F4F4","FFEEEEEE",64);
        
        foreach(var border in new[]{frame,pill}){
            if(border==null)continue;
            border.Background=fill;border.BorderBrush=Brushes.Transparent;
        }
    }
    void DisposeLayer(){
        if(panel!=null&&!panel.IsDisposed)panel.RemoveHook(OnPosition);
        panel=null;
        if(layer!=null){var old=layer;layer=null;try{old.Dispose();}catch(COMException){}}
    }
    bool positioning;
    IntPtr OnPosition(IntPtr hwnd,int msg,IntPtr wp,IntPtr lp,ref bool handled){
        if(msg==0x0047 && active && !positioning){epoch++;PlaceBehind();CheckSoon();}
        if(msg==0x001A||msg==0x031E||msg==0x031A){
            recheck=true;unavailable=false;
            Refresh();
        }
        return IntPtr.Zero;
    }
    bool PlaceBehind(){
        ScreenBounds box;
        if(layer==null||!GetWindowRect(handle,out box)||window.WindowState==WindowState.Minimized)return false;
        positioning=true;
        try{
            int w=box.Right-box.Left,h=box.Bottom-box.Top;
            if(w<=0||h<=0)return false;
            // Never activate the backdrop or an owner while synchronizing Z order.
            return SetWindowPos(layer.Handle,handle,box.Left,box.Top,w,h,0x250);
        }finally{positioning=false;}
    }
    bool recheck=true,recoat;
    // Build the hidden composition surface once at startup, after WPF has a
    // handle. Show/Hide only reposition or hide this surface.
    void Warm(){
        if(!wanted||window.IsVisible||layer!=null||window.Dispatcher.HasShutdownStarted)return;
        try{Prepare();}catch(Exception){DisposeLayer();}
    }
    bool Prepare(){
        if(layer!=null&&!recheck)return true;
        if(!SystemParameters.IsGlassEnabled||SystemParameters.IsRemoteSession||SystemParameters.HighContrast||
            Convert.ToInt32(Microsoft.Win32.Registry.GetValue(
            @"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","EnableTransparency",1))==0){
            return false;
        }
        if(layer==null){
            handle=new WindowInteropHelper(window).Handle;
            if(handle==IntPtr.Zero)return false;
            panel=HwndSource.FromHwnd(handle);
            if(panel==null)return false;
            layer=new Behind(Math.Max(1,(int)visual.ActualWidth),Math.Max(1,(int)visual.ActualHeight),window.Topmost);
            panel.AddHook(OnPosition);
        }
        recheck=false;
        return true;
    }
    void CheckLayer(){
        if(!Prepare()){Fallback();return;}
        bool entering=!active;
        if(entering&&frame!=null && frame.Background!=null && recoat) {Paint(true);recoat=false;}
        active=true;
        Update();
        if(!PlaceBehind()){Fallback();return;}
        if(entering)CheckContrast(true);
        if(moving())Follow();else CheckSoon();
    }
    internal void Refresh(){
        if(!wanted||!window.IsVisible||queued)return;
        queued=true;
        window.Dispatcher.BeginInvoke(DispatcherPriority.Loaded,(Action)(()=>{
            queued=false;
            if(!wanted||!window.IsVisible||window.WindowState==WindowState.Minimized||unavailable)return;
            try{CheckLayer();}
            catch(Exception){Fallback();}
        }));
    }
    // A settled widget has no rendering subscription. Movement never reads
    // screen pixels and only changes the GPU clip, not the input window.
    internal void Follow(){
        if(!wanted||hooked||!window.IsVisible||unavailable)return;
        hooked=true;System.Windows.Media.CompositionTarget.Rendering+=Tick;
    }
    void StopFollowing(){
        if(!hooked)return;
        hooked=false;System.Windows.Media.CompositionTarget.Rendering-=Tick;
    }
    void Tick(object sender,EventArgs e){
        if(!window.IsVisible||!wanted||!moving())StopFollowing();
        try{Update();if(!hooked)CheckSoon();}
        catch(COMException){Fallback();}
    }
    void Fallback(){unavailable=true;StopFollowing();Clear();DisposeLayer();Paint(false);recoat=true;UseDarkInk(true);}
    void Clear(){
        epoch++;opposite=0;tone.Stop();active=clipped=false;
        if(layer!=null)ShowWindow(layer.Handle,0);
    }
    void Update(){
        if(!active||!wanted||!window.IsVisible||!visual.IsVisible)return;
        var source=PresentationSource.FromVisual(visual);
        if(source==null||source.CompositionTarget==null||!window.IsAncestorOf(visual))return;
        var crop=visual.Clip as RectangleGeometry;
        var area=crop==null?new Rect(visual.RenderSize):crop.Rect;
        if(area.IsEmpty || area.Width<=0 || area.Height<=0)return;
        var local=visual.TransformToAncestor(window).TransformBounds(area);
        var px=Rect.Transform(local,source.CompositionTarget.TransformToDevice);
        var rect=new Int32Rect((int)Math.Round(px.Left),(int)Math.Round(px.Top),
            (int)Math.Round(px.Width),(int)Math.Round(px.Height));
        var radius=crop==null?frame.CornerRadius.TopLeft:crop.RadiusX;
        int d=(int)Math.Round(radius*2*px.Width/area.Width);
        layer.Alpha((float)Math.Max(0,Math.Min(1,visual.Opacity*window.Opacity*tuning.Blur/100.0)));
        if(diameter==d && clipped && rect==previous)return;
        layer.Size(rect,d);
        clipped=true;previous=rect;diameter=d;
    }
}

internal sealed class FrostLayer : IDisposable
{
    [ComImport,Guid("29E691FA-4567-4DCA-B319-D0F207EB6807"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface ICompositorDesktopInterop
    {
        void CreateDesktopWindowTarget(IntPtr window,[MarshalAs(UnmanagedType.Bool)] bool top,out IntPtr target);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Options {internal int size,type,apartment;}
    [DllImport("CoreMessaging.dll")] static extern int CreateDispatcherQueueController(Options options,out IntPtr result);
    [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd,int attr,ref int value,int size);
    [ThreadStatic]static Compositor compositor;
    [ThreadStatic]static object controller;
    internal DesktopWindowTarget target;
    internal SpriteVisual sprite;
    internal CompositionRoundedRectangleGeometry shape;
    internal FrostLayer(IntPtr hwnd){
        if(compositor==null){
            if(Windows.System.DispatcherQueue.GetForCurrentThread()==null){
                IntPtr instance;
                Marshal.ThrowExceptionForHR(CreateDispatcherQueueController(new Options{size=12,type=2,apartment=2},out instance));
                try{controller=Marshal.GetObjectForIUnknown(instance);}finally{Marshal.Release(instance);}
            }
            compositor=new Compositor();
        }
        int on=1;
        Marshal.ThrowExceptionForHR(DwmSetWindowAttribute(hwnd,17,ref on,4));
        IntPtr obj;
        ((ICompositorDesktopInterop)(object)compositor).CreateDesktopWindowTarget(hwnd,false,out obj);
        try{target=(DesktopWindowTarget)Marshal.GetObjectForIUnknown(obj);}finally{Marshal.Release(obj);}
        sprite=compositor.CreateSpriteVisual();
        sprite.Brush=compositor.CreateHostBackdropBrush();
        shape=compositor.CreateRoundedRectangleGeometry();
        sprite.Clip=compositor.CreateGeometricClip(shape);
        target.Root=sprite;
    }
    public void Dispose(){
        target.Root=null;
        target.Dispose();
        if(sprite.Clip!=null)sprite.Clip.Dispose();
        if(sprite.Brush!=null)sprite.Brush.Dispose();
        sprite.Dispose();shape.Dispose();
    }
    internal void Size(int x,int y,int w,int h,float radius){
        sprite.Size=shape.Size=new V2(w,h);
        shape.CornerRadius=new V2(radius,radius);
        sprite.Offset=new V3(x,y,0);
    }
}