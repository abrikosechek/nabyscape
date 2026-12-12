using System;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace NabyScape;

// Renders every open-island page to PNG for visual review:
// NabyScape.exe --diagnostics <dir> --isolated-diagnostics --peek-gallery-only
internal static class PeekGalleryDiagnostics
{
    internal static async Task Run(App app,OverlayWindow island,string directory,Action<string,bool> check)
    {
        var s=app.Settings;s.ReduceMotion=true;s.HideMaximized=s.HideFullscreen=s.AlwaysTucked=false;s.NotificationDelivery="Off";
        s.HoverFollowsWidgets=false;s.HoverWidth=486;foreach(var view in s.HoverViews)view.Enabled=true;foreach(var tool in s.Tools)tool.Enabled=true;
        app.Productivity.Note="Ship the island redesign, then check every page.";app.ChangeSettings();
        island.Reveal(false);island.Collapse();island.PreviewActivity();await Task.Delay(600);
        var ids=island.HoverDeckIds;check("Gallery has pages",ids.Length>0);
        foreach(var id in ids)
        {
            island.SelectPeek(id);await Task.Delay(350);island.UpdateLayout();
            Capture(island,Path.Combine(directory,"peek-"+id+".png"));
        }
        app.Session.Timer.Start(300,DateTimeOffset.UtcNow.AddSeconds(-95));app.Session.Focus.Start(1500,DateTimeOffset.UtcNow.AddSeconds(-600),"work");app.SaveSession();
        island.SelectPeek("timer");await Task.Delay(400);island.UpdateLayout();Capture(island,Path.Combine(directory,"peek-timer-running.png"));
        app.Session.Timer.Reset();app.Session.Focus.Reset();
    }
    private static void Capture(OverlayWindow island,string path)
    {
        const double scale=1.5;
        var full=new RenderTargetBitmap((int)Math.Ceiling(island.ActualWidth*scale),(int)Math.Ceiling(island.ActualHeight*scale),96*scale,96*scale,PixelFormats.Pbgra32);full.Render(island);
        int w=Math.Min(full.PixelWidth,(int)Math.Ceiling(island.PaintedWidth*scale)),h=Math.Min(full.PixelHeight,(int)Math.Ceiling(island.PaintedHeight*scale));
        var crop=new CroppedBitmap(full,new Int32Rect(Math.Max(0,(full.PixelWidth-w)/2),0,w,h));
        var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(crop));using var file=File.Create(path);png.Save(file);
    }
}
