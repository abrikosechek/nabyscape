using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media.Animation;

namespace NabyScape;

// The brightness page of the open island: the level of the display the island is on, with a slider.
public sealed partial class OverlayWindow
{
    private Slider? peekBrightness;
    private TextBlock peekBrightnessValue=null!,peekBrightnessDetail=null!;
    private string brightnessDevice="";
    private System.Drawing.Rectangle brightnessBounds;
    // The slider is moving on its own (reading or easing), so nothing is written back to the display.
    private bool brightnessSync,brightnessEasing;
    private bool BrightnessControlOnScreen=>!expanded && peeking && !assistantPeeking && !noticeShowing && peekDetailed && peekId=="brightness";

    private FrameworkElement BuildPeekBrightness()
    {
        TextBlock Centered(double size,System.Windows.Media.Brush? color=null)
        {var text=UI.Text("",size,color);text.HorizontalAlignment=HorizontalAlignment.Center;text.TextAlignment=TextAlignment.Center;return text;}
        var body=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        var value=peekBrightnessValue=Centered(46);value.FontWeight=FontWeights.Medium;value.Text="—";Typography.SetNumeralAlignment(value,FontNumeralAlignment.Tabular);
        var detail=peekBrightnessDetail=Centered(12,UI.Muted);detail.Text="Screen brightness";
        var slider=peekBrightness=new Slider{Minimum=0,Maximum=100,Height=28,Margin=new(0,8,0,0),IsEnabled=false};UI.Named(slider,"Screen brightness");
        slider.ValueChanged+=(_,_)=>
        {
            value.Text=$"{slider.Value:0}%";
            if(!brightnessSync && !brightnessEasing && !DiagnosticRun)DisplayBrightness.Set(brightnessDevice,brightnessBounds,(int)Math.Round(slider.Value));
        };
        // A grab takes over from a running animation.
        slider.PreviewMouseLeftButtonDown+=(_,_)=>StopBrightnessEasing();slider.PreviewKeyDown+=(_,_)=>StopBrightnessEasing();
        body.Children.Add(value);body.Children.Add(detail);body.Children.Add(slider);
        return PeekPageGrid(PeekHeader(PeekName("brightness")),body);
    }

    // Read again on every visit: the monitor's own buttons and Windows can change the level meanwhile.
    private async void RefreshPeekBrightness()
    {
        if(peekBrightness==null)return;
        var screen=IslandScreen;brightnessDevice=screen.DeviceName;brightnessBounds=screen.Bounds;
        if(DisplayBrightness.Last(brightnessDevice) is int last)ShowPeekBrightness(last);
        string device=brightnessDevice;
        int? level=DiagnosticRun?70:await DisplayBrightness.ReadAsync(device,brightnessBounds);
        if(device!=brightnessDevice)return;
        if(level is int read){ShowPeekBrightness(read);return;}
        StopBrightnessEasing();peekBrightness.IsEnabled=false;brightnessSync=true;peekBrightness.Value=0;brightnessSync=false;
        peekBrightnessValue.Text="—";Motion.Text(peekBrightnessDetail,"Not supported by this display");
    }

    private void ShowPeekBrightness(int level)
    {
        var slider=peekBrightness!;
        // Never pull the thumb out of the hand that drags it.
        if(slider.IsMouseCaptureWithin || SliderGlide.IsActive(slider))return;
        double from=slider.Value;StopBrightnessEasing();
        slider.IsEnabled=true;Motion.Text(peekBrightnessDetail,"Screen brightness");
        brightnessSync=true;slider.Value=level;brightnessSync=false;
        peekBrightnessValue.Text=$"{level}%";
        if(!Motion.Enabled || Math.Abs(from-level)<.5)return;
        var ease=new DoubleAnimation(from,level,TimeSpan.FromMilliseconds(260)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop};
        ease.Completed+=(_,_)=>brightnessEasing=false;
        brightnessEasing=true;slider.BeginAnimation(RangeBase.ValueProperty,ease);
    }

    private void StopBrightnessEasing()
    {
        if(!brightnessEasing)return;
        // Removing the animation returns the slider to its target while the flag still blocks writes.
        peekBrightness!.BeginAnimation(RangeBase.ValueProperty,null);brightnessEasing=false;
    }
}
