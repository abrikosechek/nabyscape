using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
namespace NabyScape;
public sealed partial class OverlayWindow
{
    private readonly StackPanel peekClipboard=new(),peekTasks=new();
    private string clipboardPeekKey="",tasksPeekKey="";
    private FrameworkElement BuildToolPeek(string id)
    {var list=id=="clips"?peekClipboard:peekTasks;list.VerticalAlignment=VerticalAlignment.Center;var open=PeekChip("Open all "+id,id=="clips"?"Open clipboard":"All tasks",()=>{ShowTools(id);});return PeekPageGrid(PeekHeader(id=="clips"?"Clipboard":"Tasks"),list,open);}
    private static TextBlock PeekEmpty(string message){var text=UI.Text(message,13,UI.Muted);text.HorizontalAlignment=HorizontalAlignment.Center;text.TextAlignment=TextAlignment.Center;return text;}
    private void UpdateToolPeeks()
    {
        if(!peekInitialized)return;
        var p=app.Productivity;
        string clips=p.ClipboardEnabled?string.Join("|",p.Clips.Take(3).Select(c=>c.Id))+"|"+p.ClipboardPaused:"off";
        if(peekId=="clips" && clips!=clipboardPeekKey)
        {
            clipboardPeekKey=clips;peekClipboard.Children.Clear();
            if(!p.ClipboardEnabled)peekClipboard.Children.Add(PeekEmpty("History is off. Enable it in Settings → Controls."));
            else if(p.Clips.Count==0)peekClipboard.Children.Add(PeekEmpty("Nothing captured yet"));
            else foreach(var clip in p.Clips.Take(3))
            {
                var row=new DockPanel{Height=32};
                if(clip.Kind=="image"){var image=new Image{Source=p.LoadClipImage(clip,(int)Math.Ceiling(24*VisualTreeHelper.GetDpi(this).DpiScaleX)),Width=24,Height=24,Stretch=Stretch.Uniform,Margin=new(0,0,8,0)};row.Children.Add(image);}
                var line=UI.Text(clip.Label,12);line.TextWrapping=TextWrapping.NoWrap;line.TextTrimming=TextTrimming.CharacterEllipsis;line.ToolTip=clip.Kind=="image"?"Image":clip.Label;row.Children.Add(line);peekClipboard.Children.Add(row);
            }
        }
        string tasks=string.Join("|",p.Tasks.Take(3).Select(t=>t.Id+":"+t.Text));
        if(peekId=="tasks" && (tasks!=tasksPeekKey || peekTasks.Children.Count==0))
        {
            tasksPeekKey=tasks;peekTasks.Children.Clear();
            foreach(var task in p.Tasks.Take(3))
            {
                var label=UI.Text(task.Text,12);label.TextWrapping=TextWrapping.NoWrap;label.TextTrimming=TextTrimming.CharacterEllipsis;
                var toggle=new CheckBox{Content=label,Tag=task,IsChecked=task.Done,Style=(Style)FindResource("TaskToggle"),Height=32,Margin=new(0)};UI.Named(toggle,"Preview task "+task.Id);
                toggle.Click+=(_,_)=>{task.Done=toggle.IsChecked==true;p.Save();};peekTasks.Children.Add(toggle);
            }
            if(p.Tasks.Count==0)peekTasks.Children.Add(PeekEmpty("No tasks yet. Add one in Tools → Tasks."));
        }
        foreach(var toggle in peekTasks.Children.OfType<CheckBox>())if(toggle.Tag is TaskItem task){toggle.IsChecked=task.Done;((TextBlock)toggle.Content).TextDecorations=task.Done?TextDecorations.Strikethrough:null;}
        foreach(var list in new[]{peekTasks,peekClipboard})for(int i=0;i<list.Children.Count;i++)list.Children[i].Visibility=i==0 || peekDetailed?Visibility.Visible:Visibility.Collapsed;
        bool detach=app.Settings.DetachablePreviews && peekId is not ("clips" or "tasks");
        peekFooter.ColumnDefinitions[2].Width=new(detach?74:0);foreach(FrameworkElement child in peekFooter.Children)if(child.Tag as string=="detach")child.Visibility=detach?Visibility.Visible:Visibility.Collapsed;
    }
}
