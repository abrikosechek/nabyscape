using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace NabyScape;

// Opening lifts the closed content up out of the island and apart; closing flies it back.
// Snapshots do the travelling: the real elements change state at the same moment.
public sealed partial class OverlayWindow
{
    private readonly Canvas departing=new(){IsHitTestVisible=false,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top};
    private int departure;
    internal int DepartingCount=>departing.Children.Count;

    // Call before the opening state is applied. Does nothing unless the closed content is on screen.
    private bool DepartClosedContent()
    {
        if(expanded || peeking || !Motion.Enabled || !IsVisible || userHidden || IsTucked || PaintedHeight>app.Settings.Height+6 || compact.Opacity<.5 || compact.ActualWidth<1 || compact.Content is not Grid header)return false;
        ClearDeparted();header.RenderTransform=null;foreach(var child in header.Children.OfType<FrameworkElement>().Append(assistantCharacterHost))child.RenderTransform=null;
        if(departing.Parent==null){Panel.SetZIndex(departing,5);visuals.Children.Add(departing);}
        departing.Width=compact.ActualWidth;departing.Height=compact.ActualHeight;
        double half=compact.ActualWidth/2,rise=ClosedRise,ms=TravelMs;
        double dpi=VisualTreeHelper.GetDpi(this).DpiScaleX;
        var elements=header.Children.OfType<FrameworkElement>().ToList();
        if(assistantCharacterHost.Visibility==Visibility.Visible)elements.Add(assistantCharacterHost);
        int revision=departure;
        foreach(var element in elements)
        {
            if(Ghost(element,dpi) is not Image ghost)continue;
            double width=ghost.Width;var origin=new Point(Canvas.GetLeft(ghost),Canvas.GetTop(ghost));
            var move=new TranslateTransform();ghost.RenderTransform=move;departing.Children.Add(ghost);
            // The farther from the middle, the farther it drifts sideways.
            double drift=Drift(origin.X+width/2-half,half);
            var travel=new CubicEase{EasingMode=EasingMode.EaseOut};var time=TimeSpan.FromMilliseconds(ms);
            move.BeginAnimation(TranslateTransform.XProperty,new DoubleAnimation(0,drift,time){EasingFunction=travel});
            move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,-rise,time){EasingFunction=travel});
            var fade=new DoubleAnimation(ghost.Opacity,0,time){EasingFunction=new QuadraticEase{EasingMode=EasingMode.EaseIn}};
            fade.Completed+=(_,_)=>{if(revision==departure)departing.Children.Remove(ghost);};
            ghost.BeginAnimation(OpacityProperty,fade);
        }
        // The ghosts replace the originals at once, so nothing is drawn twice.
        if(departing.Children.Count==0)return false;
        compact.BeginAnimation(OpacityProperty,null);compact.Opacity=0;return true;
    }
    // A still copy of one closed-view element, placed where it is drawn now. Null when it is not on screen.
    private Image? Ghost(FrameworkElement element,double dpi)
    {
        double width=element.ActualWidth,height=element.ActualHeight;
        if(element.Visibility!=Visibility.Visible || element.Opacity<=0 || width<1 || height<1)return null;
        var origin=element.TransformToVisual(compact).Transform(new Point());
        var brush=new VisualBrush(element){Stretch=Stretch.Fill,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect((Point)VisualTreeHelper.GetOffset(element),new Size(width,height))};
        var drawing=new DrawingVisual();using(var context=drawing.RenderOpen())context.DrawRectangle(brush,null,new Rect(0,0,width,height));
        var bitmap=new RenderTargetBitmap((int)Math.Ceiling(width*dpi),(int)Math.Ceiling(height*dpi),96*dpi,96*dpi,PixelFormats.Pbgra32);bitmap.Render(drawing);bitmap.Freeze();
        var ghost=new Image{Source=bitmap,Width=width,Height=height};
        Canvas.SetLeft(ghost,origin.X);Canvas.SetTop(ghost,origin.Y);return ghost;
    }
    // Changes what the closed island shows without a jump: the old content lifts and fades, the new one rises into place.
    private void SwapClosedContent(Action apply)
    {
        if(expanded || peeking || !Motion.Enabled || !IsVisible || userHidden || IsTucked || compact.Opacity<.5 || compact.ActualWidth<1 || compact.Content is not Grid header){apply();return;}
        ClearDeparted();
        if(departing.Parent==null){Panel.SetZIndex(departing,5);visuals.Children.Add(departing);}
        departing.Width=compact.ActualWidth;departing.Height=compact.ActualHeight;
        double dpi=VisualTreeHelper.GetDpi(this).DpiScaleX;int revision=departure;
        var elements=header.Children.OfType<FrameworkElement>().ToList();elements.Add(assistantCharacterHost);
        foreach(var element in elements)
        {
            element.RenderTransform=null;
            if(Ghost(element,dpi) is not Image ghost)continue;
            var move=new TranslateTransform();ghost.RenderTransform=move;departing.Children.Add(ghost);
            move.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(0,-SwapDistance,TimeSpan.FromMilliseconds(SwapOut)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}});
            var fade=new DoubleAnimation(ghost.Opacity,0,TimeSpan.FromMilliseconds(SwapOut)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut}};
            fade.Completed+=(_,_)=>{if(revision==departure)departing.Children.Remove(ghost);};
            ghost.BeginAnimation(OpacityProperty,fade);
        }
        apply();
        var rise=new TranslateTransform();header.RenderTransform=rise;
        rise.BeginAnimation(TranslateTransform.YProperty,new DoubleAnimation(SwapDistance,0,TimeSpan.FromMilliseconds(SwapIn)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
        Motion.Appear(compact,SwapHold,SwapIn);Motion.Appear(assistantCharacterHost,SwapHold,SwapIn);
    }
    private const double SwapDistance=7,SwapOut=170,SwapHold=60,SwapIn=260;
    private double ClosedRise=>app.Settings.Height+6;
    private double TravelMs=>Math.Clamp(app.Settings.AnimationMs*.75,240,420);
    // The farther from the middle, the farther it drifts sideways.
    private static double Drift(double offset,double half)=>Math.Abs(offset)<6?0:Math.Sign(offset)*(8+18*Math.Min(1,Math.Abs(offset)/half));
    // The reverse trip: after closing, the real elements drop back in from above and draw together.
    private void ReturnClosedContent()
    {
        if(!Motion.Enabled || !IsVisible || userHidden || IsTucked || compact.Content is not Grid header)return;
        compact.UpdateLayout();
        if(compact.ActualWidth<1)return;
        double half=compact.ActualWidth/2;
        var elements=header.Children.OfType<FrameworkElement>().ToList();elements.Add(assistantCharacterHost);
        foreach(var element in elements)
        {
            element.RenderTransform=null;
            double drift=element.Visibility==Visibility.Visible && element.ActualWidth>=1?Drift(element.TransformToVisual(compact).Transform(new Point()).X+element.ActualWidth/2-half,half):0;
            var move=new TranslateTransform();element.RenderTransform=move;
            move.BeginAnimation(TranslateTransform.XProperty,Settle(drift));
            move.BeginAnimation(TranslateTransform.YProperty,Settle(-ClosedRise));
        }
        Motion.Appear(compact,ReturnHold,TravelMs*.6);Motion.Appear(assistantCharacterHost,ReturnHold,TravelMs*.6);
    }
    private const double ReturnHold=60;
    // Holds the start position while the island begins to shrink, then eases home.
    private DoubleAnimationUsingKeyFrames Settle(double from)
    {
        var animation=new DoubleAnimationUsingKeyFrames{FillBehavior=FillBehavior.Stop};
        animation.KeyFrames.Add(new DiscreteDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.Zero)));
        animation.KeyFrames.Add(new LinearDoubleKeyFrame(from,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ReturnHold))));
        animation.KeyFrames.Add(new EasingDoubleKeyFrame(0,KeyTime.FromTimeSpan(TimeSpan.FromMilliseconds(ReturnHold+TravelMs)),new CubicEase{EasingMode=EasingMode.EaseOut}));
        return animation;
    }
    // The arriving content rises from below as the old one leaves.
    private static void FlyIn(FrameworkElement element){Motion.Enter(element,ArrivalRise);Motion.Appear(element,ArrivalHold,ArrivalFade);}
    private const double ArrivalRise=16,ArrivalHold=60,ArrivalFade=220;
    private void ClearDeparted(){departure++;departing.Children.Clear();}
}
