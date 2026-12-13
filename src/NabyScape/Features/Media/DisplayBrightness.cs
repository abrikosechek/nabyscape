using System;
using System.Collections.Generic;
using System.Drawing;
using System.Management;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace NabyScape;

// Reads and writes the brightness of one display: WMI for a built-in panel, DDC/CI for an external monitor.
// Hardware calls are slow, so they run one at a time off the UI thread and a drag only writes the latest value.
internal static class DisplayBrightness
{
    private static readonly object gate=new();
    private static readonly Dictionary<string,int> pending=new(),known=new();
    // Touched only by the queued work.
    private static readonly Dictionary<string,(uint min,uint max)> ranges=new();
    private static Task queue=Task.CompletedTask;

    internal static int? Last(string device){lock(gate)return known.TryGetValue(device,out var value)?value:null;}

    // Null means Windows cannot control this display.
    internal static Task<int?> ReadAsync(string device,Rectangle bounds)=>Queue(()=>
    {
        var value=Try(()=>PanelName(device) is {} panel?ReadPanel(panel):ReadMonitor(device,bounds));
        lock(gate)
        {
            if(pending.TryGetValue(device,out var next))return next;
            if(value is int read)known[device]=read;else known.Remove(device);
        }
        return value;
    });

    internal static void Set(string device,Rectangle bounds,int percent)
    {
        percent=Math.Clamp(percent,0,100);
        lock(gate)
        {
            bool queued=pending.ContainsKey(device);pending[device]=known[device]=percent;
            if(queued)return;
        }
        _=Queue(()=>
        {
            int value;lock(gate){value=pending[device];pending.Remove(device);}
            return Try(()=>{if(PanelName(device) is {} panel)WritePanel(panel,value);else WriteMonitor(device,bounds,value);return value;});
        });
    }

    private static Task<int?> Queue(Func<int?> work)
    {
        lock(gate){var next=queue.ContinueWith(_=>work(),TaskScheduler.Default);queue=next;return next;}
    }

    private static int? Try(Func<int?> work)
    {
        try{return work();}
        catch(ManagementException){return null;}
        catch(COMException){return null;}
        catch(UnauthorizedAccessException){return null;}
    }

    // The WMI instance of a built-in panel, or null for a monitor that WMI does not know.
    private static string? PanelName(string device)
    {
        var monitor=new DisplayDevice{Size=Marshal.SizeOf<DisplayDevice>()};
        if(!EnumDisplayDevices(device,0,ref monitor,1))return null;
        // \\?\DISPLAY#MODEL#INSTANCE#{guid} becomes DISPLAY\MODEL\INSTANCE_0 in WMI.
        var parts=monitor.Id.Split('#');if(parts.Length<3)return null;
        string prefix=$@"DISPLAY\{parts[1]}\{parts[2]}_";
        try
        {
            using var query=new ManagementObjectSearcher(@"root\WMI","SELECT InstanceName FROM WmiMonitorBrightness");
            using var results=query.Get();
            foreach(ManagementObject item in results)using(item)
                if(item["InstanceName"] is string name && name.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))return name;
        }
        // A desktop without any built-in panel reports "not supported".
        catch(ManagementException){}
        catch(COMException){}
        catch(UnauthorizedAccessException){}
        return null;
    }

    private static int? ReadPanel(string panel)
    {
        using var query=new ManagementObjectSearcher(@"root\WMI","SELECT InstanceName,CurrentBrightness FROM WmiMonitorBrightness");
        using var results=query.Get();
        foreach(ManagementObject item in results)using(item)
            if(panel.Equals(item["InstanceName"] as string))return Math.Clamp(Convert.ToInt32(item["CurrentBrightness"]),0,100);
        return null;
    }

    private static void WritePanel(string panel,int percent)
    {
        using var query=new ManagementObjectSearcher(@"root\WMI","SELECT * FROM WmiMonitorBrightnessMethods");
        using var results=query.Get();
        foreach(ManagementObject item in results)using(item)
            if(panel.Equals(item["InstanceName"] as string))item.InvokeMethod("WmiSetBrightness",new object[]{1u,(byte)percent});
    }

    private static int? ReadMonitor(string device,Rectangle bounds)
    {
        int? result=null;
        ForMonitors(bounds,handle=>
        {
            if(result!=null || !GetMonitorBrightness(handle,out var min,out var current,out var max) || max<=min)return;
            ranges[device]=(min,max);result=(int)Math.Round((Math.Clamp(current,min,max)-min)*100d/(max-min));
        });
        return result;
    }

    private static void WriteMonitor(string device,Rectangle bounds,int percent)
    {
        if(!ranges.ContainsKey(device) && ReadMonitor(device,bounds)==null)return;
        var (min,max)=ranges[device];uint raw=min+(uint)Math.Round((max-min)*percent/100d);
        ForMonitors(bounds,handle=>SetMonitorBrightness(handle,raw));
    }

    private static void ForMonitors(Rectangle bounds,Action<IntPtr> use)
    {
        var monitor=MonitorFromPoint(new NativePoint{X=bounds.Left+bounds.Width/2,Y=bounds.Top+bounds.Height/2},2);
        if(!GetNumberOfPhysicalMonitorsFromHMONITOR(monitor,out var count) || count==0)return;
        var monitors=new PhysicalMonitor[count];
        if(!GetPhysicalMonitorsFromHMONITOR(monitor,count,monitors))return;
        try{foreach(var physical in monitors)use(physical.Handle);}
        finally{DestroyPhysicalMonitors(count,monitors);}
    }

    [StructLayout(LayoutKind.Sequential)] private struct NativePoint{public int X,Y;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    private struct PhysicalMonitor{public IntPtr Handle;[MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Description;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)]
    private struct DisplayDevice
    {
        public int Size;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=32)] public string Name;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Description;
        public int Flags;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Id;
        [MarshalAs(UnmanagedType.ByValTStr,SizeConst=128)] public string Key;
    }

    [DllImport("user32.dll",CharSet=CharSet.Unicode)] private static extern bool EnumDisplayDevices(string device,uint index,ref DisplayDevice info,uint flags);
    [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(NativePoint point,uint flags);
    [DllImport("dxva2.dll")] private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr monitor,out uint count);
    [DllImport("dxva2.dll",CharSet=CharSet.Unicode)] private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr monitor,uint count,[Out] PhysicalMonitor[] monitors);
    [DllImport("dxva2.dll")] private static extern bool GetMonitorBrightness(IntPtr monitor,out uint minimum,out uint current,out uint maximum);
    [DllImport("dxva2.dll")] private static extern bool SetMonitorBrightness(IntPtr monitor,uint value);
    [DllImport("dxva2.dll")] private static extern bool DestroyPhysicalMonitors(uint count,[In] PhysicalMonitor[] monitors);
}
