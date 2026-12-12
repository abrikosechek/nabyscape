using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;

namespace NabyScape;

// Glance pages without their own editor: a large value or icon in the middle, one action below.
public sealed partial class OverlayWindow
{
    private readonly Dictionary<string,TextBlock> extraPeekLabels=new(),extraPeekDetails=new();
    private ProgressBar? peekBatteryBar;
    private FrameworkElement BuildExtraPeek(string id)
    {
        var open=PeekChip("Open "+PeekName(id),"Open "+PeekName(id),OpenPeekPage);
        if(id=="weather")
        {
            var weather=new Grid();weather.RowDefinitions.Add(new());weather.RowDefinitions.Add(new(){Height=GridLength.Auto});
            weather.Children.Add(new WeatherGlance(app));open.HorizontalAlignment=HorizontalAlignment.Left;open.Margin=new(0,8,0,0);Grid.SetRow(open,1);weather.Children.Add(open);return weather;
        }
        var body=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
        TextBlock Centered(double size,Brush? color=null)
        {var text=UI.Text("",size,color);text.HorizontalAlignment=HorizontalAlignment.Center;text.TextAlignment=TextAlignment.Center;text.TextWrapping=TextWrapping.Wrap;return text;}
        if(id is "clock" or "volume" or "battery")
        {
            var value=Centered(id=="clock"?58:46);value.FontWeight=FontWeights.Medium;Typography.SetNumeralAlignment(value,FontNumeralAlignment.Tabular);body.Children.Add(value);extraPeekLabels[id]=value;
            var detail=Centered(12,UI.Muted);body.Children.Add(detail);extraPeekDetails[id]=detail;
            if(id=="volume")
            {
                var slider=new Slider{Minimum=0,Maximum=100,Height=28,Margin=new(0,8,0,0)};UI.Named(slider,"Hover output volume");bool sync=false;slider.ValueChanged+=(_,_)=>{if(!sync)app.Audio.SetVolume(slider.Value/100);};
                body.IsVisibleChanged+=(_,_)=>{if(body.IsVisible){sync=true;slider.Value=app.Audio.Volume*100;sync=false;}};body.Children.Add(slider);
            }
            else if(id=="battery")
            {
                peekBatteryBar=new ProgressBar{Minimum=0,Maximum=1,Height=10,Margin=new(40,10,40,0),Background=UI.Brush("#20FFFFFF"),Foreground=UI.Brush("#DCDAD5"),BorderThickness=new(0)};body.Children.Add(peekBatteryBar);
            }
        }
        else if(id=="shortcuts" && app.Settings.Shortcuts.Count>0)
        {
            var items=app.Settings.Shortcuts.Take(4).ToArray();var tiles=new UniformGrid{Rows=1,Columns=items.Length,Height=96};
            foreach(var shortcut in items)
            {
                var target=shortcut;var face=new StackPanel{VerticalAlignment=VerticalAlignment.Center};
                var letter=Centered(30);letter.Text=target.Name.Length>0?target.Name.Substring(0,1).ToUpperInvariant():"•";letter.FontWeight=FontWeights.Medium;face.Children.Add(letter);
                var name=PeekLine(UI.Text(target.Name,12,UI.Muted));name.HorizontalAlignment=HorizontalAlignment.Center;face.Children.Add(name);
                var tile=PlainPeekButton("Launch "+target.Name,()=>ShortcutService.Open(target));tile.Content=face;var card=PeekTile(tile);card.Margin=new(4,0,4,0);tiles.Children.Add(card);
            }
            body.Children.Add(tiles);
        }
        else
        {
            var icon=Icons.Create(id switch{"awake"=>"coffee","voice"=>"mic","links"=>"arrow","power"=>"chip",_=>"folder"},44);icon.HorizontalAlignment=HorizontalAlignment.Center;body.Children.Add(icon);
            var detail=Centered(13,UI.Muted);detail.Margin=new(0,12,0,0);body.Children.Add(detail);extraPeekLabels[id]=detail;
        }
        return PeekPageGrid(PeekHeader(PeekName(id)),body,open);
    }
    private void UpdateExtraPeek()
    {
        // Keep hidden previews dormant; values update when their page is selected.
        if(!extraPeekLabels.TryGetValue(peekId,out var label))return;
        var power=System.Windows.Forms.SystemInformation.PowerStatus;bool noBattery=power.BatteryChargeStatus.HasFlag(System.Windows.Forms.BatteryChargeStatus.NoSystemBattery);
        string text=peekId switch
        {
            "clock"=>DateTime.Now.ToString(app.Settings.Clock24Hour?"HH:mm":"h:mm tt"),
            "volume"=>app.Audio.Available?$"{app.Audio.Volume*100:0}%":"—",
            "battery"=>noBattery?"AC":$"{power.BatteryLifePercent*100:0}%",
            "shortcuts"=>"Your favorite apps, one click away",
            "power"=>"Open to choose a Windows power plan",
            "awake"=>"Keep your computer awake while you work",
            "links"=>"Remove tracking parameters from a link",
            "voice"=>app.Assistant.VoiceConnected?"Voice session active":"A dedicated space to talk with Naby",
            _=>""
        };
        Motion.Text(label,text);
        if(extraPeekDetails.TryGetValue(peekId,out var detail))Motion.Text(detail,peekId switch
        {
            "clock"=>DateTime.Now.ToString("dddd, d MMMM"),
            "volume"=>!app.Audio.Available?"No output device":app.Audio.Muted?"Muted":"Output volume",
            _=>noBattery?"Connected to power":"Battery"
        });
        if(peekId=="battery" && peekBatteryBar!=null){peekBatteryBar.Visibility=noBattery?Visibility.Collapsed:Visibility.Visible;peekBatteryBar.Value=noBattery?0:power.BatteryLifePercent;}
    }
}
