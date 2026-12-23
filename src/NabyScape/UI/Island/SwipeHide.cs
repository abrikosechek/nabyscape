using System;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace NabyScape;

// Floating island: dragging it up with the right button puts it beyond the screen edge, to reach what is
// behind it. It comes back on hover at the edge, or when another app that is not full screen takes over.
public sealed partial class OverlayWindow
{
    private const double SwipeDistance=10;
    private bool swipedAway,swipeGuard,swipeDragging;
    private double swipeStartY;
    private double swipeStartOffset;
    private IntPtr swipeWindow;
    private readonly DispatcherTimer swipeGuardTimer=new(){Interval=TimeSpan.FromMilliseconds(60)};

    private void InitializeSwipeHide()
    {
        // The right button belongs to the gesture, so nothing on the island opens a menu with it.
        AddHandler(ContextMenuOpeningEvent,new ContextMenuEventHandler((_,e)=>e.Handled=true),true);
        PreviewMouseRightButtonDown+=(_,e)=>
        {
            e.Handled=true;
            if(app.Settings.DockEdge!="Floating" || tucked || userHidden || dockEditing)return;
            var point=PointToScreen(e.GetPosition(this));
            swipeStartY=point.Y;swipeStartOffset=tuckSlide.Y;swipeDragging=root.CaptureMouse();
            if(swipeDragging){StopHoverTimers();tuckMotion.Dispose();}
        };
        PreviewMouseMove+=(_,e)=>
        {
            if(swipeDragging)tuckSlide.Y=swipeStartOffset+Math.Min(0,(PointToScreen(e.GetPosition(this)).Y-swipeStartY)/positionScale);
        };
        PreviewMouseRightButtonUp+=(_,e)=>
        {
            e.Handled=true;
            if(!swipeDragging)return;
            var point=PointToScreen(e.GetPosition(this));
            bool away=point.Y<swipeStartY &&
                ((swipeStartY-point.Y)/positionScale>=SwipeDistance || point.Y<=IslandScreen.Bounds.Top);
            EndSwipe(away);
        };
        root.LostMouseCapture+=(_,e)=>{if(swipeDragging && ReferenceEquals(e.OriginalSource,root))EndSwipe(false);};
        swipeGuardTimer.Tick+=(_,_)=>ReleaseSwipeGuard();
        Closed+=(_,_)=>swipeGuardTimer.Stop();
    }

    private void EndSwipe(bool away)
    {
        swipeDragging=false;root.ReleaseMouseCapture();
        if(!away){SlideTuck(OpenMs);if(!PointerInside() && (peeking || TuckRequested))leaveDelay.Start();return;}
        RememberExternalForeground();swipeWindow=lastExternalForeground;
        // The pointer is still on the edge it just threw the island over; hover counts again once it has left.
        swipedAway=true;swipeGuard=true;swipeGuardTimer.Start();
        if(expanded || peeking)Collapse();else ApplyEnvironmentTuck();
    }

    private void ReleaseSwipeGuard()
    {
        if(Native.CursorPoint(out var point))
        {
            var screen=IslandScreen;double scale=Native.Scale(screen),width=app.Settings.Width*scale;
            double left=screen.Bounds.Left+(screen.Bounds.Width-width)*app.Settings.Horizontal/100;
            if(point.X>=left && point.X<=left+width && point.Y<screen.Bounds.Top+(FloatGap+app.Settings.Height)*scale)return;
        }
        swipeGuard=false;swipeGuardTimer.Stop();
    }

    private void EndSwipedAway(){swipedAway=swipeGuard=false;swipeGuardTimer.Stop();}
}
