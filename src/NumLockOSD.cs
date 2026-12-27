using System;
using System.ComponentModel;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyVersion("3.0.3.0")]
[assembly: System.Reflection.AssemblyFileVersion("3.0.3.0")]
[assembly: System.Reflection.AssemblyTitle("LockKeyOSD")]

namespace NumLockOSD
{
    internal static class Program
    {
        [STAThread]
        private static void Main(string[] args)
        {
            bool background = Array.Exists(args, a => String.Equals(a, "--background", StringComparison.OrdinalIgnoreCase));
            bool first;
            using (var instance = new Mutex(true, @"Local\NumLockOSD_2026", out first))
            {
                if (!first)
                {
                    if (!background)
                    {
                        IntPtr existing = Native.FindWindow(null, Native.WindowCaption);
                        if (existing != IntPtr.Zero)
                            Native.PostMessage(existing, Native.WM_OPEN_SETTINGS, IntPtr.Zero, IntPtr.Zero);
                        else
                            MessageBox.Show("Lock Key OSD is already running. Look in the system tray.", "Lock Key OSD");
                    }
                    return;
                }
                try
                {
                    Native.SetProcessDPIAware();
                    Application.EnableVisualStyles();
                    Application.SetCompatibleTextRenderingDefault(false);
                    bool diagnostics = Array.Exists(args, a => String.Equals(a, "--fn12-diagnostics", StringComparison.OrdinalIgnoreCase));
                    bool enableFn = diagnostics || Array.Exists(args, a => String.Equals(a, "--enable-fn12", StringComparison.OrdinalIgnoreCase));
                    using (var app = new OSDContext(!background, enableFn, diagnostics))
                        Application.Run(app);
                }
                catch (Exception ex)
                {
                    MessageBox.Show(ex.Message, "NumLock OSD", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }

    internal static class Native
    {
        public const int WM_INPUT = 0x00FF;
        public const uint RID_INPUT = 0x10000003;
        public const uint RIDEV_INPUTSINK = 0x100;
        public const uint RIDEV_REMOVE = 0x1;
        public const uint RIM_TYPEKEYBOARD = 1, RIM_TYPEHID = 2;
        public const ushort RI_KEY_BREAK = 1;
        public const ushort VK_NUMLOCK = 0x90, VK_CAPITAL = 0x14, VK_SCROLL = 0x91;
        public const int WM_OPEN_SETTINGS = 0x8001;
        public const string WindowCaption = "NumLockOSD input receiver";

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        public static extern IntPtr FindWindow(string className, string windowName);
        [DllImport("user32.dll")]
        public static extern bool PostMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam);
        [DllImport("dwmapi.dll")]
        public static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTDEVICE
        {
            public ushort UsagePage, Usage;
            public uint Flags;
            public IntPtr Target;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUTHEADER
        {
            public uint Type, Size;
            public IntPtr Device, WParam;
        }

        [StructLayout(LayoutKind.Sequential)]
        public struct RAWKEYBOARD
        {
            public ushort MakeCode, Flags, Reserved, VKey;
            public uint Message, ExtraInformation;
        }

        // Only keyboard input is registered, so the keyboard member is sufficient.
        [StructLayout(LayoutKind.Sequential)]
        public struct RAWINPUT
        {
            public RAWINPUTHEADER Header;
            public RAWKEYBOARD Keyboard;
        }

        [DllImport("user32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        public static extern bool RegisterRawInputDevices(
            [In] RAWINPUTDEVICE[] devices, uint count, uint size);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint GetRawInputData(
            IntPtr handle, uint command, IntPtr data, ref uint size, uint headerSize);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr handle);
    }

    // One OS message receiver for keyboard lock releases and the optional radio HID.
    internal sealed class InputSink : NativeWindow, IDisposable
    {
        private bool registered, radioRegistered;
        private IntPtr buffer;
        private int capacity = 256;
        public event Action<Keys> LockReleased;
        public event Action<IntPtr> F12Released;
        public event Action SettingsRequested;
        public event Action<IntPtr, uint, uint> RadioReport;
        public bool RadioAvailable { get { return radioRegistered; } }

        public InputSink()
        {
            CreateHandle(new CreateParams { Caption = Native.WindowCaption });
            if (!Register(6, false)) {
                int error = Marshal.GetLastWin32Error();
                DestroyHandle();
                throw new Win32Exception(error, "Unable to register lock-key input.");
            }
            registered = true;
            buffer = Marshal.AllocHGlobal(capacity);
        }

        public void SetRadioEnabled(bool enabled)
        {
            if (enabled == radioRegistered) return;
            if (enabled) radioRegistered = Register(12, false);
            else { Register(12, true); radioRegistered = false; }
        }

        private bool Register(ushort usage, bool remove)
        {
            var devices = new[] { new Native.RAWINPUTDEVICE {
                UsagePage=1, Usage=usage, Flags=remove ? Native.RIDEV_REMOVE : Native.RIDEV_INPUTSINK,
                Target=remove ? IntPtr.Zero : Handle
            }};
            return Native.RegisterRawInputDevices(devices, 1, (uint)Marshal.SizeOf(typeof(Native.RAWINPUTDEVICE)));
        }

        protected override void WndProc(ref Message m)
        {
            Keys released = Keys.None;
            if (m.Msg == Native.WM_INPUT && buffer != IntPtr.Zero)
            {
                uint size = 0, header = (uint)Marshal.SizeOf(typeof(Native.RAWINPUTHEADER));
                if (Native.GetRawInputData(m.LParam, Native.RID_INPUT, IntPtr.Zero, ref size, header) != uint.MaxValue &&
                    size >= header && size <= 65536)
                {
                    if (size > capacity) {
                        buffer = Marshal.ReAllocHGlobal(buffer, new IntPtr((int)size));
                        capacity = (int)size;
                    }
                    uint bytes = Native.GetRawInputData(m.LParam, Native.RID_INPUT, buffer, ref size, header);
                    if (bytes == size) {
                        uint type = unchecked((uint)Marshal.ReadInt32(buffer));
                        if (type == Native.RIM_TYPEKEYBOARD && size >= header + 16) {
                            ushort flags = unchecked((ushort)Marshal.ReadInt16(buffer,(int)header+2));
                            ushort key = unchecked((ushort)Marshal.ReadInt16(buffer,(int)header+6));
                            if ((flags & Native.RI_KEY_BREAK) != 0) {
                                if (key == Native.VK_NUMLOCK) released = Keys.NumLock;
                                else if (key == Native.VK_CAPITAL) released = Keys.CapsLock;
                                else if (key == Native.VK_SCROLL) released = Keys.Scroll;
                                else if (key == 0x7B && F12Released != null) F12Released(Marshal.ReadIntPtr(buffer, 8));
                            }
                        } else if (type == Native.RIM_TYPEHID && RadioReport != null) {
                            try { RadioReport(buffer, size, header); } catch { }
                        }
                    }
                }
            }
            else if (m.Msg == Native.WM_OPEN_SETTINGS)
            {
                if (SettingsRequested != null) SettingsRequested();
                return;
            }
            base.WndProc(ref m);
            if (released != Keys.None && LockReleased != null) LockReleased(released);
        }

        public void Dispose()
        {
            if (radioRegistered) Register(12, true);
            if (registered) Register(6, true);
            registered = radioRegistered = false;
            if (Handle != IntPtr.Zero) DestroyHandle();
            if (buffer != IntPtr.Zero) { Marshal.FreeHGlobal(buffer); buffer = IntPtr.Zero; }
        }
    }

    internal sealed class Preferences
    {
        public bool Num = true, Caps = true, Scroll = true, Fn12 = false;
        public int Size = 0, Position = 1, Duration = 4;
        public static readonly int[] Durations = { 800, 1200, 1800, 2500, 2000 };
        public static readonly float[] Sizes = { 1f, 0.8f, 1.2f };
        private static string FilePath
        {
            get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "NumLockOSD", "settings.ini"); }
        }

        public bool Enabled(Keys key)
        {
            if (key == Keys.NumLock) return Num;
            if (key == Keys.CapsLock) return Caps;
            return key == Keys.Scroll && Scroll;
        }

        public static string KeyName(Keys key)
        {
            if (key == Keys.NumLock) return "Num Lock";
            if (key == Keys.CapsLock) return "Caps Lock";
            return "Scroll Lock";
        }

        public static Preferences Load()
        {
            var p = new Preferences();
            try
            {
                if (!File.Exists(FilePath)) return p;
                bool version3 = false;
                foreach (string line in File.ReadAllLines(FilePath))
                {
                    string[] pair = line.Split(new[] { '=' }, 2);
                    if (pair.Length != 2) continue;
                    int n;
                    if (!Int32.TryParse(pair[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out n)) continue;
                    switch (pair[0])
                    {
                        case "Num": p.Num = n != 0; break;
                        case "Caps": p.Caps = n != 0; break;
                        case "Scroll": p.Scroll = n != 0; break;
                        case "Fn12": p.Fn12 = n != 0; break;
                        case "StyleVersion": version3 = n >= 3; break;
                        case "Size": p.Size = Math.Max(0, Math.Min(2, n)); break;
                        case "Position": p.Position = Math.Max(0, Math.Min(2, n)); break;
                        case "Duration": p.Duration = Math.Max(0, Math.Min(4, n)); break;
                    }
                }
                if (!version3) { p.Size = 0; p.Position = 1; p.Duration = 4; }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return p;
        }

        public void Save()
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath));
            File.WriteAllLines(FilePath, new[] {
                "StyleVersion=3", "Fn12=" + (Fn12 ? 1 : 0),
                "Num=" + (Num ? 1 : 0), "Caps=" + (Caps ? 1 : 0),
                "Scroll=" + (Scroll ? 1 : 0), "Size=" + Size,
                "Position=" + Position, "Duration=" + Duration
            });
        }
    }

    internal sealed class OSDContext : ApplicationContext
    {
        private const string TaskName = "LockKeyOSD-v3-Logon";
        private readonly FnLockController fn;
        private readonly ToastCoordinator coordinator;
        private uint lastLockRequest;
        private bool pendingPreview;
        private readonly InputSink sink;
        private readonly Overlay popup;
        private readonly NotifyIcon icon;
        private readonly Icon trayGraphic;
        private readonly ContextMenuStrip menu;
        private readonly ToolStripMenuItem autoStart;
        private readonly System.Windows.Forms.Timer settle;
        private readonly Preferences prefs;
        private SettingsForm settings;
        private Keys pending = Keys.None;
        private bool disposed;

        public OSDContext(bool openSettings, bool enableFnForTest, bool diagnostics)
        {
            prefs = Preferences.Load();
            if (enableFnForTest) prefs.Fn12 = true;
            sink = new InputSink();
            popup = new Overlay();
            IntPtr popupHandle = popup.Handle;
            fn = new FnLockController(ReportFnError, diagnostics);
            coordinator = new ToastCoordinator(OnGHelperToastShown);
            popup.VisibleChanged += OnPopupVisibilityChanged;
            sink.RadioReport += fn.HandleReport;
            if (diagnostics) sink.F12Released += fn.RecordF12Release;
            sink.SetRadioEnabled(prefs.Fn12);
            if (diagnostics) fn.RecordStartup(sink.RadioAvailable);

            // No timer runs while idle. A lock-key release starts this one-shot
            // delay, then we query the state once after Windows handles the event.
            settle = new System.Windows.Forms.Timer { Interval = 45 };
            settle.Tick += delegate {
                settle.Stop();
                Keys key = pending;
                bool preview = pendingPreview;
                pending = Keys.None;
                pendingPreview = false;
                if (key != Keys.None && (preview || prefs.Enabled(key))) {
                    // If the old toast could not be hidden, or a new G-Helper
                    // toast arrived before this timer ran, never overpaint it.
                    if (coordinator.HasVisibleGHelperToast()) {
                        popup.Hide();
                        ToastCoordinator.Log("LockKey toast skipped: native toast still visible.");
                    } else {
                        popup.ShowState(key, Control.IsKeyLocked(key), prefs);
                    }
                }
                if (!popup.Visible) coordinator.StopWatching();
            };
            sink.LockReleased += OnLockReleased;
            sink.SettingsRequested += ShowSettings;

            // The test copy never changes the legacy startup registry value.

            menu = new ContextMenuStrip();
            autoStart = new ToolStripMenuItem("Start with Windows");
            autoStart.Click += delegate {
                try {
                    SetAutoStart(!IsAutoStart());
                    autoStart.Checked = IsAutoStart();
                    if (settings != null) settings.RefreshStartup();
                }
                catch (Exception ex) { MessageBox.Show(ex.Message, "Lock Key OSD"); }
            };
            menu.Items.Add(new ToolStripMenuItem("Settings", null, delegate { ShowSettings(); }));
            menu.Items.Add(new ToolStripMenuItem("Show Num Lock state", null, delegate { ShowState(Keys.NumLock); }));
            menu.Items.Add(new ToolStripMenuItem("Test G-Helper Fn Lock", null, delegate { if (prefs.Fn12) fn.QueueToggle(); else ReportFnError("Enable Fn+F12 integration in settings first."); }));
            menu.Items.Add(autoStart);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Exit", null, delegate { ExitThread(); }));
            menu.Opening += delegate {
                try { autoStart.Enabled = IsInstalled(); autoStart.Checked = IsAutoStart(); }
                catch { autoStart.Checked = false; }
            };

            trayGraphic = CreateTrayGraphic();
            icon = new NotifyIcon {
                Icon = trayGraphic, Text = "Lock Key OSD - double-click for settings",
                Visible = true, ContextMenuStrip = menu
            };
            icon.DoubleClick += delegate { ShowSettings(); };
            if (openSettings) ShowSettings();
        }

        private void OnLockReleased(Keys key)
        {
            if (prefs.Enabled(key)) QueueState(key, false);
        }

        private void ShowState(Keys key)
        {
            QueueState(key, true);
        }

        private void QueueState(Keys key, bool preview)
        {
            lastLockRequest = unchecked((uint)Environment.TickCount);
            pending = key;
            pendingPreview = preview;
            coordinator.StartWatching();
            coordinator.HideVisibleGHelperToasts();
            settle.Stop();
            settle.Start();
        }

        private void OnGHelperToastShown(uint eventTime)
        {
            // The event timestamp and Environment.TickCount both use system
            // uptime. A queued event older than this LockKey request is ignored.
            if (unchecked((int)(eventTime-lastLockRequest)) < 0) return;
            if (pending == Keys.None && !popup.Visible) return;
            pending = Keys.None;
            pendingPreview = false;
            settle.Stop();
            popup.Hide();
            coordinator.StopWatching();
            ToastCoordinator.Log("Latest toast wins: LockKey dismissed.");
        }

        private void OnPopupVisibilityChanged(object sender, EventArgs e)
        {
            if (!popup.Visible && pending == Keys.None) coordinator.StopWatching();
        }

        private void ShowSettings()
        {
            if (settings == null || settings.IsDisposed)
                settings = new SettingsForm(prefs, ShowState, IsAutoStart, SetAutoStart, SetFnEnabled, IsInstalled());
            settings.RefreshStartup();
            if (settings.WindowState == FormWindowState.Minimized)
                settings.WindowState = FormWindowState.Normal;
            settings.Show();
            settings.Activate();
        }

        private void SetFnEnabled(bool enabled)
        {
            prefs.Fn12 = enabled;
            sink.SetRadioEnabled(enabled);
            if (enabled && !sink.RadioAvailable) ReportFnError("Could not register wireless-radio HID.");
        }

        private void ReportFnError(string error)
        {
            try {
                if (!disposed && popup.IsHandleCreated)
                    popup.BeginInvoke((MethodInvoker)delegate {
                        if (!disposed && icon != null && !FnLockController.BlockNotifications())
                            icon.ShowBalloonTip(3500, "Lock Key OSD", error, ToolTipIcon.Warning);
                    });
            } catch { }
        }

        private static bool IsInstalled()
        {
            string expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "LockKeyOSD", "NumLockOSD.exe");
            return String.Equals(Application.ExecutablePath, expected, StringComparison.OrdinalIgnoreCase);
        }

        private static dynamic GetStartupTask()
        {
            if (!IsInstalled()) return null;
            Type type = Type.GetTypeFromProgID("Schedule.Service");
            if (type == null) return null;
            dynamic service = Activator.CreateInstance(type);
            service.Connect();
            dynamic folder = service.GetFolder("\\");
            return folder.GetTask(TaskName);
        }

        private static bool IsAutoStart()
        {
            try { dynamic task = GetStartupTask(); return task != null && (bool)task.Enabled; }
            catch { return false; }
        }

        private static void SetAutoStart(bool enabled)
        {
            dynamic task = GetStartupTask();
            if (task == null) throw new InvalidOperationException("Install the app to enable automatic startup.");
            task.Enabled = enabled;
        }

        private static Icon CreateTrayGraphic()
        {
            using (var image = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(image))
            using (var font = new Font("Segoe UI", 18f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var fill = new SolidBrush(Color.FromArgb(27, 35, 44)))
            using (var ink = new SolidBrush(Color.FromArgb(160, 224, 232)))
            using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);
                g.FillEllipse(fill, 1, 1, 30, 30);
                g.DrawString("L", font, ink, new RectangleF(0, 0, 32, 32), center);
                IntPtr h = image.GetHicon();
                try { using (var temporary = Icon.FromHandle(h)) return (Icon)temporary.Clone(); }
                finally { Native.DestroyIcon(h); }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && !disposed)
            {
                disposed = true;
                sink.LockReleased -= OnLockReleased;
                sink.RadioReport -= fn.HandleReport;
                sink.F12Released -= fn.RecordF12Release;
                fn.Dispose();
                popup.VisibleChanged -= OnPopupVisibilityChanged;
                coordinator.Dispose();
                sink.SettingsRequested -= ShowSettings;
                settle.Stop();
                settle.Dispose();
                sink.Dispose();
                if (settings != null) settings.Dispose();
                icon.Visible = false;
                icon.Dispose();
                menu.Dispose();
                trayGraphic.Dispose();
                popup.Dispose();
            }
            base.Dispose(disposing);
        }
    }

    internal sealed class SettingsForm : Form
    {
        private readonly Preferences prefs;
        private readonly Action<Keys> preview;
        private readonly Func<bool> getStartup;
        private readonly Action<bool> setStartup;
        private readonly CheckBox num, caps, scroll, fn12, startup;
        private readonly Action<bool> setFn;
        private readonly ComboBox size, position, duration, previewKey;
        private bool syncing = true;

        private static readonly Color Background = Color.FromArgb(27, 27, 27);
        private static readonly Color Surface = Color.FromArgb(48, 48, 48);
        private static readonly Color Ink = Color.FromArgb(239, 244, 249);
        private static readonly Color Muted = Color.FromArgb(174, 189, 199);
        private static readonly Color Accent = Color.FromArgb(70, 170, 226);

        public SettingsForm(Preferences preferences, Action<Keys> showPreview,
            Func<bool> readStartup, Action<bool> writeStartup, Action<bool> changeFn, bool installed)
        {
            prefs = preferences;
            preview = showPreview;
            getStartup = readStartup;
            setStartup = writeStartup;
            setFn = changeFn;
            Text = "Lock Key OSD";
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10f);
            BackColor = Background;
            ForeColor = Ink;
            ClientSize = new Size(455, 550);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            ShowIcon = false;

            var root = new TableLayoutPanel {
                Dock = DockStyle.Fill, Padding = new Padding(22, 16, 22, 16),
                ColumnCount = 2, RowCount = 17, Margin = Padding.Empty
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 47));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 53));
            int[] heights = { 42, 7, 24, 30, 30, 30, 32, 12, 24, 38, 38, 38, 12, 36, 8, 38, 43 };
            foreach (int h in heights) root.RowStyles.Add(new RowStyle(SizeType.Absolute, h));
            Controls.Add(root);

            var heading = MakeLabel("Lock Key OSD", Ink, 19f, FontStyle.Bold);
            AddWide(root, heading, 0);
            AddWide(root, MakeLabel("Key notifications", Accent, 10f, FontStyle.Bold), 2);
            num = MakeCheck("Num Lock", prefs.Num);
            caps = MakeCheck("Caps Lock", prefs.Caps);
            scroll = MakeCheck("Scroll Lock", prefs.Scroll);
            AddWide(root, num, 3); AddWide(root, caps, 4); AddWide(root, scroll, 5);
            fn12 = MakeCheck("Fn+F12: G-Helper Fn Lock", prefs.Fn12);
            AddWide(root, fn12, 6);

            AddWide(root, MakeLabel("Popup appearance", Accent, 10f, FontStyle.Bold), 8);
            size = MakeCombo(new[] { "Match G-Helper", "Compact", "Large" }, prefs.Size);
            position = MakeCombo(new[] { "Bottom right", "Match G-Helper", "Bottom left" }, prefs.Position);
            duration = MakeCombo(new[] { "0.8 seconds", "1.2 seconds", "1.8 seconds", "2.5 seconds", "2.0 seconds (G-Helper)" }, prefs.Duration);
            AddPair(root, "Size", size, 9);
            AddPair(root, "Position", position, 10);
            AddPair(root, "Duration", duration, 11);

            startup = MakeCheck(installed ? "Start with Windows" : "Start with Windows (available after install)", false);
            startup.Enabled = installed;
            AddWide(root, startup, 13);

            previewKey = MakeCombo(new[] { "Num Lock", "Caps Lock", "Scroll Lock" }, 0);
            AddPair(root, "Preview key", previewKey, 15);
            var buttons = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 6, 0, 0) };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            var show = MakeButton("Preview", true);
            var close = MakeButton("Close", false);
            show.Margin = new Padding(0, 0, 4, 0);
            close.Margin = new Padding(4, 0, 0, 0);
            buttons.Controls.Add(show, 0, 0); buttons.Controls.Add(close, 1, 0);
            AddWide(root, buttons, 16);

            num.CheckedChanged += SavePreferences;
            caps.CheckedChanged += SavePreferences;
            scroll.CheckedChanged += SavePreferences;
            fn12.CheckedChanged += delegate { if (!syncing) { setFn(fn12.Checked); SavePreferences(fn12, EventArgs.Empty); } };
            size.SelectedIndexChanged += SavePreferences;
            position.SelectedIndexChanged += SavePreferences;
            duration.SelectedIndexChanged += SavePreferences;
            startup.CheckedChanged += StartupChanged;
            show.Click += delegate {
                Keys key = previewKey.SelectedIndex == 0 ? Keys.NumLock :
                    previewKey.SelectedIndex == 1 ? Keys.CapsLock : Keys.Scroll;
                preview(key);
            };
            close.Click += delegate { Hide(); };
            CancelButton = close;
            FormClosing += delegate(object sender, FormClosingEventArgs e) {
                if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; Hide(); }
            };
            syncing = false;
            RefreshStartup();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try
            {
                int dark = 1;
                if (Native.DwmSetWindowAttribute(Handle, 20, ref dark, 4) != 0)
                    Native.DwmSetWindowAttribute(Handle, 19, ref dark, 4);
            }
            catch { }
        }

        private static Label MakeLabel(string text, Color color, float fontSize, FontStyle style)
        {
            return new Label {
                Text = text, ForeColor = color, Font = new Font("Segoe UI", fontSize, style),
                Dock = DockStyle.Fill, TextAlign = ContentAlignment.MiddleLeft, Margin = Padding.Empty
            };
        }

        private static CheckBox MakeCheck(string text, bool value)
        {
            var c = new CheckBox {
                Text = text, Checked = value, ForeColor = Ink, BackColor = Background,
                FlatStyle = FlatStyle.Flat, Dock = DockStyle.Fill, Margin = new Padding(0, 1, 0, 1),
                UseVisualStyleBackColor = false, TabStop = true
            };
            c.FlatAppearance.CheckedBackColor = Surface;
            c.FlatAppearance.BorderColor = Muted;
            return c;
        }

        private static ComboBox MakeCombo(string[] choices, int selected)
        {
            var c = new ComboBox {
                DropDownStyle = ComboBoxStyle.DropDownList,
                BackColor = Surface, ForeColor = Ink, FlatStyle = FlatStyle.Flat,
                Dock = DockStyle.Fill, Margin = new Padding(0, 4, 0, 3),
                IntegralHeight = true
            };
            c.Items.AddRange(choices);
            c.SelectedIndex = selected;
            return c;
        }

        private static Button MakeButton(string text, bool primary)
        {
            var b = new Button {
                Text = text, Dock = DockStyle.Fill, FlatStyle = FlatStyle.Flat,
                UseVisualStyleBackColor = false,
                BackColor = primary ? Accent : Surface, ForeColor = primary ? Background : Ink,
                Font = new Font("Segoe UI", 10f, FontStyle.Bold)
            };
            b.FlatAppearance.BorderSize = 0;
            return b;
        }

        private static void AddWide(TableLayoutPanel root, Control c, int row)
        {
            root.Controls.Add(c, 0, row);
            root.SetColumnSpan(c, 2);
        }

        private static void AddPair(TableLayoutPanel root, string label, Control c, int row)
        {
            root.Controls.Add(MakeLabel(label, Ink, 10f, FontStyle.Regular), 0, row);
            root.Controls.Add(c, 1, row);
        }

        private void SavePreferences(object sender, EventArgs e)
        {
            if (syncing) return;
            prefs.Num = num.Checked; prefs.Caps = caps.Checked; prefs.Scroll = scroll.Checked; prefs.Fn12 = fn12.Checked;
            prefs.Size = Math.Max(0, size.SelectedIndex);
            prefs.Position = Math.Max(0, position.SelectedIndex);
            prefs.Duration = Math.Max(0, duration.SelectedIndex);
            try { prefs.Save(); }
            catch (Exception ex) { MessageBox.Show("Unable to save settings: " + ex.Message, "Lock Key OSD"); }
        }

        public void RefreshStartup()
        {
            syncing = true;
            try { startup.Checked = getStartup(); }
            catch { startup.Checked = false; }
            finally { syncing = false; }
        }

        private void StartupChanged(object sender, EventArgs e)
        {
            if (syncing) return;
            try { setStartup(startup.Checked); }
            catch (Exception ex) { MessageBox.Show(ex.Message, "Lock Key OSD"); }
            RefreshStartup();
        }
    }

}
