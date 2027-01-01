using System;
using System.Windows;
using System.Windows.Media;

namespace NabyScape;

internal static class AutoTuckPolicy
{
    internal const double EdgeHeight=6;
    // A small floating offset lives inside the window, which stays at the screen edge: the island slides
    // in from beyond the display instead of from a clip line, and the gap above it still takes hover.
    internal const double MaxFloatGap=64;
    internal static double FloatGap(Settings s)=>s.DockEdge=="Floating" && s.Top>0 && s.Top<=MaxFloatGap?s.Top:0;
    internal static double Offset(double compactHeight,double edge=EdgeHeight)=>-Math.Max(0,compactHeight-Math.Clamp(edge,0,12));
    internal static bool ShouldTuck(bool requested,bool manuallyHidden,bool expanded,bool peeking,bool engaged)=>requested && !manuallyHidden && !engaged;
    internal static bool CanHover(bool manuallyHidden,bool requested,bool tucked)=>!manuallyHidden && requested && tucked;
}

public sealed partial class OverlayWindow
{
    private readonly TranslateTransform tuckSlide=new();
    private readonly SurfaceMotion tuckMotion=new();
    private double tuckDestination,tuckDestinationX;
    internal bool TuckMoving=>tuckMotion.Active;
    private bool tucked,tuckPreview,manualTuck;
    // From the open view the island folds back into its pill first, then leaves the screen.
    private System.Windows.Threading.DispatcherTimer? tuckWait;
    private void SlideTuck(double milliseconds)
    {tuckMotion.Go(tuckSlide,TranslateTransform.YProperty,tuckDestination,milliseconds);tuckMotion.Go(tuckSlide,TranslateTransform.XProperty,tuckDestinationX,milliseconds);}
    private void SlideTuckAfterFold()
    {
        if(tuckWait==null){tuckWait=new();tuckWait.Tick+=(_,_)=>{tuckWait!.Stop();if(tucked)SlideTuck(app.Settings.AnimationMs);};}
        tuckWait.Stop();tuckWait.Interval=TimeSpan.FromMilliseconds(app.Settings.AnimationMs*.8);tuckWait.Start();
    }
    private double FloatGap=>AutoTuckPolicy.FloatGap(app.Settings);
    // Barely opaque, so the layered window receives the pointer above the floating island.
    private readonly System.Windows.Controls.Border gapCatcher=new(){Background=new SolidColorBrush(Color.FromArgb(1,0,0,0)),HorizontalAlignment=HorizontalAlignment.Left,VerticalAlignment=VerticalAlignment.Top,Visibility=Visibility.Collapsed};
    private void UpdateFloatGap()
    {
        double gap=FloatGap;var bounds=surface.Contour.Bounds;
        if(gap<=0 || bounds.IsEmpty){gapCatcher.Visibility=Visibility.Collapsed;return;}
        gapCatcher.Visibility=Visibility.Visible;gapCatcher.Width=bounds.Width;gapCatcher.Height=gap;gapCatcher.Margin=new(bounds.Left,-gap,0,0);
    }
    private bool InFloatGap(Point point)
    {
        if(tucked || FloatGap<=0)return false;var bounds=surface.Contour.Bounds;
        return !bounds.IsEmpty && point.Y>=0 && point.Y<=tuckSlide.Y+bounds.Top+1 && point.X>=tuckSlide.X+bounds.Left && point.X<=tuckSlide.X+bounds.Right;
    }
    private bool TuckRequested=>manualTuck || !feedbackUntuck && (app.Settings.AlwaysTucked || environmentHidden || swipedAway);
    internal bool ManualTuck=>manualTuck;
    internal void FlushPreferenceEditors()
    {noteSave.Stop();utilityMutating=true;try{if(!app.Productivity.Save())throw new System.IO.IOException("Pending editor changes could not be saved.");}finally{utilityMutating=false;}}
    public void ToggleTuck()
    {
        manualTuck=!manualTuck;
        if(userHidden)return;
        Collapse();if(manualTuck){SetTucked(true);Position();}else{SetTucked(false);CheckEnvironment();}
    }
    internal bool IsTucked=>tucked;
    internal double TuckOffset=>tuckSlide.Y;
    // Coordinates are local to the HWND, including the content translation and its clip.
    internal Geometry VisibleContour
    {
        get
        {
            var translated=surface.Contour.Clone();translated.Transform=new TranslateTransform(tuckSlide.X,tuckSlide.Y);
            return Geometry.Combine(translated,dockBoundary,GeometryCombineMode.Intersect,null);
        }
    }
    internal Rect VisibleBounds=>VisibleContour.Bounds;
    internal bool VisiblePoint(Point point)=>point.X>=0 && point.Y>=0 && point.X<ActualWidth && point.Y<ActualHeight && dockBoundary.FillContains(point) && (surface.Contour.FillContains(new Point(point.X-tuckSlide.X,point.Y-tuckSlide.Y)) || InFloatGap(point));
    private void ApplyEnvironmentTuck(){if(TuckRequested && !userHidden && !expanded && !peeking)SetTucked(true);else if(!TuckRequested)SetTucked(false);}
    private void SetTucked(bool value)
    {
        bool changed=tucked!=value;tucked=value;ConfigureDisplayFollow();UpdateAmbientMotion();System.Windows.Controls.ToolTipService.SetIsEnabled(compact,!value);
        double destination=value?0:FloatGap,destinationX=0;
        if(value)
        {
            if(app.Settings.DockEdge is "Left" or "Right")destinationX=(app.Settings.Width-app.Settings.TuckEdge)*(app.Settings.DockEdge=="Left"?-1:1);
            else destination=AutoTuckPolicy.Offset(app.Settings.Height,app.Settings.TuckEdge)*(app.Settings.DockEdge=="Bottom"?-1:1);
        }
        // Manual hide must cancel an in-flight reveal even when its destination is already zero.
        if(userHidden){tuckWait?.Stop();tuckDestination=destination;tuckDestinationX=destinationX;tuckMotion.Dispose();tuckSlide.X=destinationX;tuckSlide.Y=destination;return;}
        if(!changed && Math.Abs(destination-tuckDestination)<.001 && Math.Abs(destinationX-tuckDestinationX)<.001 && (Motion.Enabled || !tuckMotion.Active))return;
        tuckDestination=destination;tuckDestinationX=destinationX;tuckWait?.Stop();
        // Leaving from the open view travels as gently as opening does.
        bool fromOpen=value && PaintedHeight>app.Settings.Height+6;
        if(value && changed)
        {
            // Contract and translate from the current display state, including a rapid reversal.
            double shrink=app.Settings.AnimationMs;
            motion.Go(surface,IslandSurface.SurfaceWidthProperty,app.Settings.Width,shrink);
            motion.Go(surface,IslandSurface.SurfaceHeightProperty,app.Settings.Height,shrink);
            motion.Go(surface,IslandSurface.GlassLiftProperty,0,shrink);
            // Collapse has already started the content transition; restarting or resetting it here would cut it.
            peekPanel.IsHitTestVisible=scroll.IsHitTestVisible=false;compact.IsHitTestVisible=true;
            motion.OnComplete(()=>{if(expanded || peeking)return;scroll.Visibility=peekPanel.Visibility=Visibility.Collapsed;SyncAssistantVisibility();});
            InvalidateSystemMonitor();StopLiveRendering();liveTick.Stop();ClearFeedback();
        }
        if(!Motion.Enabled){tuckMotion.Dispose();tuckSlide.X=destinationX;tuckSlide.Y=destination;}
        else if(fromOpen)SlideTuckAfterFold();
        else SlideTuck(value?app.Settings.AnimationMs:OpenMs);
        if(changed && !value)ConfigureLiveActivity();
        if(changed && !value)RefreshIdleDock();
    }
    // A hidden island waits for the pointer to stay at its edge, so passing by on the way to a tab or a title
    // bar does not open it. A click on the sliver still opens at once.
    private readonly System.Windows.Threading.DispatcherTimer tuckDwell=new(){Interval=TimeSpan.FromMilliseconds(50)};
    private long tuckDwellStart;
    private void HoverTuckedEdge()
    {
        if(tuckDwell.IsEnabled || swipeGuard || !AutoTuckPolicy.CanHover(userHidden,TuckRequested,tucked))return;
        if(app.Settings.TuckHoverDelayMs<=0){RevealTuckedPreview();return;}
        tuckDwellStart=Environment.TickCount64;tuckDwell.Start();
    }
    private void TuckDwellTick()
    {
        if(swipeGuard || !AutoTuckPolicy.CanHover(userHidden,TuckRequested,tucked) || !(PointerInside() || HiddenEdgeHit())){tuckDwell.Stop();return;}
        if(Environment.TickCount64-tuckDwellStart<app.Settings.TuckHoverDelayMs)return;
        tuckDwell.Stop();RevealTuckedPreview();
    }
    internal void RevealTuckedPreview()
    {
        if(swipeGuard || !AutoTuckPolicy.CanHover(userHidden,TuckRequested,tucked))return;
        EndSwipedAway();
        SetTucked(false);Position();tuckPreview=true;
        try{PreviewActivity();}finally{tuckPreview=false;}
    }
}

internal static class AutoTuckTests
{
    internal static void Run(Action<string,bool> test)
    {
        test("Automatic tuck leaves six DIP at the display edge",AutoTuckPolicy.Offset(44)==-38 && AutoTuckPolicy.Offset(28)==-22 && AutoTuckPolicy.Offset(72)==-66);
        test("Short surfaces are never moved below the edge",AutoTuckPolicy.Offset(2)==0);
        foreach(bool expanded in new[]{false,true})foreach(bool preview in new[]{false,true})
        {
            test($"Inactive automatic state tucks {expanded}/{preview}",AutoTuckPolicy.ShouldTuck(true,false,expanded,preview,false));
            test($"Pointer or interaction retains revealed state {expanded}/{preview}",!AutoTuckPolicy.ShouldTuck(true,false,expanded,preview,true));
        }
        test("Manual hide cannot become an automatic tuck",!AutoTuckPolicy.ShouldTuck(true,true,false,false,false) && !AutoTuckPolicy.CanHover(true,true,true));
        test("Ending automatic suppression restores the normal state",!AutoTuckPolicy.ShouldTuck(false,false,false,false,false) && !AutoTuckPolicy.CanHover(false,false,true));
        var work=new System.Drawing.Rectangle(0,0,1920,1032);
        test("A window filling the work area counts as maximized",Native.CoversArea(new Native.Rect{Left=0,Top=0,Right=1920,Bottom=1032},work,2) && Native.CoversArea(new Native.Rect{Left=1,Top=-1,Right=1919,Bottom=1033},work,2));
        test("Snapped halves and floating windows are not maximized",!Native.CoversArea(new Native.Rect{Left=0,Top=0,Right=960,Bottom=1032},work,2) && !Native.CoversArea(new Native.Rect{Left=40,Top=40,Right=1880,Bottom=1000},work,2));
        test("Only a tucked automatic edge can reveal a hover",AutoTuckPolicy.CanHover(false,true,true) && !AutoTuckPolicy.CanHover(false,true,false));
        foreach(bool notch in new[]{false,true})
        {
            var contour=IslandGeometry.Create(300,44,22,notch);contour=contour.Clone();contour.Transform=new TranslateTransform(0,AutoTuckPolicy.Offset(44));
            var visible=Geometry.Combine(contour,new RectangleGeometry(new Rect(0,0,300,400)),GeometryCombineMode.Intersect,null);
            test($"Translated contour retains a narrow clickable center {notch}",visible.FillContains(new Point(150,2)) && !visible.FillContains(new Point(150,8)) && !visible.FillContains(new Point(1,2)) && Math.Abs(visible.Bounds.Height-6)<.01);
        }
    }
}
