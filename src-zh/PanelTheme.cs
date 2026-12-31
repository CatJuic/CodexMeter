using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Markup;
using System.Windows.Media;

partial class Meter
{
    // The first six positions are persisted in existing position.txt files.
    static readonly string[] titles = {
        "潮汐薄荷", "冰川蓝", "月光紫", "琥珀夜", "杏仁奶", "樱花雾",
        "深海蓝", "青瓷绿", "莓果夜", "雾藤紫", "石墨黑", "春日黄"
    };
    // base, depth, elevated, tint, ink, secondary, accent, gradient, line, border, selection, warning
    static readonly string[][] palettes = {
        "111D29 10141F 19343C 1B263D F5F8FF A5B6C9 70E5C1 67B9FB 253241 394954 2B4351 FFCB83".Split(' '),
        "F8FAFF EFF5FF DEEDFF E5F2FF 162D53 475E80 145BCD 3486EA D6E1F2 B8CBE6 D3E5FF A64617".Split(' '),
        "231E38 16152A 3E355A 31264C FAF6FF BDB6DA CFACFF 9189FF 393251 5D537A 493B65 FFC184".Split(' '),
        "201F1D 111213 3C3327 2E2922 FFF8EB C8BBA5 FFC362 F0854D 383531 564B3B 51402B FFA793".Split(' '),
        "FFF9EE F6ECDD F3E5D2 F9E4CD 3F2F27 725B50 A14520 D59048 E6D6C2 CAB49D EED8BF 99381F".Split(' '),
        "FFF9FC F9EFF6 F7DFE9 F1E6FE 482C43 805C76 A53169 CD71A5 EAD9E5 D9B8CF F1D3E3 A33534".Split(' '),
        "0C1934 070F23 142F50 16264C EDF8FF A6C1DF 75CCFF 748DFF 203355 3F5A80 1A3D64 FFD08E".Split(' '),
        "F3FCF7 E6F4EE D6F0E4 E1F5EF 143D34 43665F 006958 40A27C CCE6DB A1C8BA C9EADD 9F491C".Split(' '),
        "291621 170F1A 422033 361D34 FFF2F7 D9B1C8 FF99BE E58EFF 49283E 734661 52263E FFCE91".Split(' '),
        "FAF8FF F1EEFC EDE6FD ECEAFD 332753 61577E 6342AD 9481DA E1D9F4 C1B4E1 E1D7F6 9A441F".Split(' '),
        "191B1F 0C0D0F 292C31 22252C F7F8FB B3B8C2 D3DBE9 8FA4BE 30353E 515762 3A414C FFC283".Split(' '),
        "FFFEF4 FAF4D9 FFF1BD F6F2D5 3D3419 695D37 805B00 D59808 EEE4BB D5C585 F4E6A6 97401E".Split(' ')
    };

    void ThemePicker(StackPanel list)
    {
        list.Children.Add(SegmentOption("面板外观",new[]{"彩色","磨砂玻璃"},glass?1:0,
            i=>Choose(i==1?-1:theme)));
        if(glass) list.Children.Add(tuning.Controls(B(white),B(mint),()=>frost.Adjust(),Save));
        var tiles = new UniformGrid { Columns=3 };
        list.Children.Add(tiles);
        for (int i=0; i<palettes.Length; ++i)
        {
            int index=i;
            var colors=palettes[i];
            var card=Box("Transparent",10);
            card.Focusable=true;
            card.Margin=new Thickness(2.5);
            card.Padding=new Thickness(7,3,7,3);
            card.BorderThickness=new Thickness(1.5);
            card.Background=new LinearGradientBrush(((SolidColorBrush)Raw(colors[0])).Color,
                ((SolidColorBrush)Raw(colors[3])).Color, 16);
            var sw=G(36);
            card.Child=sw;
            var name=T(titles[i],12.5,white,true);
            name.Foreground=Raw(colors[4]);
            Put(sw,name,0,false,-13);
            var samples=new UniformGrid { Columns=3, Height=5, VerticalAlignment=VerticalAlignment.Bottom, Margin=new Thickness(-1,0,-1,3) };
            foreach (int key in new[]{6,7,9})
                samples.Children.Add(new Border { CornerRadius=new CornerRadius(3), Margin=new Thickness(1.5,0,1.5,0), Background=Raw(colors[key]) });
            sw.Children.Add(samples);
            if (!glass&&i==theme) Put(sw,Sign("M3 9L7 13 15 5",mint),0,true,-13);
            Action edge=()=>card.BorderBrush=B(!glass&&index==theme||card.IsMouseOver||card.IsKeyboardFocused ? mint : "#394954");
            edge();
            card.MouseEnter+=(s,e)=>edge();
            card.MouseLeave+=(s,e)=>edge();
            card.GotKeyboardFocus+=(s,e)=>edge();
            card.LostKeyboardFocus+=(s,e)=>edge();
            System.Windows.Automation.AutomationProperties.SetName(card,titles[i]);
            System.Windows.Automation.AutomationProperties.SetItemStatus(card,!glass&&i==theme?"已选择":"");
            Press(card,()=>Choose(index),.96,1.018);
            card.KeyDown+=(s,e)=>{
                if (e.Key!=Key.Enter && e.Key!=Key.Space) return;
                e.Handled=true;
                if (!e.IsRepeat) Choose(index);
            };
            tiles.Children.Add(card);
        }
    }

    // Replace the paint only. WPF still owns wheel, keyboard, scrollbar range,
    // drag capture and page-repeat behaviour. The hit area stays full width.
    const string RailMarkup = @"
<ControlTemplate TargetType='{x:Type ScrollBar}'
 xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation'
 xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml'>
  <Grid Background='Transparent'>
    <Grid.Resources>
      <Style x:Key='Page' TargetType='{x:Type RepeatButton}'>
        <Setter Property='Focusable' Value='False'/>
        <Setter Property='Template'>
          <Setter.Value>
            <ControlTemplate TargetType='{x:Type RepeatButton}'>
              <Border Background='Transparent'/>
            </ControlTemplate>
          </Setter.Value>
        </Setter>
      </Style>
    </Grid.Resources>
    <Border x:Name='Rail' Width='4' Margin='0,2' CornerRadius='4'
        Background='{TemplateBinding Foreground}' Opacity='0.065' IsHitTestVisible='False'/>
    <Track x:Name='PART_Track' Orientation='Vertical' IsDirectionReversed='True'>
      <Track.DecreaseRepeatButton>
        <RepeatButton Style='{StaticResource Page}' Command='{x:Static ScrollBar.PageUpCommand}'/>
      </Track.DecreaseRepeatButton>
      <Track.Thumb>
        <Thumb Background='{TemplateBinding Foreground}' Focusable='False'>
          <Thumb.Template>
            <ControlTemplate TargetType='{x:Type Thumb}'>
              <Border Background='Transparent'>
                <Border x:Name='Grip' Width='4.5' Margin='0,2' CornerRadius='5'
                    Background='{TemplateBinding Background}' Opacity='0.64' IsHitTestVisible='False'/>
              </Border>
            </ControlTemplate>
          </Thumb.Template>
        </Thumb>
      </Track.Thumb>
      <Track.IncreaseRepeatButton>
        <RepeatButton Style='{StaticResource Page}' Command='{x:Static ScrollBar.PageDownCommand}'/>
      </Track.IncreaseRepeatButton>
    </Track>
  </Grid>
</ControlTemplate>";

    static ControlTemplate railTemplate;
    static void SkinScrollbars(Grid container)
    {
        if (SystemParameters.HighContrast) return;
        if (railTemplate==null) railTemplate=(ControlTemplate)XamlReader.Parse(RailMarkup);
        var style=new Style(typeof(ScrollBar));
        var vertical=new Trigger { Property=ScrollBar.OrientationProperty, Value=Orientation.Vertical };
        vertical.Setters.Add(new Setter(Control.TemplateProperty,railTemplate));
        vertical.Setters.Add(new Setter(Control.ForegroundProperty,B(mint)));
        vertical.Setters.Add(new Setter(FrameworkElement.WidthProperty,Math.Max(17,SystemParameters.VerticalScrollBarWidth)));
        style.Triggers.Add(vertical);
        foreach (var ev in new[]{Mouse.MouseEnterEvent,Mouse.MouseLeaveEvent,Mouse.GotMouseCaptureEvent,Mouse.LostMouseCaptureEvent})
            style.Setters.Add(new EventSetter(ev,new MouseEventHandler(BarFeedback)) { HandledEventsToo=true });
        container.Resources[typeof(ScrollBar)]=style;
    }
    static void BarFeedback(object sender, MouseEventArgs e)
    {
        var bar=(ScrollBar)sender;
        GripState(bar,bar.IsMouseOver,bar.IsMouseCaptureWithin);
    }
    static void GripState(ScrollBar bar,bool over,bool grabbed)
    {
        if (bar.Template!=railTemplate) return;
        var track=bar.Template.FindName("PART_Track",bar) as Track;
        if (track==null || track.Thumb==null || track.Thumb.Template==null) return;
        var thumb=track.Thumb;
        var grip=thumb.Template.FindName("Grip",thumb) as Border;
        var rail=bar.Template.FindName("Rail",bar) as Border;
        if (grip==null || rail==null) return;
        int ms=grabbed ? 95 : over ? 155 : 240;
        Ease(grip, WidthProperty, grabbed ? 8 : over ? 6.5 : 4.5, ms);
        Ease(grip, OpacityProperty, grabbed ? 1 : over ? .86 : .64, ms);
        Ease(rail, OpacityProperty, grabbed ? .16 : over ? .11 : .065, ms);
    }
}
