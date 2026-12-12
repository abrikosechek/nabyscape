using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Imaging;

namespace NabyScape;

// When the island opens, the closed content floats up out of it and drifts apart.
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
        ClearDeparted();
        if(departing.Parent==null){Panel.SetZIndex(departing,5);visuals.Children.Add(departing);}
        departing.Width=compact.ActualWidth;departing.Height=compact.ActualHeight;
        double half=compact.ActualWidth/2,rise=app.Settings.Height+12,ms=Math.Clamp(app.Settings.AnimationMs*.55,170,340);
        double dpi=VisualTreeHelper.GetDpi(this).DpiScaleX;
        var elements=header.Children.OfType<FrameworkElement>().ToList();
        if(assistantCharacterHost.Visibility==Visibility.Visible)elements.Add(assistantCharacterHost);
        int revision=departure;
        foreach(var element in elements)
        {
            double width=element.ActualWidth,height=element.ActualHeight;
            if(element.Visibility!=Visibility.Visible || element.Opacity<=0 || width<1 || height<1)continue;
            var origin=element.TransformToVisual(compact).Transform(new Point());
            var brush=new VisualBrush(element){Stretch=Stretch.Fill,ViewboxUnits=BrushMappingMode.Absolute,Viewbox=new Rect((Point)VisualTreeHelper.GetOffset(element),new Size(width,height))};
            var drawing=new DrawingVisual();using(var context=drawing.RenderOpen())context.DrawRectangle(brush,null,new Rect(0,0,width,height));
            var bitmap=new RenderTargetBitmap((int)Math.Ceiling(width*dpi),(int)Math.Ceiling(height*dpi),96*dpi,96*dpi,PixelFormats.Pbgra32);bitmap.Render(drawing);bitmap.Freeze();
            var move=new TranslateTransform();var ghost=new Image{Source=bitmap,Width=width,Height=height,RenderTransform=move};
            Canvas.SetLeft(ghost,origin.X);Canvas.SetTop(ghost,origin.Y);departing.Children.Add(ghost);
            // The farther from the middle, the farther it drifts sideways.
            double offset=origin.X+width/2-half,drift=Math.Abs(offset)<6?0:Math.Sign(offset)*(12+24*Math.Min(1,Math.Abs(offset)/half));
            var travel=new ExponentialEase{Exponent=3,EasingMode=EasingMode.EaseOut};var time=TimeSpan.FromMilliseconds(ms);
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
    // The arriving content flies in from below, just as briskly.
    private static void FlyIn(FrameworkElement element){Motion.Enter(element,ArrivalRise);Motion.Appear(element,ArrivalHold,ArrivalFade);}
    private const double ArrivalRise=26,ArrivalHold=40,ArrivalFade=160;
    private void ClearDeparted(){departure++;departing.Children.Clear();}
}
