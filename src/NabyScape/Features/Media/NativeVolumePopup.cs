using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;

namespace NabyScape;

// Windows has no switch for its volume popup, so its Explorer window is clipped to an empty region:
// the shell keeps showing it, but nothing is drawn or clickable. Clearing the region brings it back.
internal sealed class NativeVolumePopup:IDisposable
{
    private const string HostClass="XamlExplorerHostIslandWindow";
    private const uint EventObjectShow=0x8002,SkipOwnProcess=0x0002;
    private const int NoRegion=0,EmptyRegion=1;
    private readonly Func<bool> wanted;
    private readonly DispatcherTimer timer=new(){Interval=TimeSpan.FromMilliseconds(500)};
    private readonly WinEventProc callback;
    private readonly HashSet<IntPtr> hidden=new();
    private IntPtr hook;
    private bool recovered;

    public NativeVolumePopup(Func<bool> wanted)
    {
        this.wanted=wanted;callback=WindowShown;timer.Tick+=(_,_)=>Sync();timer.Start();
    }

    private void Sync()
    {
        bool hide=wanted();
        if(hide)
        {
            if(hook==IntPtr.Zero)hook=SetWinEventHook(EventObjectShow,EventObjectShow,IntPtr.Zero,callback,0,0,SkipOwnProcess);
            foreach(var window in Hosts())if(IsPopup(window))Hide(window);else Restore(window);
        }
        else
        {
            Release();
            // A run that ended without cleaning up leaves the popup clipped until Explorer restarts.
            if(!recovered)foreach(var window in Hosts())if(IsPopup(window) && Region(window)==EmptyRegion)SetWindowRgn(window,IntPtr.Zero,true);
        }
        recovered=true;
    }

    private void WindowShown(IntPtr hookHandle,uint eventType,IntPtr window,int objectId,int childId,uint thread,uint time)
    {
        if(objectId!=0 || childId!=0 || window==IntPtr.Zero || !IsHost(window) || !IsPopup(window) || !wanted())return;
        Hide(window);
    }

    private void Hide(IntPtr window)
    {
        int region=Region(window);
        if(region==EmptyRegion){hidden.Add(window);return;}
        if(region!=NoRegion)return; // A region set by Windows itself is left alone.
        IntPtr empty=CreateRectRgn(0,0,0,0);
        if(SetWindowRgn(window,empty,true)!=0)hidden.Add(window);else DeleteObject(empty);
    }

    private void Restore(IntPtr window){if(hidden.Remove(window))SetWindowRgn(window,IntPtr.Zero,true);}

    private void Release()
    {
        if(hook!=IntPtr.Zero){UnhookWinEvent(hook);hook=IntPtr.Zero;}
        foreach(var window in hidden)SetWindowRgn(window,IntPtr.Zero,true);
        hidden.Clear();
    }

    private static IEnumerable<IntPtr> Hosts()
    {
        IntPtr window=IntPtr.Zero;
        while((window=FindWindowEx(IntPtr.Zero,window,HostClass,null))!=IntPtr.Zero)if(OwnedByShell(window))yield return window;
    }

    private static bool IsHost(IntPtr window)
    {
        var name=new StringBuilder(64);
        return GetClassName(window,name,name.Capacity)>0 && name.ToString()==HostClass && OwnedByShell(window);
    }

    private static bool OwnedByShell(IntPtr window)
    {
        GetWindowThreadProcessId(window,out uint owner);GetWindowThreadProcessId(GetShellWindow(),out uint shell);
        return shell!=0 && owner==shell;
    }

    // Task view and snap layouts use the same window class; only the small volume bar matches this size.
    private static bool IsPopup(IntPtr window)
    {
        if(!GetWindowRect(window,out var rect))return false;
        double scale=Math.Max(96u,GetDpiForWindow(window))/96d,width=(rect.Right-rect.Left)/scale,height=(rect.Bottom-rect.Top)/scale;
        return width is >=90 and <=420 && height is >=36 and <=100;
    }

    private static int Region(IntPtr window)=>GetWindowRgnBox(window,out _);

    public void Dispose(){timer.Stop();Release();}

    private delegate void WinEventProc(IntPtr hook,uint eventType,IntPtr window,int objectId,int childId,uint thread,uint time);
    [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left,Top,Right,Bottom; }
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern IntPtr FindWindowEx(IntPtr parent,IntPtr after,string className,string? title);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern int GetClassName(IntPtr window,StringBuilder name,int count);
    [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
    [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window,out uint process);
    [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr window,out Rect rect);
    [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")] private static extern int GetWindowRgnBox(IntPtr window,out Rect rect);
    [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr window,IntPtr region,bool redraw);
    [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int left,int top,int right,int bottom);
    [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr handle);
    [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,WinEventProc callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
}
