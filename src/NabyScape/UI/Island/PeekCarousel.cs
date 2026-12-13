using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;

namespace NabyScape;

public sealed partial class OverlayWindow
{
    private double PeekExpandedHeight=>app.Settings.HoverHeight;
    // A new track announces itself with the cover row only; hovering opens the full view.
    private const double PeekCompactHeight=108;
    private double PeekHeight=>peekDetailed?PeekExpandedHeight:PeekCompactHeight;
    private bool CompactAutoPreview=>automaticPreview && PeekAlias(previewKind)=="media" && PeekPages().Contains("media");
    private double PeekSurfaceWidth=>Math.Min(app.Settings.HoverWidth,IslandScreen.WorkingArea.Width/Native.Scale(IslandScreen)-24);
    private double WindowHostWidth {get{double scale=Native.Scale(IslandScreen);return Math.Ceiling(Math.Max(Math.Max(expandedWidth,app.Settings.Width),PeekSurfaceWidth)*scale)/scale;}}
    private double PeekWidth=>PeekSurfaceWidth-64;
    private readonly Grid peekMedia=new(),peekViewport=new(){ClipToBounds=true,Height=124,Background=Brushes.Transparent};
    private readonly Dictionary<string,FrameworkElement> peekViews=new();
    private readonly Dictionary<string,TranslateTransform> peekMoves=new();
    private readonly Dictionary<string,Button> peekDots=new();
    // One entry per dial: the page it sits on and the countdown it shows.
    private readonly List<(string page,string id,TextBlock time,TextBlock detail,Button toggle,ProgressBar progress,FrameworkElement column)> peekClocks=new();
    private readonly TextBlock peekEventTitle=UI.Text("",16),peekEventTime=UI.Text("",11,UI.Muted),peekShelfName=UI.Text("",14),peekShelfCount=UI.Text("",11,UI.Muted);
    private TextBox peekNote=null!;
    private Button peekPrevious=null!,peekNext=null!,peekJoin=null!,peekShelfFile=null!,peekMute=null!,peekTrackPrevious=null!,peekTrackNext=null!,peekOutput=null!;
    private Slider peekVolume=null!;
    private string peekId="media";
    private StackPanel peekDotStrip=null!;
    private Point? peekDown;
    private bool peekDragging,peekTouching,peekTouchBlocked;
    private double peekOffset,peekDragOrigin;
    private readonly PeekWheelAccumulator peekWheel=new();
    private Grid peekFooter=null!;
    private bool peekSuppressClick;
    internal bool PeekDetailed=>peekDetailed;
    internal Rect PeekContentBounds=>new((ActualWidth-PeekWidth)/2,peekPanel.Margin.Top,PeekWidth,peekPanel.Height);
    private CalendarEvent? peekEvent;
    private string? peekFilePath;
    private string? peekShelfArtPath;
    private readonly Image peekShelfArt=new(){Width=44,Height=44,Stretch=Stretch.Uniform,Margin=new(0,0,12,0),Visibility=Visibility.Collapsed};
    private bool PeekInteractionActive=>OwnedPopupOpen || dockEditing || peekDragging || peekTouching || peekSeeking || (IsMouseCaptureWithin && Mouse.LeftButton==MouseButtonState.Pressed) || peekNote?.IsKeyboardFocusWithin==true;
    internal string PeekPage=>peekId;
    internal string[] HoverDeckIds=>PeekPages();
    internal bool PeekTabSafe=>peekViews.Where(pair=>pair.Key!=peekId).All(pair=>KeyboardNavigation.GetTabNavigation(pair.Value)==KeyboardNavigationMode.None);
    internal bool PeekMoving=>peekMoves.Values.Any(move=>move.HasAnimatedProperties);
    private string[]? hoverDeckCache;
    private void InvalidateHoverDeck(){hoverDeckCache=null;if(peekInitialized && peeking && !assistantPeeking){PreparePeekDeck();UpdatePeek();}}
    private string[] PeekPages()
    {
        var ids=hoverDeckCache??=HoverPagePolicy.Pages(app.Settings);

        if((fileDragActive || shelfDropBrowsing) && !ids.Contains("files"))ids=ids.Append("files").ToArray();
        // Timer and focus share one page with two dials.
        if(ids.Contains("timer") && ids.Contains("focus"))ids=ids.Where(id=>id!="focus").ToArray();
        return ids;
    }
    private string PeekAlias(string id){var ids=PeekPages();return id is "focus" or "timer" && !ids.Contains(id)?ids.FirstOrDefault(page=>page is "timer" or "focus")??id:id;}
    private string PeekName(string id)=>id is "timer" or "focus" && HoverPagePolicy.Pages(app.Settings) is var pages && pages.Contains("timer") && pages.Contains("focus")?"Timer & focus":id=="media"?"Music":Settings.Names.GetValueOrDefault(id)??id;
    private bool peekInitialized;
    private void EnsurePeekDeck(){if(peekInitialized)return;peekInitialized=true;InitializePeekDeck();}
    private void InitializePeekDeck()
    {
        app.SettingsChanged+=InvalidateHoverDeck;
        peekPanel.HorizontalAlignment=HorizontalAlignment.Center;peekPanel.VerticalAlignment=VerticalAlignment.Top;peekPanel.Width=PeekWidth;peekPanel.Height=148;peekPanel.Margin=new(0,20,0,0);peekPanel.Visibility=Visibility.Collapsed;
        peekPanel.RowDefinitions.Add(new(){Height=new GridLength(124)});peekPanel.RowDefinitions.Add(new(){Height=new GridLength(24)});peekPanel.Children.Add(peekViewport);
        peekMedia.Height=124;peekMedia.Width=PeekWidth;peekMedia.Visibility=Visibility.Visible;peekMedia.RowDefinitions.Add(new(){Height=new GridLength(40)});peekMedia.RowDefinitions[0].Height=new(1,GridUnitType.Star);peekMedia.RowDefinitions[1].Height=peekMedia.RowDefinitions[2].Height=new(22);
        var controls=new Grid{Margin=new(0,2,0,0)};controls.ColumnDefinitions.Add(new(){Width=new GridLength(34)});controls.ColumnDefinitions.Add(new(){Width=new GridLength(34)});controls.ColumnDefinitions.Add(new(){Width=new GridLength(34)});controls.ColumnDefinitions.Add(new());controls.ColumnDefinitions.Add(new(){Width=new GridLength(28)});
        controls.ColumnDefinitions.Add(new(){Width=new GridLength(28)});
        var previous=PeekIcon("previous","Previous track in preview",()=>_=app.Media.Command("previous"));var next=PeekIcon("next","Next track in preview",()=>_=app.Media.Command("next"));var mute=PeekIcon("volume","Mute preview audio",()=>{app.Audio.ToggleMute();app.Audio.Read();Update();});var output=PeekIcon("chevron","Choose preview audio output",OpenAudioMenu);
        peekTrackPrevious=previous;peekTrackNext=next;peekMute=mute;peekOutput=output;controls.Children.Add(previous);Grid.SetColumn(next,1);controls.Children.Add(next);Grid.SetColumn(mute,2);controls.Children.Add(mute);
        peekVolume=new Slider{Minimum=0,Maximum=100,Height=26,Margin=new(7,0,9,0),VerticalAlignment=VerticalAlignment.Center};UI.Named(peekVolume,"Preview volume");peekVolume.ValueChanged+=(_,_)=>{if(!updating){app.Audio.SetVolume(peekVolume.Value/100);}};Grid.SetColumn(peekVolume,3);controls.Children.Add(peekVolume);Grid.SetColumn(output,4);controls.Children.Add(output);var mixerButton=PeekIcon("mixer","Open mixer from preview",OpenMixer);Grid.SetColumn(mixerButton,5);controls.Children.Add(mixerButton);Grid.SetRow(controls,3);Grid.SetColumnSpan(controls,3);peekMedia.Children.Add(controls);AddPeekView("media",peekMedia);
        var footer=new Grid{Margin=new(0,2,0,0)};peekFooter=footer;footer.ColumnDefinitions.Add(new(){Width=new GridLength(52)});footer.ColumnDefinitions.Add(new());footer.ColumnDefinitions.Add(new(){Width=new GridLength(74)});footer.ColumnDefinitions.Add(new(){Width=new GridLength(34)});Grid.SetColumn(assistantFooterButton,3);footer.Children.Add(assistantFooterButton);
        var dots=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};peekDotStrip=dots;Grid.SetColumn(dots,1);footer.Children.Add(dots);
        foreach(var id in HoverPagePolicy.Ids)
        {
            var dot=PlainPeekButton("Show "+PeekName(id)+" preview",()=>SelectPeek(id));dot.Width=22;dot.Height=22;dot.Padding=new(0);dot.ToolTip=PeekName(id);var glyph=PageIcons.Create(id,12);glyph.Opacity=.38;dot.Content=glyph;peekDots[id]=dot;dots.Children.Add(dot);
        }
        var arrows=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Left};peekPrevious=PeekArrow(false,()=>NavigatePeek(-1));peekNext=PeekArrow(true,()=>NavigatePeek(1));arrows.Children.Add(peekPrevious);arrows.Children.Add(peekNext);Grid.SetColumn(arrows,0);footer.Children.Add(arrows);var detachTools=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Right};
        var handle=new Thumb{Width=18,Height=22,Cursor=Cursors.SizeAll,Background=Brushes.Transparent,ToolTip="Drag to detach this preview"};var grip=new FrameworkElementFactory(typeof(Border));grip.SetValue(WidthProperty,12d);grip.SetValue(HeightProperty,3d);grip.SetValue(Border.CornerRadiusProperty,new CornerRadius(1.5));grip.SetValue(Border.BackgroundProperty,UI.Brush("#8B8D94"));handle.Template=new ControlTemplate(typeof(Thumb)){VisualTree=grip};UI.Named(handle,"Drag preview out");Point detachStart=default;bool detached=false;handle.DragStarted+=(_,_)=>{detachStart=Mouse.GetPosition(this);detached=false;};handle.DragDelta+=(_,_)=>{if(!detached && (Mouse.GetPosition(this)-detachStart).Length>10){detached=true;var location=PointToScreen(Mouse.GetPosition(this));var kind=peekId;handle.CancelDrag();Collapse();app.Previews?.OpenAt(kind,location,true);}};detachTools.Children.Add(handle);
        var detach=PlainPeekButton("Detach preview",()=>{var location=PointToScreen(new Point((ActualWidth-PeekWidth)/2+24,app.Settings.Height+24));var kind=peekId;Collapse();app.Previews?.OpenAt(kind,location,false);});detach.Content="Detach";detach.FontSize=10;detach.Width=52;detachTools.Children.Add(detach);Grid.SetColumn(detachTools,2);footer.Children.Add(detachTools);detachTools.Tag="detach";
        Grid.SetRow(footer,1);peekPanel.Children.Add(footer);visuals.Children.Add(peekPanel);
        peekPanel.Focusable=true;peekPanel.PreviewMouseLeftButtonDown+=(_,e)=>{var source=e.OriginalSource as DependencyObject;if(!peeking || RangeAt(source)!=null)return;Activate();if(!PeekGestureBlocked(source))peekPanel.Focus();};
        peekViewport.PreviewTouchDown+=(_,e)=>peekTouchBlocked=PeekGestureBlocked(e.OriginalSource as DependencyObject);
        peekViewport.PreviewMouseLeftButtonDown+=(_,e)=>{if(PeekGestureBlocked(e.OriginalSource as DependencyObject))return;peekSuppressClick=false;peekDown=e.GetPosition(peekViewport);peekDragOrigin=peekMoves[peekId].X;};
        peekViewport.PreviewMouseMove+=(_,e)=>
        {
            if(!peekDown.HasValue || e.LeftButton!=MouseButtonState.Pressed)return;var delta=e.GetPosition(peekViewport)-peekDown.Value;
            if(!peekDragging){if(Math.Abs(delta.Y)>10 && Math.Abs(delta.Y)>Math.Abs(delta.X)){peekDown=null;return;}if(Math.Abs(delta.X)<8)return;peekDragging=true;peekSuppressClick=true;peekViewport.CaptureMouse();PromotePeek();}
            DragPeek(delta.X+peekDragOrigin);e.Handled=true;
        };
        peekViewport.PreviewMouseLeftButtonUp+=(_,e)=>{if(!peekDragging){peekDown=null;return;}double offset=peekOffset;peekDragging=false;peekDown=null;peekViewport.ReleaseMouseCapture();FinishPeekSwipe(offset);e.Handled=true;};
        peekViewport.LostMouseCapture+=(_,_)=>{if(peekDragging){peekDragging=false;peekDown=null;LayoutPeek(0,true);}};
        peekViewport.IsManipulationEnabled=true;
        peekViewport.ManipulationStarting+=(_,e)=>{if(peekTouchBlocked || PeekGestureBlocked(e.OriginalSource as DependencyObject)){e.Cancel();return;}peekTouching=true;peekSuppressClick=true;peekOffset=0;e.ManipulationContainer=peekViewport;e.Mode=ManipulationModes.TranslateX;PromotePeek();e.Handled=true;};
        peekViewport.ManipulationDelta+=(_,e)=>{if(peekTouching){DragPeek(e.CumulativeManipulation.Translation.X);e.Handled=true;}};
        peekViewport.ManipulationCompleted+=(_,e)=>{if(peekTouching){peekTouching=false;FinishPeekSwipe(peekOffset);e.Handled=true;}};
        // Two-state island: a click on a page only interacts with it (and pins the view); it no longer opens a larger panel.
        peekViewport.MouseLeftButtonUp+=(_,e)=>{if(peekSuppressClick){peekSuppressClick=false;e.Handled=true;return;}if(assistantPeeking && !PeekGestureBlocked(e.OriginalSource as DependencyObject)){OpenAssistant();e.Handled=true;}};
        PreviewKeyDown+=(_,e)=>{if(!peeking || assistantPeeking || Keyboard.FocusedElement is TextBox or Slider)return;if(e.Key is Key.Left or Key.Right){NavigatePeek(e.Key==Key.Right?1:-1);e.Handled=true;}};
    }
    internal static bool PeekGestureBlocked(DependencyObject? source)
    {
        for(var node=source;node!=null;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node))if(node is ButtonBase or TextBoxBase or Slider or PeekSeekStrip)return true;return false;
    }
    private Button PlainPeekButton(string name,Action action)
    {var button=UI.Button(name,action);button.Template=(ControlTemplate)FindResource("ToolRowTemplate");button.Background=Brushes.Transparent;button.BorderThickness=new(0);button.Padding=new(3);button.Margin=new(0);button.MinHeight=22;button.HorizontalContentAlignment=HorizontalAlignment.Center;button.MouseEnter+=(_,_)=>PeekButtonLight(button,.075);button.MouseLeave+=(_,_)=>PeekButtonLight(button,button.IsKeyboardFocusWithin?.075:0);button.GotKeyboardFocus+=(_,_)=>PeekButtonLight(button,.075);button.LostKeyboardFocus+=(_,_)=>PeekButtonLight(button,button.IsMouseOver?.075:0);return button;}
    private static void PeekButtonLight(Button button,double opacity){if(button.Template.FindName("RowLight",button) is Border light)Motion.Fade(light,opacity);}
    private Button PeekIcon(string icon,string name,Action action)
    {var button=PlainPeekButton(name,action);button.Content=Icons.Create(icon,14);button.Width=28;button.Height=28;button.ToolTip=name;return button;}
    private Button PeekArrow(bool right,Action action)
    {var button=PlainPeekButton(right?"Next preview":"Previous preview",action);button.Width=24;button.Height=22;button.Content=new System.Windows.Shapes.Path{Data=Geometry.Parse(right?"M1,1 L5,5 1,9":"M5,1 L1,5 5,9"),Stroke=UI.Brush("#BFC2CA"),StrokeThickness=1.3,Width=5,Height=9};button.ToolTip=right?"Next · drag left":"Previous · drag right";return button;}
    private void AddPeekView(string id,FrameworkElement view)
    {view.Width=PeekWidth;view.Height=124;view.Visibility=Visibility.Collapsed;var move=new TranslateTransform();view.RenderTransform=move;peekMoves[id]=move;peekViews[id]=view;peekViewport.Children.Add(view);}
    private void EnsurePeekView(string id)
    {
        if(peekViews.ContainsKey(id))return;
        if(id is "timer" or "focus")AddPeekClock(id);
        else
        {
            var view=id switch
            {
                "stopwatch"=>(FrameworkElement)new StopwatchView(app,glance:true),"calendar"=>BuildPeekCalendar(),"notes"=>BuildPeekNote(),"files"=>BuildPeekShelf(),"system"=>BuildPeekSystem(),"clips" or "tasks"=>BuildToolPeek(id),"brightness"=>BuildPeekBrightness(),_=>BuildExtraPeek(id)
            };
            AddPeekView(id,view);
        }
        // A newly visited page must receive the current safe bounds immediately,
        // including compact first-stage height, before its first layout/transition.
        ApplyPeekGeometry();
    }
    private void PreparePeekDeck()
    {
        EnsurePeekDeck();
        EndPeekGesture();var ids=PeekPages();if(ids.Length==0)return;
        peekPanel.Width=peekViewport.Width=PeekWidth;foreach(var view in peekViews.Values)view.Width=PeekWidth;ApplyPeekGeometry();detailDelay.Interval=TimeSpan.FromMilliseconds(app.Settings.HoverDetailDelayMs);
        if(automaticPreview && ids.Contains(PeekAlias(previewKind)))peekId=PeekAlias(previewKind);
        else if(!ids.Contains(peekId))peekId=ids[0];
        peekDotStrip.Children.Clear();foreach(var id in ids)if(peekDots.TryGetValue(id,out var dot))peekDotStrip.Children.Add(dot);
        LayoutPeek(0,false);UpdatePeekDeck();
        outside?.Dispose();outside=DiagnosticRun?null:new OutsideClick(this,Collapse,p=>surface.Contour.FillContains(p) || audioMenu?.IsOpen==true);
    }
    private void PinPeek()
    {if(!peeking || noticeShowing)return;peekPinned=true;leaveDelay.Stop();automaticPreview=false;activityDismiss.Stop();}
    private void PromotePeek()
    {if(!peeking || assistantPeeking)return;bool compact=!peekDetailed;detailDelay.Stop();peekDetailed=true;automaticPreview=false;activityDismiss.Stop();ApplyPeekGeometry();UpdateToolPeeks();motion.Go(surface,IslandSurface.SurfaceHeightProperty,PeekExpandedHeight,compact?OpenMs:app.Settings.AnimationMs);if(compact){RevealPeekDetails();motion.OnComplete(()=>{});}}
    // The cover row stays where it is; everything below it fades in while the island grows.
    private void RevealPeekDetails()
    {
        if(peekViews.TryGetValue("media",out var view) && view is Grid media)foreach(UIElement child in media.Children)if(Grid.GetRow((FrameworkElement)child)>0)Motion.Appear(child,70,260);
        Motion.Appear(peekFooter,130,260);
    }
    internal void SelectPeek(string id)
    {id=PeekAlias(id);if(noticeShowing || !peeking || assistantPeeking || !PeekPages().Contains(id))return;PromotePeek();var ids=PeekPages();int old=Array.IndexOf(ids,peekId),next=Array.IndexOf(ids,id);double start=(next-old)*PeekWidth;if(Math.Abs(next-old)>1){peekId=id;LayoutPeek(0,false);peekViews[id].Opacity=.65;Motion.Fade(peekViews[id],1,160);UpdatePeekDeck();return;}if(next==old){LayoutPeek(0,true);return;}peekId=id;LayoutPeek(start,false);UpdatePeekDeck();LayoutPeek(0,true);WakeLiveRendering();}
    internal void NavigatePeek(int direction)
    {var ids=PeekPages();int index=Array.IndexOf(ids,peekId);if(ids.Length>0)SelectPeek(ids[Math.Clamp(index+Math.Sign(direction),0,ids.Length-1)]);}
    private void LayoutPeek(double offset,bool animate)
    {
        var ids=PeekPages();int index=Array.IndexOf(ids,peekId);
        EnsurePeekView(peekId);
        int neighbor=index+(offset>0?-1:1);if(Math.Abs(offset)>.01 && neighbor>=0 && neighbor<ids.Length)EnsurePeekView(ids[neighbor]);
        foreach(var pair in peekViews)
        {
            int i=Array.IndexOf(ids,pair.Key);double x=(i-index)*PeekWidth+offset;pair.Value.Visibility=i>=0 && (Math.Abs(x)<PeekWidth-.1 || (animate && Math.Abs(peekMoves[pair.Key].X)<PeekWidth-.1))?Visibility.Visible:Visibility.Collapsed;pair.Value.IsHitTestVisible=pair.Key==peekId;KeyboardNavigation.SetTabNavigation(pair.Value,pair.Key==peekId?KeyboardNavigationMode.Continue:KeyboardNavigationMode.None);if(pair.Key!=peekId && pair.Value.IsKeyboardFocusWithin)peekPanel.Focus();
            if(animate && pair.Value.Visibility==Visibility.Visible)Motion.To(peekMoves[pair.Key],TranslateTransform.XProperty,x,300,0,()=>{if(pair.Key!=peekId)pair.Value.Visibility=Visibility.Collapsed;});else{peekMoves[pair.Key].BeginAnimation(TranslateTransform.XProperty,null);peekMoves[pair.Key].X=x;}
        }
        foreach(var pair in peekDots){pair.Value.Visibility=ids.Contains(pair.Key)?Visibility.Visible:Visibility.Collapsed;if(pair.Value.Content is FrameworkElement glyph)Motion.Fade(glyph,pair.Key==peekId?1:.38,180);}
        peekPrevious.IsEnabled=index>0;peekNext.IsEnabled=index<ids.Length-1;peekPrevious.Opacity=peekPrevious.IsEnabled?1:.25;peekNext.Opacity=peekNext.IsEnabled?1:.25;
    }
    internal void DragPeek(double distance)
    {var ids=PeekPages();int index=Array.IndexOf(ids,peekId);peekOffset=Math.Clamp(distance,-PeekWidth,PeekWidth);if((index==0 && distance>0)||(index==ids.Length-1 && distance<0))peekOffset*=.22;LayoutPeek(Motion.Enabled?peekOffset:0,false);}
    internal void FinishPeekSwipe(double offset)
    {var ids=PeekPages();int index=Array.IndexOf(ids,peekId);int next=Math.Clamp(index+(offset < -app.Settings.SwipeDistance?1:offset>app.Settings.SwipeDistance?-1:0),0,Math.Max(0,ids.Length-1));if(ids.Length==0)return;peekId=ids[next];LayoutPeek(offset+(next-index)*PeekWidth,false);UpdatePeekDeck();LayoutPeek(0,true);peekOffset=0;WakeLiveRendering();if(!DiagnosticRun && !PointerInside() && !PeekInteractionActive)leaveDelay.Start();}
    private void EndPeekGesture(){peekDown=null;peekDragging=peekTouching=false;peekOffset=0;peekWheel.Reset();if(peekViewport.IsMouseCaptured)peekViewport.ReleaseMouseCapture();}
    // Two-state island: the wheel only scrolls the active page; pages switch by swipe, arrows, dots or Ctrl+Tab.
    internal bool RoutePeekWheel(int delta,bool horizontal,DependencyObject? source)=>false;
    private bool RoutePeekWheelPaging(int delta,bool horizontal,DependencyObject? source)
    {
        if(!peeking || noticeShowing || assistantPeeking)return false;
        // Only the focused multiline editor keeps its native vertical scrolling.
        if(!VisibilityPolicy.CarouselOwnsWheel(peeking,horizontal,peekNote?.IsKeyboardFocusWithin==true,IsPeekNoteSource(source)))return false;
        int direction=peekWheel.Push(horizontal?delta:-delta,Environment.TickCount64);
        if(direction!=0)NavigatePeek(direction);
        return true;
    }
    private bool IsPeekNoteSource(DependencyObject? source)
    {for(var node=source;node!=null;node=node is Visual?VisualTreeHelper.GetParent(node):LogicalTreeHelper.GetParent(node))if(node==peekNote)return true;return false;}
    private void ApplyPeekGeometry()
    {
        if(assistantPeeking){LayoutAssistantPeek();return;}
        double height=PeekHeight;
        // The compact view keeps only the cover row: the seek strip, times and volume rows collapse.
        if(peekMedia.RowDefinitions.Count>3){peekMedia.RowDefinitions[1].Height=peekMedia.RowDefinitions[2].Height=new(peekDetailed?22:0);peekMedia.RowDefinitions[3].Height=new(peekDetailed?40:0);}
        var safe=PeekLayout.SafeBounds(PeekSurfaceWidth,height,app.Settings.Radius,surface.Notch);
        peekPanel.Width=peekViewport.Width=safe.Width;peekPanel.Height=safe.Height;
        peekPanel.Margin=new(0,safe.Top,0,0);
        // The open view fills its safe height (minus the footer) instead of a fixed 124 px strip.
        double contentHeight=peekDetailed?Math.Max(64,safe.Height-24):Math.Min(72,safe.Height);
        bool detachable=app.Settings.DetachablePreviews && peekId is "media" or "timer" or "focus" or "stopwatch" or "calendar" or "notes" or "files" or "system";peekFooter.ColumnDefinitions[2].Width=new(detachable?74:0);foreach(FrameworkElement child in peekFooter.Children)if(child.Tag as string=="detach")child.Visibility=detachable?Visibility.Visible:Visibility.Collapsed;
        foreach(var dot in peekDots.Values)dot.Width=Math.Min(22,Math.Max(12,(safe.Width-86-(app.Settings.DetachablePreviews?74:0))/Math.Max(1,PeekPages().Length)));peekViewport.Height=contentHeight;peekPanel.RowDefinitions[0].Height=new(contentHeight);
        peekPanel.RowDefinitions[1].Height=new(peekDetailed?24:0);peekFooter.Visibility=peekDetailed?Visibility.Visible:Visibility.Collapsed;
        foreach(var pair in peekViews)
        {
            pair.Value.Width=safe.Width;pair.Value.Height=contentHeight;
            if(pair.Value is Panel page)foreach(FrameworkElement child in page.Children)
            {
                if(pair.Key is "timer" or "focus")continue;
                bool primary=pair.Key=="media"?Grid.GetRow(child)==0:page.Children.IndexOf(child)<2;
                if(!primary){if(!peekDetailed)child.Visibility=Visibility.Hidden;else if(child.Visibility==Visibility.Hidden)child.Visibility=Visibility.Visible;}
            }
        }
        // Media metadata keeps a flexible title column even for very long tracks.
        peekTrackPrevious.Visibility=peekTrackNext.Visibility=Visibility.Visible;
        if(peekViews["media"] is Grid media && media.Children.OfType<Grid>().LastOrDefault() is Grid controls)
        {bool narrow=safe.Width<260;controls.ColumnDefinitions[0].Width=new(narrow?0:34);controls.ColumnDefinitions[1].Width=new(narrow?0:34);peekTrackPrevious.Visibility=peekTrackNext.Visibility=narrow?Visibility.Collapsed:Visibility.Visible;}
    }
    internal void OpenPeekPage()
    {
        if(assistantPeeking){OpenAssistant();return;}
        if(!HoverPagePolicy.Available(app.Settings,peekId))return;
        if(HoverPagePolicy.IsTool(peekId)){ShowTools(peekId);return;}
        OpenHoverPanel(peekId);
    }
    private Countdown PeekClock(string id)=>id=="timer"?app.Session.Timer:app.Session.Focus;
    private void TogglePeekClock(string id)
    {var clock=PeekClock(id);var now=DateTimeOffset.UtcNow;if(clock.Running)clock.Pause(now);else if(clock.Remaining(now)>0)clock.Resume(now);else clock.Start((id=="timer"?5:app.Settings.FocusMinutes)*60,now,id=="focus"?"work":"");app.SaveSession();}
    private void ExtendPeekClock(string id)
    {var clock=PeekClock(id);var now=DateTimeOffset.UtcNow;double remaining=clock.Remaining(now);if(remaining<=0)clock.Start(300,now,id=="focus"?"work":"");else{clock.DurationSeconds+=300;clock.RemainingSeconds=remaining+300;if(clock.Running)clock.Deadline=now.AddSeconds(remaining+300);}app.SaveSession();}
    private async System.Threading.Tasks.Task LoadPeekShelfArtwork(string path)
    {var target=new Image();await LoadShelfThumbnail(path,target);if(peekShelfArtPath==path)peekShelfArt.Source=target.Source;}
    private void UpdatePeekDeck()
    {
        UpdateAmbientMotion();
        if(peekVolume!=null && !peekVolume.IsMouseCaptureWithin && !peekVolume.IsKeyboardFocusWithin && !SliderGlide.IsActive(peekVolume)){bool previous=updating;updating=true;try{peekVolume.Value=app.Audio.Volume*100;}finally{updating=previous;}}
        peekMute.IsEnabled=peekOutput.IsEnabled=peekVolume!.IsEnabled=app.Audio.Available;Motion.Icon(peekMute,app.Audio.Muted?"muted":"volume",14);peekTrackPrevious.IsEnabled=app.Media.CanPrevious;peekTrackNext.IsEnabled=app.Media.CanNext;peekTrackPrevious.Opacity=peekTrackPrevious.IsEnabled?1:.3;peekTrackNext.Opacity=peekTrackNext.IsEnabled?1:.3;
        UpdateExtraPeek();UpdateToolPeeks();var now=DateTimeOffset.UtcNow;UpdatePeekSystem();
        var enabled=HoverPagePolicy.Pages(app.Settings);
        foreach(var fields in peekClocks.Where(dial=>dial.page==peekId)){var c=PeekClock(fields.id);bool shown=enabled.Contains(fields.id);fields.column.Visibility=shown?Visibility.Visible:Visibility.Collapsed;if(fields.column.Parent is Grid dials)dials.ColumnDefinitions[Grid.GetColumn(fields.column)].Width=new(shown?1:0,GridUnitType.Star);double remaining=c.Remaining(now);fields.time.Text=remaining>0?c.Display(now):Countdown.FormatSeconds((fields.id=="timer"?5:app.Settings.FocusMinutes)*60);fields.detail.Text=fields.id=="focus"?(c.Phase=="break"?"Break":"Focus"):"Timer";if(remaining>0 && !c.Running)fields.detail.Text+=" · paused";if(automaticPreview && previewKind==fields.id && activityTitle.Length>0){fields.detail.Text=activityTitle;fields.time.Text=remaining>0?c.Display(now):"00:00";}fields.progress.Value=remaining>0?c.Progress(now):0;Motion.Icon(fields.toggle,c.Running?"pause":"play",14);}
        if(peekViews.ContainsKey("calendar") && peekId=="calendar"){peekEvent=app.Calendar.Events.Where(e=>e.End>now).OrderBy(e=>e.Start).FirstOrDefault();peekEventTitle.Text=peekEvent?.Title??"No upcoming events";var day=peekEvent==null?DateTime.Now:peekEvent.Start.ToLocalTime().DateTime;peekEventDay.Text=day.Day.ToString();peekEventMonth.Text=day.ToString("ddd · MMM");peekEventTime.Text=peekEvent==null?DateTime.Now.ToString("ddd, d MMM"):peekEvent.Start<=now?"Now · until "+peekEvent.End.ToLocalTime().ToString("HH:mm"):peekEvent.Start.ToLocalTime().ToString("ddd, d MMM · HH:mm");peekJoin.Visibility=peekEvent?.MeetingUrl.Length>0?Visibility.Visible:Visibility.Collapsed;}
        if(peekId=="brightness")RefreshPeekBrightness();
        if(peekViews.ContainsKey("files") && peekId=="files"){var file=app.Productivity.Shelf.LastOrDefault();peekFilePath=file?.Exists==true?file.Path:null;if(peekShelfArtPath!=peekFilePath){peekShelfArtPath=peekFilePath;peekShelfArt.Source=null;peekShelfArt.Visibility=peekFilePath==null?Visibility.Collapsed:Visibility.Visible;if(peekFilePath!=null)_=LoadPeekShelfArtwork(peekFilePath);}peekShelfName.Text=file?.Name??"Drop files onto the notch";peekShelfName.HorizontalAlignment=file==null?HorizontalAlignment.Center:HorizontalAlignment.Left;peekShelfCount.Text=app.Productivity.Shelf.Count==0?"File shelf":$"{app.Productivity.Shelf.Count} staged · drag a file out";peekShelfFile.IsEnabled=peekFilePath!=null;}
    }
}
