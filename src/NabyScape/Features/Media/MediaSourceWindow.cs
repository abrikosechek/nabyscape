using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Input;

namespace NabyScape;

// Brings the app that is playing to the front: its open window when there is one, otherwise it is started.
internal static class MediaSourceWindow
{
    private delegate bool EnumWindowsProc(IntPtr window,IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback,IntPtr parameter);
    [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetWindowText(IntPtr window,StringBuilder text,int count);
    [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window,uint command);
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window,int command);
    [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode)] private static extern int GetApplicationUserModelId(IntPtr process,ref int length,StringBuilder? id);

    internal static bool Show(string appId,string appName,string track)
    {
        var window=Find(appId,appName,track);
        if(window==IntPtr.Zero)return ExternalAppLauncher.Open(appId);
        if(Native.IsIconic(window))ShowWindow(window,9);
        return SetForegroundWindow(window);
    }

    // Process names the media session id or its display name point at: "Chrome", "MSEdge", "Spotify.exe", "Mozilla Firefox".
    internal static HashSet<string> ProcessNames(string appId,string appName)
    {
        var names=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var id=appId.EndsWith(".exe",StringComparison.OrdinalIgnoreCase)?appId[..^4]:appId;
        if(!id.Contains('!'))names.Add(id.Split('\\','.').Last(part=>part.Length>0));
        if(id.Contains("Chrome",StringComparison.OrdinalIgnoreCase))names.Add("chrome");
        if(appName.Length>0){names.Add(appName);names.Add(appName.Split(' ').Last());}
        return names;
    }

    // The window whose title carries the track wins: a browser shows the active tab there.
    private static IntPtr Find(string appId,string appName,string track)
    {
        var names=ProcessNames(appId,appName);var owned=new Dictionary<uint,bool>();
        IntPtr best=IntPtr.Zero;int score=0;
        EnumWindows((window,_)=>
        {
            if(!IsWindowVisible(window) || GetWindow(window,4)!=IntPtr.Zero)return true;
            var title=new StringBuilder(512);if(GetWindowText(window,title,title.Capacity)==0)return true;
            GetWindowThreadProcessId(window,out uint process);if(process==Environment.ProcessId)return true;
            if(!owned.TryGetValue(process,out bool match))owned[process]=match=Belongs(process,appId,names);
            if(!match)return true;
            int value=track.Length>=4 && title.ToString().Contains(track,StringComparison.OrdinalIgnoreCase)?2:1;
            if(value>score){best=window;score=value;}
            return score<2;
        },IntPtr.Zero);
        return best;
    }

    private static bool Belongs(uint id,string appId,HashSet<string> names)
    {
        try
        {
            using var process=Process.GetProcessById((int)id);
            if(names.Contains(process.ProcessName))return true;
            if(!appId.Contains('!'))return false;
            int length=260;var model=new StringBuilder(length);
            return GetApplicationUserModelId(process.Handle,ref length,model)==0 && string.Equals(model.ToString(),appId,StringComparison.OrdinalIgnoreCase);
        }
        catch(Exception){return false;}
    }
}

public sealed partial class OverlayWindow
{
    // The cover art doubles as a way to the player.
    private void LinkCoverToSource(FrameworkElement cover)
    {
        cover.Cursor=Cursors.Hand;cover.ToolTip=Localization.Text("Open the app that is playing");
        bool pressed=false;
        cover.MouseLeftButtonDown+=(_,_)=>pressed=true;cover.MouseLeave+=(_,_)=>pressed=false;
        cover.MouseLeftButtonUp+=(_,e)=>{if(!pressed)return;pressed=false;e.Handled=true;OpenMediaSource();};
    }
    private void OpenMediaSource()
    {
        var session=app.Media.Selected;if(session==null || DiagnosticRun)return;
        string id=session.SourceAppUserModelId,name=MediaService.SessionName(session),track=app.Media.Title;
        Collapse();
        if(!MediaSourceWindow.Show(id,name,track))app.Notify("Could not open the player",name);
    }
}
