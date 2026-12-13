using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace NabyScape;

// A press anywhere on a slider eases the value to the pointer instead of stepping there page by page.
// The value itself moves, so whatever follows the slider follows along, and it arrives even after an early release.
internal static class SliderGlide
{
    // Time constant of the approach: most of the way in a tenth of a second, settled in about a third.
    private const double Ease=.055;
    public static readonly DependencyProperty EnabledProperty=DependencyProperty.RegisterAttached("Enabled",typeof(bool),typeof(SliderGlide),new PropertyMetadata(false,Changed));
    public static void SetEnabled(DependencyObject target,bool value)=>target.SetValue(EnabledProperty,value);
    public static bool GetEnabled(DependencyObject target)=>(bool)target.GetValue(EnabledProperty);
    private static readonly DependencyProperty GlideProperty=DependencyProperty.RegisterAttached("Glide",typeof(Glide),typeof(SliderGlide));
    private static readonly RoutedEvent SettledEvent=EventManager.RegisterRoutedEvent("Settled",RoutingStrategy.Direct,typeof(RoutedEventHandler),typeof(SliderGlide));

    // True while the value is still travelling: it must not be refreshed or committed yet.
    internal static bool IsActive(Slider slider)=>slider.GetValue(GlideProperty) is Glide{Running:true};
    // Raised when a travelling value arrives, which may be after the button was released.
    internal static void OnSettled(Slider slider,Action action)=>slider.AddHandler(SettledEvent,new RoutedEventHandler((_,_)=>action()));

    private static void Changed(DependencyObject d,DependencyPropertyChangedEventArgs e)
    {
        if(e.NewValue is not true || d is not Slider slider || slider.GetValue(GlideProperty)!=null)return;
        var glide=new Glide(slider);slider.SetValue(GlideProperty,glide);
        slider.PreviewMouseLeftButtonDown+=(_,args)=>glide.Press(args);
        slider.PreviewMouseMove+=(_,args)=>glide.Move(args);
        slider.PreviewMouseLeftButtonUp+=(_,_)=>glide.Release();
        slider.LostMouseCapture+=(_,_)=>glide.Holding=false;
        // The keyboard takes over from a travelling value.
        slider.PreviewKeyDown+=(_,args)=>{if(args.Key is Key.Left or Key.Right or Key.Up or Key.Down or Key.PageUp or Key.PageDown or Key.Home or Key.End)glide.Stop();};
    }

    private sealed class Glide
    {
        private readonly Slider slider;
        private readonly Stopwatch clock=new();
        private Track? track;
        private double position,target;
        internal bool Holding,Running;
        internal Glide(Slider slider)=>this.slider=slider;

        internal void Press(MouseButtonEventArgs e)
        {
            if(!slider.IsEnabled)return;
            slider.ApplyTemplate();
            track=slider.Template?.FindName("PART_Track",slider) as Track;
            if(track?.Thumb==null)return;
            // The thumb keeps its native one-to-one drag.
            if(track.Thumb.IsMouseOver){Stop();return;}
            e.Handled=true;
            if(slider.Focusable)slider.Focus();
            target=ValueAt(e);Holding=slider.CaptureMouse();
            if(!Motion.Enabled){Stop();Apply(target);return;}
            if(Running)return;
            position=slider.Value;Running=true;clock.Restart();CompositionTarget.Rendering+=Step;
        }

        internal void Move(MouseEventArgs e)
        {
            if(!Holding || e.LeftButton!=MouseButtonState.Pressed)return;
            target=ValueAt(e);
            // Once caught up, the value stays under the pointer.
            if(!Running)Apply(target);
        }

        internal void Release()
        {
            if(!Holding)return;
            Holding=false;slider.ReleaseMouseCapture();
        }

        private double ValueAt(MouseEventArgs e)
        {
            // Measured from the track, not from the thumb: the thumb lags a layout pass behind a moving value.
            double thumb=track!.Thumb.ActualWidth,length=track.ActualWidth-thumb;
            if(length<=0)return slider.Value;
            double ratio=Math.Clamp((e.GetPosition(track).X-thumb/2)/length,0,1);
            if(track.IsDirectionReversed)ratio=1-ratio;
            return slider.Minimum+ratio*(slider.Maximum-slider.Minimum);
        }

        private void Apply(double value)
        {
            if(slider.IsSnapToTickEnabled && slider.TickFrequency>0)value=slider.Minimum+Math.Round((value-slider.Minimum)/slider.TickFrequency)*slider.TickFrequency;
            slider.SetCurrentValue(RangeBase.ValueProperty,Math.Clamp(value,slider.Minimum,slider.Maximum));
        }

        private void Step(object? sender,EventArgs e)
        {
            if(!slider.IsEnabled){Stop();return;}
            double seconds=clock.Elapsed.TotalSeconds;clock.Restart();
            position+=(target-position)*(1-Math.Exp(-seconds/Ease));
            bool arrived=Math.Abs(target-position)<=(slider.Maximum-slider.Minimum)*.002;
            Apply(arrived?target:position);
            if(arrived)Stop();
        }

        internal void Stop()
        {
            if(!Running)return;
            Running=false;CompositionTarget.Rendering-=Step;
            slider.RaiseEvent(new RoutedEventArgs(SettledEvent));
        }
    }
}
