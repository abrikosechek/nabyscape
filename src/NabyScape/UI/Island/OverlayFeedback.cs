using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;

namespace NabyScape;

public sealed partial class OverlayWindow
{
    private bool feedbackBrightness;
    private readonly TextBlock feedbackIcon=new(){FontFamily=new FontFamily("Segoe MDL2 Assets"),FontSize=15,Foreground=Brushes.White,Width=27,VerticalAlignment=VerticalAlignment.Center,Visibility=Visibility.Collapsed};
    private readonly ProgressBar feedbackLevel=new(){Height=4,Minimum=0,Maximum=1,Margin=new(4,0,12,0),VerticalAlignment=VerticalAlignment.Center,Visibility=Visibility.Collapsed,IsHitTestVisible=false};
    private readonly DispatcherTimer feedbackTick=new(){Interval=TimeSpan.FromMilliseconds(80)};
    private NativeVolumePopup? nativeVolumePopup;
    // Windows keeps its own popup whenever the island could not show the level instead.
    private bool ReplacesNativeVolumePopup=>app.Settings.HideWindowsVolumePopup && app.Settings.ReactiveFeedback && app.Settings.VolumeFeedback && app.Audio.Available && IsVisible && !userHidden && !(TuckRequested && !CanUntuckForFeedback);
    private void InitializeFeedback(){if(!DiagnosticRun)nativeVolumePopup=new(()=>ReplacesNativeVolumePopup);app.Brightness.Changed+=BrightnessChanged;feedbackTick.Tick+=(_,_)=>{if(!FeedbackVisible)feedbackTick.Stop();Update();};}
    private void BrightnessChanged(int percent)
    {
        if(Dispatcher.HasShutdownStarted)return;
        Dispatcher.BeginInvoke(()=>{ShowFeedback(true,percent/100d,false);Update();});
    }
    private void ShowFeedback(bool brightness,double level,bool muted)
    {
        if(!app.Settings.ReactiveFeedback || !(brightness?app.Settings.BrightnessFeedback:app.Settings.VolumeFeedback) || !IsVisible || userHidden)return;
        // The open view keeps its content; the level drops in from the top instead.
        if(expanded || peeking){if(brightness && BrightnessControlOnScreen)ShowPeekBrightness((int)Math.Round(level*100));else if(brightness || !VolumeControlOnScreen)ShowLevelStrip(brightness,level,muted);return;}
        if(TuckRequested && !CanUntuckForFeedback)return;
        feedbackBrightness=brightness;
        feedbackText=muted?"Muted":$"{Math.Clamp(level,0,1)*100:0}%";
        feedbackIcon.Text=brightness?"\uE706":muted?"\uE74F":"\uE767";
        feedbackIcon.ToolTip=brightness?"Brightness":"Volume";
        feedbackUntil=DateTimeOffset.UtcNow.AddSeconds(2);
        if(TuckRequested){feedbackUntuck=true;SetTucked(false);Position();feedbackShown=true;}
        double previous=feedbackLevel.Value;feedbackLevel.BeginAnimation(ProgressBar.ValueProperty,null);feedbackLevel.Value=muted?0:level;
        if(Motion.Enabled)feedbackLevel.BeginAnimation(ProgressBar.ValueProperty,new DoubleAnimation(previous,feedbackLevel.Value,TimeSpan.FromMilliseconds(220)){EasingFunction=new CubicEase{EasingMode=EasingMode.EaseOut},FillBehavior=FillBehavior.Stop});
        feedbackTick.Start();RefreshFeedback();
    }
    private bool feedbackShown;
    private void RefreshFeedback()
    {
        bool visible=FeedbackVisible;
        if(visible==feedbackShown){ApplyFeedback(visible);return;}
        feedbackShown=visible;SwapClosedContent(()=>ApplyFeedback(visible));
    }
    private void ApplyFeedback(bool visible)
    {
        feedbackIcon.Visibility=feedbackLevel.Visibility=visible?Visibility.Visible:Visibility.Collapsed;UpdateClosedMediaIcon();
        // The bar takes the middle of the dock; the percentage moves to its right.
        Grid.SetColumn(closedSummaryHost,visible?3:1);summary.TextAlignment=visible?TextAlignment.Right:TextAlignment.Left;
        // At the minimum notch width, optional widgets would squeeze out the percentage.
        summary.MinWidth=visible?40:0;RefreshCompactOptionalVisibility();
        if(!visible){feedbackUntil=default;feedbackTick.Stop();EndFeedbackUntuck();}
    }
    // A volume or brightness change slides a tucked island out for as long as the indicator lasts.
    // A manual tuck and fullscreen apps keep it hidden.
    private bool feedbackUntuck,environmentFullscreen;
    private bool CanUntuckForFeedback=>!manualTuck && !environmentFullscreen;
    private void EndFeedbackUntuck()
    {
        if(!feedbackUntuck)return;feedbackUntuck=false;
        if(!PointerInside()){ApplyEnvironmentTuck();Position();}
    }
    // Update skips a tucked island, so volume changes are watched here.
    private void WatchTuckedAudio()
    {
        var audio=app.Audio;if(!audio.Available)return;
        bool changed=audioSeen && (audio.Device!=lastDevice || audio.Muted!=lastMuted || Math.Abs(audio.Volume-lastVolume)>.005);
        audioSeen=true;lastVolume=audio.Volume;lastMuted=audio.Muted;lastDevice=audio.Device;
        if(changed)ShowFeedback(false,audio.Volume,audio.Muted);
    }
    private void RefreshCompactOptionalVisibility()
    {
        RefreshAssistantCharacter();bool feedback=FeedbackVisible;
        compactClock.Visibility=!feedback && app.Settings.ShowClosedClock==true?Visibility.Visible:Visibility.Collapsed;
        awakeMark.Visibility=!feedback && app.Awake?.Active==true?Visibility.Visible:Visibility.Collapsed;
        RefreshIdleDock();
    }
    private void ClearFeedback(){HideLevelStrip();feedbackUntil=default;feedbackTick.Stop();RefreshFeedback();}
    private void StopFeedback(){nativeVolumePopup?.Dispose();feedbackTick.Stop();app.Brightness.Changed-=BrightnessChanged;}
    internal void DiagnosticFeedFeedback(bool brightness,int percent,bool muted=false)
    {
        if(!DiagnosticRun)throw new InvalidOperationException("Feedback injection is only available in diagnostics.");
        ShowFeedback(brightness,Math.Clamp(percent,0,100)/100d,muted);Update();
    }
}
