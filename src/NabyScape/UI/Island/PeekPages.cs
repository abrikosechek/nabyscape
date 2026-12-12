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

// Pages of the open island. They share one skeleton so no page leaves an empty band:
// a small header, a body that takes all the middle space and actions pinned to the bottom.
public sealed partial class OverlayWindow
{
    private const double PeekDialSize=132;
    private static TextBlock PeekHeader(string title){var header=UI.Text(title,11,UI.Muted);header.Margin=new(0,0,0,6);return header;}
    private static TextBlock PeekLine(TextBlock text){text.TextWrapping=TextWrapping.NoWrap;text.TextTrimming=TextTrimming.CharacterEllipsis;return text;}
    private static Grid PeekPageGrid(FrameworkElement header,FrameworkElement body,params UIElement[] actions)
    {
        var page=new Grid();page.RowDefinitions.Add(new(){Height=GridLength.Auto});page.RowDefinitions.Add(new());page.RowDefinitions.Add(new(){Height=GridLength.Auto});
        page.Children.Add(header);Grid.SetRow(body,1);page.Children.Add(body);
        var row=new StackPanel{Orientation=Orientation.Horizontal,Margin=new(0,8,0,0)};foreach(var action in actions)row.Children.Add(action);Grid.SetRow(row,2);page.Children.Add(row);
        return page;
    }
    private Button PeekChip(string name,string text,Action action)
    {var button=UI.Button(name,action);button.Content=text;button.FontSize=12;button.Padding=new(14,4,14,4);button.MinHeight=30;button.Margin=new(0,0,8,0);return button;}
    // A soft card behind content that should read as one block.
    private static Border PeekTile(UIElement child)=>new(){CornerRadius=new(14),Background=UI.Brush("#10FFFFFF"),Child=child};

    private void AddPeekClock(string id)
    {
        var page=new Grid();page.ColumnDefinitions.Add(new());page.ColumnDefinitions.Add(new());
        AddPeekDial(page,id,"timer",0);AddPeekDial(page,id,"focus",1);AddPeekView(id,page);
    }
    // A large round dial with its controls beside it; timer sits on the left, focus on the right.
    private void AddPeekDial(Grid page,string pageId,string id,int column)
    {
        var row=new StackPanel{Orientation=Orientation.Horizontal,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};Grid.SetColumn(row,column);
        var ring=new ProgressRing{MinHeight=0,Height=PeekDialSize,Width=PeekDialSize};ring.Accent(id=="focus");
        var time=UI.Text("",30);time.FontWeight=FontWeights.Medium;time.HorizontalAlignment=HorizontalAlignment.Center;Typography.SetNumeralAlignment(time,FontNumeralAlignment.Tabular);
        var detail=PeekLine(UI.Text(id=="timer"?"Timer":"Focus",11,UI.Muted));detail.HorizontalAlignment=HorizontalAlignment.Center;detail.MaxWidth=PeekDialSize-28;
        var face=new StackPanel{VerticalAlignment=VerticalAlignment.Center};face.Children.Add(detail);face.Children.Add(time);
        var dial=new Grid{Width=PeekDialSize,Height=PeekDialSize};dial.Children.Add(ring);dial.Children.Add(face);row.Children.Add(dial);
        var side=new StackPanel{VerticalAlignment=VerticalAlignment.Center,Margin=new(8,0,0,0),Width=52};
        var toggle=PeekIcon("play",id=="timer"?"Start or pause preview timer":"Start or pause preview focus",()=>TogglePeekClock(id));toggle.Width=toggle.Height=40;toggle.Background=UI.Brush("#14FFFFFF");side.Children.Add(toggle);
        var reset=PeekIcon("reset",id=="timer"?"Reset preview timer":"Reset preview focus",()=>{PeekClock(id).Reset();app.SaveSession();});reset.Margin=new(0,4,0,0);side.Children.Add(reset);
        var more=PlainPeekButton(id=="timer"?"Add five minutes to preview timer":"Add five minutes to preview focus",()=>ExtendPeekClock(id));more.Content="+5";more.FontSize=12;side.Children.Add(more);
        var open=PlainPeekButton(id=="timer"?"Edit timer":"Edit focus",OpenPeekPage);open.Content="Edit";open.FontSize=12;open.Foreground=UI.Muted;side.Children.Add(open);
        row.Children.Add(side);page.Children.Add(row);peekClocks.Add((pageId,id,time,detail,toggle,ring,row));
    }

    private readonly ProgressRing peekCpu=new(){MinHeight=0,Height=112,Width=112},peekRam=new(){MinHeight=0,Height=112,Width=112};
    private readonly TextBlock peekCpuText=UI.Text("",26),peekRamText=UI.Text("",26),peekRamDetail=UI.Text("",10,UI.Muted);
    private FrameworkElement BuildPeekSystem()
    {
        static FrameworkElement Gauge(string name,ProgressRing ring,TextBlock value,TextBlock? extra)
        {
            var face=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};
            var label=UI.Text(name,11,UI.Muted);label.HorizontalAlignment=HorizontalAlignment.Center;face.Children.Add(label);
            value.HorizontalAlignment=HorizontalAlignment.Center;value.FontWeight=FontWeights.Medium;face.Children.Add(value);
            if(extra!=null){extra.HorizontalAlignment=HorizontalAlignment.Center;face.Children.Add(extra);}
            var gauge=new Grid{Width=112,Height=112,HorizontalAlignment=HorizontalAlignment.Center,VerticalAlignment=VerticalAlignment.Center};gauge.Children.Add(ring);gauge.Children.Add(face);return gauge;
        }
        var body=new Grid();body.ColumnDefinitions.Add(new());body.ColumnDefinitions.Add(new());
        body.Children.Add(Gauge("CPU",peekCpu,peekCpuText,null));var ram=Gauge("RAM",peekRam,peekRamText,peekRamDetail);Grid.SetColumn(ram,1);body.Children.Add(ram);
        return PeekPageGrid(PeekHeader("System"),body);
    }
    private void UpdatePeekSystem()
    {
        double used=app.Usage.used,total=app.Usage.total;
        peekCpu.Value=Math.Clamp(app.Usage.cpu/100.0,0,1);peekCpuText.Text=$"{app.Usage.cpu:0}%";
        peekRam.Value=total>0?Math.Clamp(used/(double)total,0,1):0;peekRamText.Text=total>0?$"{used/(double)total*100:0}%":"—";peekRamDetail.Text=$"{used:0.0} / {total:0.0} GB";
    }

    private readonly TextBlock peekEventDay=UI.Text("",46),peekEventMonth=UI.Text("",11,UI.Muted);
    private FrameworkElement BuildPeekCalendar()
    {
        var body=new Grid();body.ColumnDefinitions.Add(new(){Width=new GridLength(108)});body.ColumnDefinitions.Add(new());
        var date=new StackPanel{VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Center};peekEventDay.FontWeight=FontWeights.Medium;peekEventDay.HorizontalAlignment=peekEventMonth.HorizontalAlignment=HorizontalAlignment.Center;date.Children.Add(peekEventDay);date.Children.Add(peekEventMonth);
        body.Children.Add(new Border{CornerRadius=new(16),Background=UI.Brush("#10FFFFFF"),Margin=new(0,0,16,0),Child=date});
        var info=new StackPanel{VerticalAlignment=VerticalAlignment.Center};peekEventTitle.FontSize=20;PeekLine(peekEventTitle);PeekLine(peekEventTime);peekEventTime.FontSize=12;peekEventTime.Margin=new(0,6,0,0);info.Children.Add(peekEventTitle);info.Children.Add(peekEventTime);Grid.SetColumn(info,1);body.Children.Add(info);
        peekJoin=PeekChip("Join preview meeting","Join meeting",()=>{if(peekEvent?.MeetingUrl.Length>0)try{ShortcutService.Open(new(){Target=peekEvent.MeetingUrl});}catch(Exception ex){app.Notify("Could not open meeting",ex.Message);}});
        return PeekPageGrid(PeekHeader("Calendar"),body,PeekChip("Open local calendar","Calendar",()=>ShowTools("calendar")),peekJoin);
    }

    private FrameworkElement BuildPeekNote()
    {
        peekNote=UI.Input("Preview note draft",app.Productivity.Note);peekNote.TextChanged+=(_,_)=>{if(syncingNote)return;app.Productivity.Note=peekNote.Text;noteSave.Stop();noteSave.Start();};peekNote.MinHeight=0;peekNote.MaxLength=50000;peekNote.Padding=new(12,10,12,10);peekNote.Margin=new(0);peekNote.AcceptsReturn=true;peekNote.TextWrapping=TextWrapping.Wrap;peekNote.VerticalAlignment=VerticalAlignment.Stretch;peekNote.VerticalContentAlignment=VerticalAlignment.Top;peekNote.VerticalScrollBarVisibility=ScrollBarVisibility.Auto;peekNote.PreviewMouseLeftButtonDown+=(_,_)=>{Activate();PromotePeek();};
        return PeekPageGrid(PeekHeader("Quick note"),peekNote,PeekChip("Save preview note","Save note",SavePeekNote),PeekChip("Open all notes","All notes",()=>ShowTools("notes")));
    }
    private void SavePeekNote()
    {
        FlushNotes();
    }

    private FrameworkElement BuildPeekShelf()
    {
        PeekLine(peekShelfCount);peekShelfCount.Margin=new(0,0,0,6);PeekLine(peekShelfName);peekShelfName.FontSize=16;peekShelfName.VerticalAlignment=VerticalAlignment.Center;
        peekShelfArt.Width=peekShelfArt.Height=72;peekShelfArt.Margin=new(0,0,16,0);
        var fileRow=new DockPanel();fileRow.Children.Add(peekShelfArt);fileRow.Children.Add(peekShelfName);
        peekShelfFile=PlainPeekButton("Open or drag preview shelf file",()=>{if(peekFilePath!=null)try{ShortcutService.Open(new(){Target=peekFilePath});}catch(Exception ex){app.Notify("Could not open file",ex.Message);}});peekShelfFile.Content=fileRow;peekShelfFile.HorizontalContentAlignment=HorizontalAlignment.Stretch;peekShelfFile.VerticalAlignment=VerticalAlignment.Stretch;peekShelfFile.Padding=new(14,8,14,8);
        Point start=default;
        peekShelfFile.PreviewMouseLeftButtonDown+=(_,e)=>start=e.GetPosition(peekShelfFile);peekShelfFile.PreviewMouseMove+=(_,e)=>{var delta=e.GetPosition(peekShelfFile)-start;if(e.LeftButton==MouseButtonState.Pressed && peekFilePath!=null && (System.IO.File.Exists(peekFilePath) || System.IO.Directory.Exists(peekFilePath)) && (Math.Abs(delta.X)>SystemParameters.MinimumHorizontalDragDistance || Math.Abs(delta.Y)>SystemParameters.MinimumVerticalDragDistance))DragDrop.DoDragDrop(peekShelfFile,new DataObject(DataFormats.FileDrop,new[]{peekFilePath}),DragDropEffects.Copy|DragDropEffects.Link);};
        return PeekPageGrid(peekShelfCount,PeekTile(peekShelfFile),PeekChip("Open full file shelf","Open shelf",()=>ShowTools("files")));
    }
}
