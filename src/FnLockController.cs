using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Security.Principal;
using System.Text;
using System.Threading;
using System.Windows.Automation;
using System.ServiceProcess;

namespace NumLockOSD {
internal sealed class FnLockController : IDisposable {
    const uint RIDI_DEVICENAME=0x20000007;
    const uint AbortIfHung = 0x0002;
    const uint ErrorOnExit = 0x0020;
    static readonly string LogPath=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"NumLockOSD","fn12.log");
    [DllImport("user32.dll", CharSet=CharSet.Unicode, SetLastError=true)]
    static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, StringBuilder data, ref uint size);
    delegate bool EnumProc(IntPtr hwnd, IntPtr arg);
    [DllImport("user32.dll")] static extern bool EnumWindows(EnumProc callback, IntPtr arg);
    [DllImport("user32.dll")] static extern bool EnumChildWindows(IntPtr parent, EnumProc callback, IntPtr arg);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr hwnd, StringBuilder text, int size);
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern int GetClassName(IntPtr hwnd, StringBuilder name, int size);
    [DllImport("user32.dll")] static extern bool IsWindow(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr hwnd);
    [DllImport("user32.dll")] static extern bool IsWindowEnabled(IntPtr hwnd);
    [DllImport("user32.dll")] static extern IntPtr GetWindow(IntPtr hwnd, uint relationship);
    [DllImport("user32.dll")] static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
    [DllImport("user32.dll")] static extern int GetDlgCtrlID(IntPtr hwnd);
    [DllImport("user32.dll", SetLastError=true)] static extern IntPtr SendMessageTimeout(IntPtr hwnd, uint message,
        IntPtr wParam, IntPtr lParam, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll", EntryPoint="SendMessageTimeoutW", CharSet=CharSet.Unicode)]
    static extern IntPtr ReadWindowText(IntPtr hwnd, uint message, IntPtr characterCount,
        StringBuilder text, uint flags, uint timeout, out IntPtr result);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("shell32.dll")] static extern int SHQueryUserNotificationState(out int state);


    int busy, lastSignal;
    bool hasSignal;
    IntPtr cachedButton = IntPtr.Zero;
    volatile bool closing;
    static readonly object logLock = new object();
    readonly Action<string> notify;
    readonly bool diagnostics;
    public FnLockController(Action<string> onError, bool diagnostics)
    {
        notify = onError;
        this.diagnostics = diagnostics;
    }

    static int NotificationState()
    {
        int state;
        return SHQueryUserNotificationState(out state) == 0 ? state : 0;
    }

    internal static bool BlockNotifications()
    {
        int state = NotificationState();
        return state == 1 || state == 2 || state == 3 || state == 4;
    }

    void Trace(string message)
    {
        if (diagnostics) Log("[diagnostic] " + message);
    }

    void TraceForeground(string phase)
    {
        if (!diagnostics) return;
        IntPtr hwnd = GetForegroundWindow();
        uint pid = 0;
        string name = "unknown";
        if (hwnd != IntPtr.Zero) GetWindowThreadProcessId(hwnd, out pid);
        try {
            if (pid != 0) using (var process = Process.GetProcessById((int)pid)) name = process.ProcessName;
        } catch (ArgumentException) { } catch (InvalidOperationException) { }
        Trace(phase + ": foreground=" + name + " (pid " + pid + "), Windows notification state=" + NotificationState());
    }

    public void RecordStartup(bool radioRegistered)
    {
        Trace("Session started. Radio registered=" + radioRegistered);
    }

    public void RecordF12Release(IntPtr device)
    {
        if (!diagnostics) return;
        bool ite = DeviceName(device).IndexOf("ITE5570", StringComparison.OrdinalIgnoreCase) >= 0;
        TraceForeground("Standard F12 release (ITE5570=" + ite + ")");
    }
    static string DeviceName(IntPtr device)
    {
        uint length = 0;
        if (GetRawInputDeviceInfo(device, RIDI_DEVICENAME, null, ref length) == uint.MaxValue || length == 0 || length > 4096)
            return "";
        var name = new StringBuilder((int)length);
        return GetRawInputDeviceInfo(device, RIDI_DEVICENAME, name, ref length) == uint.MaxValue ? "" : name.ToString();
    }

    public void HandleReport(IntPtr p, uint size, uint header)
    {
        if (closing || size < header + 8) return;
        string device = DeviceName(Marshal.ReadIntPtr(p, 8));
        if (device.IndexOf("ITE5570&COL01", StringComparison.OrdinalIgnoreCase) < 0) return;
        int reportSize = Marshal.ReadInt32(p, (int)header);
        int reportCount = Marshal.ReadInt32(p, (int)header + 4);
        if (reportSize != 2 || reportCount < 1 || (long)reportCount * reportSize > size - header - 8) {
            Trace("Ignored ITE5570 radio report: size=" + reportSize + ", count=" + reportCount);
            return;
        }
        for (int i=0; i<reportCount; i++) {
            int offset = (int)header + 8 + i*reportSize;
            byte first = Marshal.ReadByte(p, offset);
            byte second = Marshal.ReadByte(p, offset + 1);
            Trace("ITE5570 radio report " + first.ToString("X2") + "-" + second.ToString("X2"));
            if (first == 4 && second == 0) {
                int now=Environment.TickCount;
                if (!hasSignal || unchecked((uint)(now-lastSignal))>220) {
                    hasSignal=true; lastSignal=now;
                    Log("Fn+F12 received.");
                    TraceForeground("Fn+F12 input");
                    QueueToggle();
                } else { lastSignal=now; }
                break;
            }
        }
    }

    static bool IsFnButton(AutomationElement el)
    {
        if (el == null) return false;
        string name = el.Current.Name;
        return string.Equals(name, "Fn-Lock on", StringComparison.OrdinalIgnoreCase) ||
               string.Equals(name, "Fn-Lock off", StringComparison.OrdinalIgnoreCase);
    }
    static bool IsGHelperWindow(IntPtr hwnd)
    {
        if (hwnd == IntPtr.Zero || !IsWindow(hwnd)) return false;
        StringBuilder title = new StringBuilder(512);
        GetWindowText(hwnd, title, title.Capacity);
        if (!title.ToString().StartsWith("G-Helper", StringComparison.OrdinalIgnoreCase)) return false;
        uint pid;
        GetWindowThreadProcessId(hwnd, out pid);
        try {
            using (var process = Process.GetProcessById((int)pid)) {
                string name = process.ProcessName;
                return name.Equals("GHelper", StringComparison.OrdinalIgnoreCase) ||
                    name.Equals("G-Helper", StringComparison.OrdinalIgnoreCase);
            }
        } catch (ArgumentException) { return false; }
        catch (InvalidOperationException) { return false; }
    }
    static AutomationElement FromHandle(IntPtr hwnd)
    {
        try { return hwnd == IntPtr.Zero ? null : AutomationElement.FromHandle(hwnd); }
        catch { return null; }
    }
    static bool IsMatchingChild(IntPtr child, IntPtr root)
    {
        uint childPid, rootPid;
        if (child == IntPtr.Zero || !IsWindow(child)) return false;
        GetWindowThreadProcessId(child, out childPid);
        GetWindowThreadProcessId(root, out rootPid);
        return childPid != 0 && childPid == rootPid && GetAncestor(child, 2) == root;
    }

    static IntPtr FindNativeButton(IntPtr root)
    {
        IntPtr match = IntPtr.Zero;
        EnumChildWindows(root, delegate(IntPtr child, IntPtr arg) {
            if (!IsWindowEnabled(child)) return true;
            var className = new StringBuilder(96);
            GetClassName(child, className, className.Capacity);
            if (!className.ToString().StartsWith("WindowsForms10.BUTTON.", StringComparison.OrdinalIgnoreCase)) return true;
            if (!IsMatchingChild(child, root)) return true;
            if (!HasFnButtonCaption(child)) return true;
            if (match != IntPtr.Zero) { match = IntPtr.Zero; return false; }
            match = child;
            return true;
        }, IntPtr.Zero);
        return match;
    }

    static bool HasFnButtonCaption(IntPtr child)
    {
        const uint wmGetText = 0x000D;
        var caption = new StringBuilder(64);
        IntPtr copied;
        if (ReadWindowText(child, wmGetText, new IntPtr(caption.Capacity), caption,
            AbortIfHung | ErrorOnExit, 150, out copied) != IntPtr.Zero && copied != IntPtr.Zero)
            return String.Equals(caption.ToString(), "FN-Lock", StringComparison.OrdinalIgnoreCase);

        var element = FromHandle(child);
        try {
            return element != null && (IsFnButton(element) ||
                String.Equals(element.Current.Name, "FN-Lock", StringComparison.OrdinalIgnoreCase));
        } catch (ElementNotAvailableException) { return false; }
        catch (InvalidOperationException) { return false; }
    }

    internal static void InitializeHiddenControls(IntPtr root)
    {
        const uint firstChild = 5;
        const uint wmShowWindow = 0x0018;
        if (IsWindowVisible(root) || GetWindow(root, firstChild) != IntPtr.Zero) return;

        var className = new StringBuilder(96);
        GetClassName(root, className, className.Capacity);
        if (!className.ToString().StartsWith("WindowsForms10.Window.", StringComparison.OrdinalIgnoreCase)) return;

        // WinForms creates its child HWNDs on this notification. Sending it directly does not show or activate the native window.
        IntPtr result;
        try {
            SendMessageTimeout(root, wmShowWindow, new IntPtr(1), IntPtr.Zero, AbortIfHung | ErrorOnExit, 1000, out result);
        } finally {
            if (!IsWindowVisible(root))
                SendMessageTimeout(root, wmShowWindow, IntPtr.Zero, IntPtr.Zero, AbortIfHung | ErrorOnExit, 1000, out result);
        }
    }

    // Notify the WinForms parent directly so neither the settings form nor its button needs focus.
    internal static bool NotifyNativeButton(IntPtr child)
    {
        const uint wmCommand = 0x0111;
        IntPtr parent = GetAncestor(child, 1);
        if (parent == IntPtr.Zero || !IsWindowEnabled(child)) return false;
        IntPtr result;
        return SendMessageTimeout(parent, wmCommand, new IntPtr(GetDlgCtrlID(child) & 0xffff), child,
            AbortIfHung | ErrorOnExit, 1500, out result) != IntPtr.Zero;
    }

    bool RequestBackgroundStartup()
    {
        int sessionId;
        using (var current = Process.GetCurrentProcess()) sessionId = current.SessionId;
        foreach (string name in new[] { "GHelper", "G-Helper" }) {
            foreach (var process in Process.GetProcessesByName(name)) {
                using (process) {
                    try { if (process.SessionId == sessionId) return false; }
                    catch (InvalidOperationException) { }
                }
            }
        }

        try {
            string taskName;
            using (var identity = WindowsIdentity.GetCurrent()) taskName = "GHelper_" + identity.User.Value;
            var schedulerType = Type.GetTypeFromProgID("Schedule.Service", true);
            dynamic scheduler = Activator.CreateInstance(schedulerType);
            scheduler.Connect();
            dynamic task = scheduler.GetFolder(@"\").GetTask(taskName);
            dynamic actions = task.Definition.Actions;
            if (!task.Enabled || actions.Count != 1) return false;
            dynamic action = actions.Item(1);
            if (action.Type != 0 || !String.IsNullOrWhiteSpace((string)action.Arguments) ||
                !String.IsNullOrWhiteSpace((string)action.WorkingDirectory)) return false;
            if (!String.Equals(Path.GetFileName((string)action.Path), "GHelper.exe", StringComparison.OrdinalIgnoreCase)) return false;
            if (task.State != 4) task.Run(null);
            Trace("Requested G-Helper's existing background startup task.");
            return true;
        } catch (Exception ex) {
            Trace("G-Helper startup task unavailable: " + ex.Message);
            return false;
        }
    }
    AutomationElement FindButton(out int rootCount, out IntPtr nativeButton, ref IntPtr initializedWindow)
    {
        rootCount = 0;
        nativeButton = IntPtr.Zero;
        cachedButton = IntPtr.Zero;
        List<IntPtr> roots = new List<IntPtr>();
        EnumWindows(delegate(IntPtr hwnd, IntPtr arg) {
            if (IsGHelperWindow(hwnd)) roots.Add(hwnd);
            return true;
        }, IntPtr.Zero);
        rootCount = roots.Count;
        foreach (IntPtr root in roots) {
            if (initializedWindow != root) {
                InitializeHiddenControls(root);
                initializedWindow = root;
            }
            nativeButton = FindNativeButton(root);
            if (nativeButton != IntPtr.Zero) return null;
            var window = FromHandle(root);
            try {
                if (window != null) {
                    AutomationElement el = window.FindFirst(TreeScope.Descendants,
                        new OrCondition(
                        new PropertyCondition(AutomationElement.NameProperty, "Fn-Lock on", PropertyConditionFlags.IgnoreCase),
                        new PropertyCondition(AutomationElement.NameProperty, "Fn-Lock off", PropertyConditionFlags.IgnoreCase)));
                    if (IsFnButton(el)) {
                        IntPtr hwnd = new IntPtr(el.Current.NativeWindowHandle);
                        if (IsMatchingChild(hwnd, root)) {
                            cachedButton = hwnd; return el;
                        }
                        uint rootPid;
                        GetWindowThreadProcessId(root, out rootPid);
                        if (hwnd == IntPtr.Zero && rootPid != 0 && el.Current.ProcessId == rootPid &&
                            el.Current.ControlType == ControlType.Button) return el;
                    }
                }
            } catch {}
            // Hidden controls are sometimes absent from the UIA tree, but native child
            // HWNDs can still be enumerated and opened directly, as verified on this laptop.
            AutomationElement found = null;
            EnumChildWindows(root, delegate(IntPtr hwnd, IntPtr arg) {
                try {
                    if (IsMatchingChild(hwnd, root)) {
                        var element = FromHandle(hwnd);
                        if (IsFnButton(element)) {
                            cachedButton = hwnd; found = element; return false;
                        }
                    }
                } catch {}
                return true;
            }, IntPtr.Zero);
            if (found != null) return found;
        }
        return null;
    }

    public void QueueToggle()
    {
        if (closing || Interlocked.Exchange(ref busy, 1) != 0) return;
        ThreadPool.QueueUserWorkItem(delegate {
            try {
                if (closing) return;
                using (var service = new ServiceController("ShellHWDetection")) {
                    ServiceControllerStatus status = service.Status;
                    Trace("ShellHWDetection status=" + status);
                    if (status != ServiceControllerStatus.Stopped) {
                        Report("Shell Hardware Detection is active. Disable it only if you want Fn+F12 reassignment.");
                        return;
                    }
                }
                var elapsed = Stopwatch.StartNew();
                int rootCount;
                IntPtr nativeButton;
                IntPtr initializedWindow = IntPtr.Zero;
                AutomationElement button = FindButton(out rootCount, out nativeButton, ref initializedWindow);
                if (button == null && nativeButton == IntPtr.Zero && rootCount == 0 && !closing)
                    RequestBackgroundStartup();
                while (!closing && button == null && nativeButton == IntPtr.Zero && elapsed.ElapsedMilliseconds < 10000) {
                    Thread.Sleep(200);
                    if (closing) return;
                    button = FindButton(out rootCount, out nativeButton, ref initializedWindow);
                }
                Trace("G-Helper lookup: roots=" + rootCount + ", button=" + (button != null) +
                    ", native button=" + (nativeButton != IntPtr.Zero) + ", elapsed=" + elapsed.ElapsedMilliseconds + "ms");
                if (closing) return;
                if (nativeButton != IntPtr.Zero) {
                    TraceForeground("Before native button notification");
                    if (IsGHelperWindow(GetAncestor(nativeButton, 2)) && NotifyNativeButton(nativeButton)) {
                        Log("Sent the Fn Lock notification to G-Helper's native button.");
                    } else {
                        Report("G-Helper's Fn Lock button did not respond to the native notification.");
                    }
                    TraceForeground("After native button notification");
                    if (diagnostics) {
                        ThreadPool.QueueUserWorkItem(delegate {
                            Thread.Sleep(225);
                            if (!closing) TraceForeground("225 ms after native button notification");
                        });
                    }
                    return;
                }
                if (button == null || !IsFnButton(button)) {
                    Report("G-Helper's Fn Lock button is not ready. Verify that G-Helper is running in the tray.");
                    return;
                }
                string before = button.Current.Name;
                Trace("State before Invoke: " + before);
                object pattern;
                if (!button.TryGetCurrentPattern(InvokePattern.Pattern, out pattern)) {
                    Report("G-Helper Fn Lock button cannot be invoked."); return;
                }
                TraceForeground("Before Invoke");
                if (closing) return;
                ((InvokePattern)pattern).Invoke();
                // Bounded verification after a key event only, never a background polling loop.
                for (int i = 0; i < 8; i++) {
                    Thread.Sleep(75);
                    if (i == 0) TraceForeground("After Invoke");
                    try {
                        var current = cachedButton == IntPtr.Zero ? button : FromHandle(cachedButton);
                        if (IsFnButton(current) &&
                            !string.Equals(current.Current.Name, before, StringComparison.OrdinalIgnoreCase)) {
                            Log("Confirmed: " + current.Current.Name);
                            TraceForeground("At confirmation");
                            return;
                        }
                    } catch {}
                }
                Log("Invoke sent; state change not verified. Check G-Helper OSD.");
            } catch (Exception ex) { Report("Fn Lock call failed: " + ex.Message); }
            finally { Interlocked.Exchange(ref busy, 0); }
        });
    }
    static void Log(string message)
    {
        try {
            lock (logLock) {
                Directory.CreateDirectory(Path.GetDirectoryName(LogPath));
                if (File.Exists(LogPath) && new FileInfo(LogPath).Length > 512 * 1024)
                    File.WriteAllText(LogPath, "");
                File.AppendAllText(LogPath, DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff") + " " + message + Environment.NewLine);
            }
        } catch {}
    }
    void Report(string message)
    {
        Log(message);
        try { if (!closing && notify != null) notify(message); } catch {}
    }
    public void Dispose() { closing = true; }
}
}
