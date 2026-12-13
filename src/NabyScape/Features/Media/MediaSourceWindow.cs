using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Input;

namespace NabyScape;

// Brings the app that is playing to the front: its open window (and browser tab) when there is one, otherwise it is started.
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

    // Windows tags many windows with the same id the media session reports; Firefox-based browsers need this.
    [StructLayout(LayoutKind.Sequential)] private struct PropertyKey{public Guid Format;public uint Id;}
    [StructLayout(LayoutKind.Sequential)] private struct PropertyValue{public ushort Type,Reserved1,Reserved2,Reserved3;public IntPtr Pointer,Extra;}
    [ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index,out PropertyKey key);
        [PreserveSig] int GetValue(ref PropertyKey key,out PropertyValue value);
    }
    [DllImport("shell32.dll")] private static extern int SHGetPropertyStoreForWindow(IntPtr window,ref Guid id,[MarshalAs(UnmanagedType.Interface)] out IPropertyStore store);
    [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PropertyValue value);

    internal static async Task<bool> Show(string appId,string appName,string track)
    {
        var windows=Find(appId,appName);
        if(windows.Count==0)return ExternalAppLauncher.Open(appId);
        bool named=track.Length>=4;
        var window=named?windows.FirstOrDefault(w=>Title(w).Contains(track,StringComparison.OrdinalIgnoreCase)):IntPtr.Zero;
        AutomationElement? tab=null;
        // The track is not the front tab anywhere: look for it among the tabs, off the UI thread.
        if(window==IntPtr.Zero && named)(window,tab)=await Task.Run(()=>FindTab(windows,track));
        if(window==IntPtr.Zero)window=windows[0];
        if(Native.IsIconic(window))ShowWindow(window,9);
        bool shown=SetForegroundWindow(window);
        if(tab!=null)try{((SelectionItemPattern)tab.GetCurrentPattern(SelectionItemPattern.Pattern)).Select();}catch(Exception){}
        return shown;
    }

    private static string Title(IntPtr window){var title=new StringBuilder(512);GetWindowText(window,title,title.Capacity);return title.ToString();}

    private static string WindowAppId(IntPtr window)
    {
        try
        {
            var type=typeof(IPropertyStore).GUID;
            if(SHGetPropertyStoreForWindow(window,ref type,out var store)!=0)return "";
            var key=new PropertyKey{Format=new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"),Id=5};
            try
            {
                if(store.GetValue(ref key,out var value)!=0)return "";
                try{return value.Type==31?Marshal.PtrToStringUni(value.Pointer)??"":"";}
                finally{PropVariantClear(ref value);}
            }
            finally{Marshal.ReleaseComObject(store);}
        }
        catch(Exception){return "";}
    }

    // Walks the browser chrome only: page documents are skipped, and the search is bounded in size and time.
    internal static (IntPtr,AutomationElement?) FindTab(List<IntPtr> windows,string track)
    {
        var clock=Stopwatch.StartNew();var walker=TreeWalker.ControlViewWalker;
        foreach(var window in windows)
        {
            try
            {
                var queue=new Queue<AutomationElement>();queue.Enqueue(AutomationElement.FromHandle(window));
                for(int seen=0;queue.Count>0 && seen<3000 && clock.ElapsedMilliseconds<1500;seen++)
                {
                    var element=queue.Dequeue();var type=element.Current.ControlType;
                    if(type==ControlType.TabItem){if(element.Current.Name.Contains(track,StringComparison.OrdinalIgnoreCase))return (window,element);continue;}
                    if(type==ControlType.Document)continue;
                    for(var child=walker.GetFirstChild(element);child!=null;child=walker.GetNextSibling(child))queue.Enqueue(child);
                }
            }
            catch(Exception){}
        }
        return (IntPtr.Zero,null);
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

    // Every visible top-level window of the player, front to back.
    internal static List<IntPtr> Find(string appId,string appName)
    {
        var names=ProcessNames(appId,appName);var owned=new Dictionary<uint,bool>();var found=new List<IntPtr>();
        EnumWindows((window,_)=>
        {
            if(!IsWindowVisible(window) || GetWindow(window,4)!=IntPtr.Zero || Title(window).Length==0)return true;
            GetWindowThreadProcessId(window,out uint process);if(process==Environment.ProcessId)return true;
            var id=WindowAppId(window);
            bool match=id.Equals(appId,StringComparison.OrdinalIgnoreCase) || id.StartsWith(appId+";",StringComparison.OrdinalIgnoreCase);
            if(!match && !owned.TryGetValue(process,out match))owned[process]=match=Belongs(process,appId,names);
            if(match)found.Add(window);
            return true;
        },IntPtr.Zero);
        return found;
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
    private async void OpenMediaSource()
    {
        var session=app.Media.Selected;if(session==null || DiagnosticRun)return;
        string id=session.SourceAppUserModelId,name=MediaService.SessionName(session),track=app.Media.Title;
        Collapse();
        try{if(!await MediaSourceWindow.Show(id,name,track))app.Notify("Could not open the player",name);}
        catch(Exception ex){app.Store.Log(ex);}
    }
}
