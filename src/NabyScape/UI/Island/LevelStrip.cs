using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace NabyScape;

// Volume or brightness over the open island: a small capsule that slides down from the top edge and back.
public sealed partial class OverlayWindow
{
    private const double StripWidth=96,StripHidden=-34;
    private Border? levelStrip;
    private readonly TranslateTransform levelStripMove=new(0,StripHidden);
    private readonly TextBlock levelStripIcon=new(){FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=13,Width=18,VerticalAlignment=VerticalAlignment.Center};
    private readonly TextBlock levelStripText=new(){FontSize=11,FontWeight=FontWeights.SemiBold,MinWidth=34,TextAlignment=TextAlignment.Right,VerticalAlignment=VerticalAlignment.Center};
    private readonly Border levelStripFill=new(){Height=4,Width=0,CornerRadius=new(2),HorizontalAlignment=HorizontalAlignment.Left};
    private readonly DispatcherTimer levelStripHide=new(){Interval=TimeSpan.FromMilliseconds(1600)};
    internal bool LevelStripShown {get;private set;}
    // Pages that already show the volume do not need the capsule.
    private bool VolumeControlOnScreen=>expanded?!assistantOpen && !commandOpen && (activePage=="media" || volume.IsVisible):peeking && !assistantPeeking && !noticeShowing && peekDetailed && peekId is "media" or "volume";

    private void EnsureLevelStrip()
    {
        if(levelStrip!=null)return;
        bool contrast=Accessibility.HighContrast;
        Brush ink=contrast?SystemColors.WindowTextBrush:Brushes.White;
        levelStripIcon.Foreground=levelStripText.Foreground=ink;levelStripFill.Background=ink;
        var track=new Grid{Width=StripWidth,Height=4,Margin=new(6,0,8,0),VerticalAlignment=VerticalAlignment.Center};
        track.Children.Add(new Border{CornerRadius=new(2),Background=contrast?SystemColors.GrayTextBrush:UI.Brush("#3DFFFFFF")});track.Children.Add(levelStripFill);
        var row=new StackPanel{Orientation=Orientation.Horizontal};row.Children.Add(levelStripIcon);row.Children.Add(track);row.Children.Add(levelStripText);
        levelStrip=new Border{Child=row,Height=26,Padding=new(11,0,12,0),CornerRadius=new(13),Background=contrast?SystemColors.WindowBrush:UI.Brush("#F22A2C31"),BorderBrush=contrast?SystemColors.WindowTextBrush:UI.Brush("#24FFFFFF"),BorderThickness=new(1),Margin=new(0,5,0,0),HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Top,RenderTransform=levelStripMove,Opacity=0,Visibility=Visibility.Collapsed,IsHitTestVisible=false};
        Panel.SetZIndex(levelStrip,6);visuals.Children.Add(levelStrip);
        levelStripHide.Tick+=(_,_)=>HideLevelStrip();
    }
    private void ShowLevelStrip(bool brightness,double level,bool muted)
    {
        EnsureLevelStrip();level=Math.Clamp(level,0,1);
        levelStripIcon.Text=brightness?"\uE706":muted?"\uE74F":"\uE767";
        levelStripText.Text=muted?"Muted":$"{level*100:0}%";
        UI.Named(levelStrip!,(brightness?"Brightness ":"Volume ")+levelStripText.Text);
        double width=muted?0:StripWidth*level,from=LevelStripShown?levelStripFill.ActualWidth:width;
        levelStripFill.BeginAnimation(WidthProperty,null);levelStripFill.Width=width;
        if(Motion.Enabled && Math.Abs(from-width)>.5)levelStripFill.BeginAnimation(WidthProperty,new DoubleAnimation(from,width,TimeSpan.FromMilliseconds(220)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
        levelStripHide.Stop();levelStripHide.Start();
        if(LevelStripShown)return;
        LevelStripShown=true;levelStrip!.Visibility=Visibility.Visible;
        Motion.To(levelStripMove,TranslateTransform.YProperty,0,380);Motion.Fade(levelStrip,1,220);
    }
    private void HideLevelStrip()
    {
        levelStripHide.Stop();
        if(!LevelStripShown)return;LevelStripShown=false;
        var strip=levelStrip!;
        Motion.To(levelStripMove,TranslateTransform.YProperty,StripHidden,300);
        Motion.Fade(strip,0,220,0,()=>{if(!LevelStripShown)strip.Visibility=Visibility.Collapsed;});
    }
}
