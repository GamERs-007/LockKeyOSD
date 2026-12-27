// Original cross-process OSD arbitration. No G-Helper code or assets copied.
// Only a visible, precisely matched G-Helper toast can be hidden.
using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace NumLockOSD {
internal sealed class ToastCoordinator : IDisposable {
    const uint EVENT_OBJECT_SHOW=0x8002, WINEVENT_SKIPOWNPROCESS=0x0002;
    const int OBJID_WINDOW=0, CHILDID_SELF=0, GWL_EXSTYLE=-20;
    const int WS_EX_TOPMOST=0x8, WS_EX_TOOLWINDOW=0x80, WS_EX_LAYERED=0x80000,
        WS_EX_NOACTIVATE=0x08000000, WS_EX_TRANSPARENT=0x20;
    const int RequiredStyle=WS_EX_TOPMOST|WS_EX_TOOLWINDOW|WS_EX_LAYERED|WS_EX_NOACTIVATE|WS_EX_TRANSPARENT;
    [StructLayout(LayoutKind.Sequential)] struct RECT { public int Left,Top,Right,Bottom; }
    delegate bool EnumProc(IntPtr hwnd, IntPtr data);
    delegate void WinEventProc(IntPtr hook,uint ev,IntPtr hwnd,int objectId,int childId,uint thread,uint timestamp);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc proc,IntPtr data);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd,StringBuilder text,int count);
    [DllImport("user32.dll",EntryPoint="GetWindowLongW")] static extern int GetWindowLong(IntPtr hwnd,int index);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hwnd,out RECT rect);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd,uint flags);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd,out uint pid);
    [DllImport("user32.dll")] static extern bool ShowWindowAsync(IntPtr hwnd,int command);
    [DllImport("user32.dll",SetLastError=true)]
    static extern IntPtr SetWinEventHook(uint min,uint max,IntPtr module,WinEventProc proc,uint pid,uint thread,uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);

    readonly WinEventProc callback;
    readonly Action<uint> onToast;
    IntPtr hook;
    bool disposed;

    public ToastCoordinator(Action<uint> shown) { onToast=shown; callback=OnWinEvent; }

    // Listen for window-show events only during a pending/visible LockKey toast.
    // When LockKey is idle, no hook or polling timer is active.
    public void StartWatching() {
        if(disposed || hook!=IntPtr.Zero) return;
        hook=SetWinEventHook(EVENT_OBJECT_SHOW,EVENT_OBJECT_SHOW,IntPtr.Zero,callback,0,0,WINEVENT_SKIPOWNPROCESS);
        if(hook==IntPtr.Zero) Log("Window show hook failed: "+Marshal.GetLastWin32Error());
    }
    public void StopWatching() {
        if(hook!=IntPtr.Zero) {
            IntPtr h=hook; hook=IntPtr.Zero;
            UnhookWinEvent(h);
        }
    }
    void OnWinEvent(IntPtr eventHook,uint ev,IntPtr hwnd,int objectId,int childId,uint thread,uint timestamp) {
        // This callback is delivered on the registering message-loop thread.
        if(disposed || hook==IntPtr.Zero || eventHook!=hook || ev!=EVENT_OBJECT_SHOW ||
           objectId!=OBJID_WINDOW || childId!=CHILDID_SELF) return;
        try {
            if(IsGHelperToast(hwnd)) {
                Log("G-Helper toast shown; arbitrating.");
                if(onToast!=null) onToast(timestamp);
            }
        } catch(Exception ex) { Log("Toast event error: "+ex.Message); }
    }
    static string Title(IntPtr hwnd) {
        var text=new StringBuilder(256);
        GetWindowText(hwnd,text,text.Capacity);
        return text.ToString();
    }
    static bool BelongsToGHelper(IntPtr hwnd) {
        uint pid;
        GetWindowThreadProcessId(hwnd,out pid);
        if(pid==0) return false;
        try {
            using(var process=Process.GetProcessById((int)pid)) {
                string name=process.ProcessName;
                if(name.StartsWith("GHelper",StringComparison.OrdinalIgnoreCase) ||
                   name.StartsWith("G-Helper",StringComparison.OrdinalIgnoreCase)) return true;
            }
        } catch { return false; }
        // Experimental builds can have a different executable name.
        bool match=false;
        EnumWindows(delegate(IntPtr candidate,IntPtr data) {
            uint otherPid;
            GetWindowThreadProcessId(candidate,out otherPid);
            if(otherPid==pid && Title(candidate).StartsWith("G-Helper",StringComparison.OrdinalIgnoreCase)) {
                match=true; return false;
            }
            return true;
        },IntPtr.Zero);
        return match;
    }
    static bool IsGHelperToast(IntPtr hwnd) {
        if(hwnd==IntPtr.Zero || !IsWindowVisible(hwnd) || GetAncestor(hwnd,2)!=hwnd) return false;
        if(!String.Equals(Title(hwnd),"FloatingNativeWindow",StringComparison.Ordinal)) return false;
        if((GetWindowLong(hwnd,GWL_EXSTYLE)&RequiredStyle)!=RequiredStyle) return false;
        RECT r;
        if(!GetWindowRect(hwnd,out r)) return false;
        int width=r.Right-r.Left,height=r.Bottom-r.Top;
        // Exact toast signature from G-Helper: 100 px high, min width 300 px
        // then 100 + 22*n, centered with its bottom edge 300 px above screen bottom.
        // This excludes the main/settings windows and persistent hardware overlay.
        if(Math.Abs(height-100)>3 || width<297) return false;
        if(Math.Abs(width-300)>3) {
            int n=(int)Math.Round((width-100)/22.0);
            if(n<10 || Math.Abs(width-(100+22*n))>3) return false;
        }
        Rectangle screen=Screen.FromHandle(hwnd).Bounds;
        if(Math.Abs((r.Left+r.Right)-(screen.Left+screen.Right))>8 ||
           Math.Abs(screen.Bottom-r.Bottom-300)>4) return false;
        return BelongsToGHelper(hwnd);
    }
    // One enumeration on a LockKey event, no background window scanning.
    public void HideVisibleGHelperToasts() {
        EnumWindows(delegate(IntPtr hwnd,IntPtr data) {
            try {
                if(IsGHelperToast(hwnd)) {
                    bool requested=ShowWindowAsync(hwnd,0); // SW_HIDE; never close/kill the window.
                    Log("Old G-Helper toast hide requested: "+requested);
                }
            } catch(Exception ex) { Log("Hide request error: "+ex.Message); }
            return true;
        },IntPtr.Zero);
    }
    // One bounded pre-display check avoids overpainting a newly shown native toast.
    public bool HasVisibleGHelperToast() {
        bool found=false;
        EnumWindows(delegate(IntPtr hwnd,IntPtr data) {
            try {
                if(IsGHelperToast(hwnd)) { found=true; return false; }
            } catch {}
            return true;
        },IntPtr.Zero);
        return found;
    }
    public static void Log(string text) {
        try {
            string dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NumLockOSD");
            Directory.CreateDirectory(dir);
            string path=Path.Combine(dir,"osd-coordination.log");
            if(File.Exists(path) && new FileInfo(path).Length>128*1024) File.WriteAllText(path,"");
            File.AppendAllText(path,DateTime.Now.ToString("HH:mm:ss.fff")+" "+text+Environment.NewLine);
        } catch {}
    }
    public void Dispose() { disposed=true; StopWatching(); }
}
}
