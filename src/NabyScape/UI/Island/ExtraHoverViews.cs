using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace NabyScape;
internal sealed class WeatherGlance : UserControl
{
    private readonly App app;
    private readonly Grid scene=new();
    private readonly TextBlock temperature=UI.Text("—°",58),detail=UI.Text("Choose a city in Weather",13,UI.Muted);
    private readonly WeatherArtwork art=new(){Width=84,Height=82,DecorativeMotion=false};
    private System.Threading.CancellationTokenSource? lifetime;
    private WeatherSnapshot? shown;
    private DateTimeOffset shownAt;
    private bool busy;
    internal WeatherGlance(App app)
    {
        this.app=app;var content=new Grid{Margin=new(14,4,12,4)};content.ColumnDefinitions.Add(new());content.ColumnDefinitions.Add(new(){Width=new GridLength(150)});var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center};info.Children.Add(UI.Text("Weather",10,UI.Muted));info.Children.Add(temperature);info.Children.Add(detail);content.Children.Add(info);var picture=new Viewbox{Child=art};Grid.SetColumn(picture,1);content.Children.Add(picture);scene.Children.Add(content);ThemeInk.SetTone(scene,Tone.Dark);Content=scene;
        Loaded+=(_,_)=>{lifetime??=new();app.Updated-=Update;app.SettingsChanged-=Changed;app.Updated+=Update;app.SettingsChanged+=Changed;Watch(IsVisible);Changed();};
        Unloaded+=(_,_)=>{Watch(false);app.Updated-=Update;app.SettingsChanged-=Changed;lifetime?.Cancel();lifetime?.Dispose();lifetime=null;};
        IsVisibleChanged+=(_,_)=>{if(!IsLoaded)return;Watch(IsVisible);if(IsVisible)Changed();};
    }
    private void Watch(bool on){app.Weather.SetVisible(this,on);app.Weather.Changed-=ServiceChanged;if(on)app.Weather.Changed+=ServiceChanged;}
    private void ServiceChanged()
    {
        if(!Dispatcher.CheckAccess()){Dispatcher.BeginInvoke(ServiceChanged);return;}
        if(IsLoaded && IsVisible && app.Weather.Saved(app.Settings) is {} saved)Show(saved);
    }
    // The minute tick refreshes only the age label; downloads follow the app's weather schedule.
    private void Update(){if(IsVisible && shown!=null && (app.CurrentUpdate&RuntimeChange.Clock)!=0 && DateTimeOffset.UtcNow-shownAt>=TimeSpan.FromMinutes(1))Show(shown);}
    private void Show(WeatherSnapshot data)
    {
        shownAt=DateTimeOffset.UtcNow;string? stale=WeatherSchedule.StaleLabel(shownAt,data.Updated);
        Motion.Text(temperature,$"{data.Temperature:0}°");Motion.Text(detail,WeatherService.Condition(data.Code)+(stale!=null?" · "+stale:$" · H {data.High:0}° L {data.Low:0}°"));
        if(ReferenceEquals(data,shown))return;shown=data;art.Code=data.Code;art.Day=data.Day;art.ReduceMotion=true;art.InvalidateVisual();
        if(scene.Children[0] is WeatherSky old)scene.Children.Remove(old);scene.Children.Insert(0,new WeatherSky{Code=data.Code,Day=data.Day});
    }
    private async void Changed()
    {
        if(!IsVisible || lifetime==null || busy)return;string key=WeatherService.Key(app.Settings);
        if(shown!=null && shown.Key!=key){shown=null;Motion.Text(temperature,"—°");}
        if(key.Length==0){Motion.Text(detail,"Choose a city in Weather");return;}
        // Show the saved outlook at once instead of a blank glance while a due refresh runs.
        if(app.Weather.Saved(app.Settings) is {} saved)Show(saved);
        busy=true;var token=lifetime.Token;
        try
        {
            var data=await app.Weather.Get(app.Settings,false,token);if(!IsLoaded || key!=WeatherService.Key(app.Settings))return;
            Show(data);
        }
        catch(System.OperationCanceledException) when(token.IsCancellationRequested){}
        catch(Exception){if(IsLoaded && shown==null)Motion.Text(detail,"Open Weather for your outlook");}
        finally{busy=false;}
    }
}
