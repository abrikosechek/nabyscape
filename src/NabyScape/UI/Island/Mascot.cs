using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace NabyScape;

// The Naby character: on the closed island and in the open view's bottom right corner.
public sealed partial class OverlayWindow
{
    private readonly Grid assistantCharacterHost=new();
    private readonly Border assistantHeaderSpace=new();
    private readonly AssistantOrb closedAssistant=new(){Width=32,Height=32,TrackPointerLocally=false};
    private readonly AssistantOrb footerAssistant=new(){Width=24,Height=24};
    private Button assistantFooterButton=null!;
    private Button assistantCharacterButton=null!;
    private Point? assistantLastPointer;
    private bool AssistantPointerTracking=>!DiagnosticRun && !userHidden && !IsTucked && !app.Settings.ReduceMotion && Motion.Enabled && closedAssistant.IsVisible;
    private void TrackAssistantPointer()
    {
        if(!AssistantPointerTracking){assistantLastPointer=null;ConfigureDisplayFollow();return;}
        if(!Native.CursorPoint(out var cursor))return;
        TrackAssistantPointerAt(new Point(cursor.X,cursor.Y));
    }
    private void TrackAssistantPointerAt(Point screenPoint)
    {
        if(assistantLastPointer==screenPoint)return;assistantLastPointer=screenPoint;
        if(!closedAssistant.IsVisible)return;
        var local=closedAssistant.PointFromScreen(screenPoint);
        closedAssistant.LookAt((local.X-closedAssistant.ActualWidth/2)/360,(local.Y-closedAssistant.ActualHeight/2)/280);
    }
    private bool AssistantCharacterAvailable=>app.Settings.IslandMascot;
    private bool AssistantSpotifyPlaying=>app.Media.Available && app.Media.Playing && (app.Media.Selected?.SourceAppUserModelId.Contains("Spotify",StringComparison.OrdinalIgnoreCase)==true);
    private void InitializeMascot(Grid header)
    {
        header.ColumnDefinitions.Add(new(){Width=GridLength.Auto});Grid.SetColumn(assistantHeaderSpace,5);header.Children.Add(assistantHeaderSpace);
        assistantCharacterHost.HorizontalAlignment=HorizontalAlignment.Center;assistantCharacterHost.VerticalAlignment=VerticalAlignment.Top;
        // It is only a character: a click makes it react and does nothing else.
        assistantCharacterButton=AssistantOrb.Launcher("Naby on the island",()=>{},closedAssistant);assistantCharacterButton.MinHeight=24;assistantCharacterButton.Margin=new(0,0,9,0);assistantCharacterButton.HorizontalAlignment=HorizontalAlignment.Right;assistantCharacterButton.VerticalAlignment=VerticalAlignment.Center;assistantCharacterButton.Cursor=null;
        React(assistantCharacterButton,closedAssistant);
        assistantCharacterHost.Children.Add(assistantCharacterButton);visuals.Children.Add(assistantCharacterHost);
        assistantFooterButton=AssistantOrb.Launcher("Naby",()=>{},footerAssistant);assistantFooterButton.Width=assistantFooterButton.Height=24;assistantFooterButton.MinHeight=0;assistantFooterButton.Margin=new(0);assistantFooterButton.HorizontalAlignment=HorizontalAlignment.Right;assistantFooterButton.VerticalAlignment=VerticalAlignment.Center;assistantFooterButton.Cursor=null;
        React(assistantFooterButton,footerAssistant);
        footerAssistant.IsVisibleChanged+=(_,_)=>RefreshAssistantVisuals();
        app.SettingsChanged+=RefreshAssistantCharacter;
        closedAssistant.IsVisibleChanged+=(_,_)=>{assistantLastPointer=null;ConfigureDisplayFollow();};
        RefreshAssistantCharacter();
    }
    private static void React(Button button,AssistantOrb orb)
    {
        button.MouseEnter+=(_,_)=>orb.SetHover(true);
        button.MouseLeave+=(_,_)=>{orb.SetHover(false);orb.Press(false);};
        button.PreviewMouseLeftButtonDown+=(_,_)=>orb.Press(true);
        button.PreviewMouseLeftButtonUp+=(_,_)=>orb.Press(false);
    }
    private void RefreshAssistantVisuals()
    {
        bool spotify=AssistantSpotifyPlaying;
        void Apply(AssistantOrb orb){if(!orb.IsVisible)return;orb.ReduceMotion=app.Settings.ReduceMotion;orb.Music=spotify;}
        Apply(closedAssistant);Apply(footerAssistant);
    }
    private void RefreshAssistantCharacter()
    {
        if(assistantCharacterButton==null)return;
        bool enabled=AssistantCharacterAvailable;
        double size=Math.Clamp(app.Settings.Height-4,24,32);assistantCharacterButton.MinHeight=size;assistantCharacterButton.Width=assistantCharacterButton.Height=size;closedAssistant.Width=closedAssistant.Height=size;
        assistantHeaderSpace.Width=size+9;assistantHeaderSpace.Visibility=enabled && !FeedbackVisible?Visibility.Visible:Visibility.Collapsed;
        assistantFooterButton.Visibility=enabled?Visibility.Visible:Visibility.Collapsed;
        assistantCharacterHost.Width=ClosedContentWidth;assistantCharacterHost.Height=app.Settings.Height;
        SyncAssistantVisibility();
        RefreshAssistantVisuals();RefreshIdleDock();
    }
    private void SyncAssistantVisibility(){assistantCharacterHost.Visibility=AssistantCharacterAvailable && !expanded && !peeking && !FeedbackVisible?Visibility.Visible:Visibility.Collapsed;if(closedAssistant.IsVisible)closedAssistant.Music=AssistantSpotifyPlaying;ConfigureDisplayFollow();}
    private void CleanupMascot()=>app.SettingsChanged-=RefreshAssistantCharacter;
}
