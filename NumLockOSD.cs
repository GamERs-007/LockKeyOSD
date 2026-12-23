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
                    using (var app = new OSDContext(!background))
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
        public const uint RIM_TYPEKEYBOARD = 1;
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
            IntPtr handle, uint command, out RAWINPUT data, ref uint size, uint headerSize);

        [DllImport("user32.dll")]
        public static extern bool SetProcessDPIAware();

        [DllImport("user32.dll")]
        public static extern bool DestroyIcon(IntPtr handle);
    }

    // Receives OS-delivered input messages. There is no keyboard hook and no polling.
    internal sealed class InputSink : NativeWindow, IDisposable
    {
        private bool registered;
        public event Action<Keys> LockReleased;
        public event Action SettingsRequested;

        public InputSink()
        {
            CreateHandle(new CreateParams { Caption = Native.WindowCaption });
            var devices = new[] { new Native.RAWINPUTDEVICE {
                UsagePage = 1, Usage = 6, Flags = Native.RIDEV_INPUTSINK, Target = Handle
            }};
            if (!Native.RegisterRawInputDevices(devices, 1, (uint)Marshal.SizeOf(typeof(Native.RAWINPUTDEVICE))))
            {
                int error = Marshal.GetLastWin32Error();
                DestroyHandle();
                throw new Win32Exception(error, "Unable to register the Num Lock input receiver.");
            }
            registered = true;
        }

        protected override void WndProc(ref Message m)
        {
            Keys released = Keys.None;
            if (m.Msg == Native.WM_INPUT)
            {
                Native.RAWINPUT input;
                uint size = (uint)Marshal.SizeOf(typeof(Native.RAWINPUT));
                uint bytes = Native.GetRawInputData(m.LParam, Native.RID_INPUT, out input,
                    ref size, (uint)Marshal.SizeOf(typeof(Native.RAWINPUTHEADER)));
                // Only lock-key releases are acted on; all other input is discarded.
                if (bytes != uint.MaxValue && bytes >= size &&
                    input.Header.Type == Native.RIM_TYPEKEYBOARD &&
                    (input.Keyboard.Flags & Native.RI_KEY_BREAK) != 0)
                {
                    if (input.Keyboard.VKey == Native.VK_NUMLOCK) released = Keys.NumLock;
                    else if (input.Keyboard.VKey == Native.VK_CAPITAL) released = Keys.CapsLock;
                    else if (input.Keyboard.VKey == Native.VK_SCROLL) released = Keys.Scroll;
                }
            }
            else if (m.Msg == Native.WM_OPEN_SETTINGS)
            {
                if (SettingsRequested != null) SettingsRequested();
                return;
            }
            base.WndProc(ref m);
            if (released != Keys.None && LockReleased != null)
                LockReleased(released);
        }

        public void Dispose()
        {
            if (registered)
            {
                var devices = new[] { new Native.RAWINPUTDEVICE {
                    UsagePage = 1, Usage = 6, Flags = Native.RIDEV_REMOVE, Target = IntPtr.Zero
                }};
                Native.RegisterRawInputDevices(devices, 1, (uint)Marshal.SizeOf(typeof(Native.RAWINPUTDEVICE)));
                registered = false;
            }
            if (Handle != IntPtr.Zero) DestroyHandle();
        }
    }

    internal sealed class Preferences
    {
        public bool Num = true, Caps = true, Scroll = true;
        public int Size = 0, Position = 0, Duration = 1;
        public static readonly int[] Durations = { 800, 1200, 1800, 2500 };
        public static readonly float[] Sizes = { 1f, 1.18f, 1.38f };
        private static string FilePath
        {
            get { return Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "settings.ini"); }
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
                        case "Size": p.Size = Math.Max(0, Math.Min(2, n)); break;
                        case "Position": p.Position = Math.Max(0, Math.Min(2, n)); break;
                        case "Duration": p.Duration = Math.Max(0, Math.Min(3, n)); break;
                    }
                }
            }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
            return p;
        }

        public void Save()
        {
            File.WriteAllLines(FilePath, new[] {
                "Num=" + (Num ? 1 : 0), "Caps=" + (Caps ? 1 : 0),
                "Scroll=" + (Scroll ? 1 : 0), "Size=" + Size,
                "Position=" + Position, "Duration=" + Duration
            });
        }
    }

    internal sealed class OSDContext : ApplicationContext
    {
        private const string RunPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string RunName = "NumLockOSD";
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

        public OSDContext(bool openSettings)
        {
            prefs = Preferences.Load();
            sink = new InputSink();
            popup = new Overlay();

            // No timer runs while idle. A lock-key release starts this one-shot
            // delay, then we query the state once after Windows handles the event.
            settle = new System.Windows.Forms.Timer { Interval = 45 };
            settle.Tick += delegate {
                settle.Stop();
                Keys key = pending;
                pending = Keys.None;
                if (key != Keys.None && prefs.Enabled(key)) ShowState(key);
            };
            sink.LockReleased += OnLockReleased;
            sink.SettingsRequested += ShowSettings;

            // Preserve the original version's existing start-with-Windows setting.
            // Upgrade its command to use the background-only flag.
            try { if (IsAutoStart()) SetAutoStart(true); } catch { }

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
            menu.Items.Add(autoStart);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(new ToolStripMenuItem("Exit", null, delegate { ExitThread(); }));
            menu.Opening += delegate {
                try { autoStart.Checked = IsAutoStart(); }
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
            if (!prefs.Enabled(key)) return;
            pending = key;
            settle.Stop();
            settle.Start();
        }

        private void ShowState(Keys key)
        {
            popup.ShowState(key, Control.IsKeyLocked(key), prefs);
        }

        private void ShowSettings()
        {
            if (settings == null || settings.IsDisposed)
                settings = new SettingsForm(prefs, ShowState, IsAutoStart, SetAutoStart);
            settings.RefreshStartup();
            if (settings.WindowState == FormWindowState.Minimized)
                settings.WindowState = FormWindowState.Normal;
            settings.Show();
            settings.Activate();
        }

        private static string StartupPath()
        {
            return "\"" + Application.ExecutablePath + "\"";
        }

        private static string StartupCommand()
        {
            return StartupPath() + " --background";
        }

        private static bool IsAutoStart()
        {
            using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunPath))
            {
                string value = key == null ? null : key.GetValue(RunName) as string;
                return String.Equals(value, StartupCommand(), StringComparison.OrdinalIgnoreCase)
                    || String.Equals(value, StartupPath(), StringComparison.OrdinalIgnoreCase);
            }
        }

        private static void SetAutoStart(bool enabled)
        {
            using (RegistryKey key = Registry.CurrentUser.CreateSubKey(RunPath))
            {
                if (key == null) throw new InvalidOperationException("Cannot open Windows startup settings.");
                if (enabled) key.SetValue(RunName, StartupCommand(), RegistryValueKind.String);
                else key.DeleteValue(RunName, false);
            }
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
        private readonly CheckBox num, caps, scroll, startup;
        private readonly ComboBox size, position, duration, previewKey;
        private bool syncing = true;

        private static readonly Color Background = Color.FromArgb(24, 29, 36);
        private static readonly Color Surface = Color.FromArgb(39, 47, 57);
        private static readonly Color Ink = Color.FromArgb(239, 244, 249);
        private static readonly Color Muted = Color.FromArgb(174, 189, 199);
        private static readonly Color Accent = Color.FromArgb(132, 218, 184);

        public SettingsForm(Preferences preferences, Action<Keys> showPreview,
            Func<bool> readStartup, Action<bool> writeStartup)
        {
            prefs = preferences;
            preview = showPreview;
            getStartup = readStartup;
            setStartup = writeStartup;
            Text = "Lock Key OSD";
            StartPosition = FormStartPosition.CenterScreen;
            AutoScaleDimensions = new SizeF(96, 96);
            AutoScaleMode = AutoScaleMode.Dpi;
            Font = new Font("Segoe UI", 10f);
            BackColor = Background;
            ForeColor = Ink;
            ClientSize = new Size(430, 505);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            ShowIcon = false;

            var root = new TableLayoutPanel {
                Dock = DockStyle.Fill, Padding = new Padding(22, 16, 22, 16),
                ColumnCount = 2, RowCount = 16, Margin = Padding.Empty
            };
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 47));
            root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 53));
            int[] heights = { 42, 7, 24, 30, 30, 30, 12, 24, 38, 38, 38, 12, 36, 8, 38, 43 };
            foreach (int h in heights) root.RowStyles.Add(new RowStyle(SizeType.Absolute, h));
            Controls.Add(root);

            var heading = MakeLabel("Lock Key OSD", Ink, 19f, FontStyle.Bold);
            AddWide(root, heading, 0);
            AddWide(root, MakeLabel("Key notifications", Accent, 10f, FontStyle.Bold), 2);
            num = MakeCheck("Num Lock", prefs.Num);
            caps = MakeCheck("Caps Lock", prefs.Caps);
            scroll = MakeCheck("Scroll Lock", prefs.Scroll);
            AddWide(root, num, 3); AddWide(root, caps, 4); AddWide(root, scroll, 5);

            AddWide(root, MakeLabel("Popup appearance", Accent, 10f, FontStyle.Bold), 7);
            size = MakeCombo(new[] { "Compact", "Standard", "Large" }, prefs.Size);
            position = MakeCombo(new[] { "Bottom right", "Bottom center", "Bottom left" }, prefs.Position);
            duration = MakeCombo(new[] { "0.8 seconds", "1.2 seconds", "1.8 seconds", "2.5 seconds" }, prefs.Duration);
            AddPair(root, "Size", size, 8);
            AddPair(root, "Position", position, 9);
            AddPair(root, "Duration", duration, 10);

            startup = MakeCheck("Start with Windows", false);
            AddWide(root, startup, 12);

            previewKey = MakeCombo(new[] { "Num Lock", "Caps Lock", "Scroll Lock" }, 0);
            AddPair(root, "Preview key", previewKey, 14);
            var buttons = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 6, 0, 0) };
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            buttons.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            var show = MakeButton("Preview", true);
            var close = MakeButton("Close", false);
            show.Margin = new Padding(0, 0, 4, 0);
            close.Margin = new Padding(4, 0, 0, 0);
            buttons.Controls.Add(show, 0, 0); buttons.Controls.Add(close, 1, 0);
            AddWide(root, buttons, 15);

            num.CheckedChanged += SavePreferences;
            caps.CheckedChanged += SavePreferences;
            scroll.CheckedChanged += SavePreferences;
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
            prefs.Num = num.Checked; prefs.Caps = caps.Checked; prefs.Scroll = scroll.Checked;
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

    internal sealed class Overlay : Form
    {
        private readonly System.Windows.Forms.Timer hideTimer;
        private bool active;
        private Keys displayKey = Keys.NumLock;
        private float scale = 1f;

        public Overlay()
        {
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            AutoScaleMode = AutoScaleMode.None;
            BackColor = Color.FromArgb(25, 30, 37);
            DoubleBuffered = true;
            // The OSD timer is active only while the OSD is visible.
            hideTimer = new System.Windows.Forms.Timer { Interval = 1200 };
            hideTimer.Tick += delegate { hideTimer.Stop(); Hide(); };
        }

        protected override bool ShowWithoutActivation { get { return true; } }
        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams p = base.CreateParams;
                // TOOLWINDOW | NOACTIVATE. The popup never takes keyboard focus.
                p.ExStyle |= 0x00000080 | 0x08000000;
                return p;
            }
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == 0x0084) { m.Result = new IntPtr(-1); return; } // HTTRANSPARENT
            if (m.Msg == 0x0021) { m.Result = new IntPtr(3); return; }  // MA_NOACTIVATE
            base.WndProc(ref m);
        }

        public void ShowState(Keys key, bool enabled, Preferences prefs)
        {
            active = enabled;
            displayKey = key;
            using (Graphics g = Graphics.FromHwnd(IntPtr.Zero))
                scale = Math.Max(1f, g.DpiX / 96f) * Preferences.Sizes[prefs.Size];
            int width = (int)Math.Round(158 * scale), height = (int)Math.Round(38 * scale);
            int margin = (int)Math.Round(14 * scale);
            Rectangle work = Screen.FromPoint(Cursor.Position).WorkingArea;
            int x = prefs.Position == 1 ? work.Left + (work.Width - width) / 2 :
                prefs.Position == 2 ? work.Left + margin : work.Right - width - margin;
            Bounds = new Rectangle(x, Math.Max(work.Top, work.Bottom - height - margin), width, height);
            using (GraphicsPath path = RoundedRect(new RectangleF(0, 0, width, height), 8 * scale))
            {
                Region old = Region;
                Region = new Region(path);
                if (old != null) old.Dispose();
            }
            Invalidate();
            if (!Visible) Show();
            Update();
            hideTimer.Stop();
            hideTimer.Interval = Preferences.Durations[prefs.Duration];
            hideTimer.Start();
        }

        private static GraphicsPath RoundedRect(RectangleF bounds, float radius)
        {
            float d = radius * 2;
            var p = new GraphicsPath();
            p.AddArc(bounds.Left, bounds.Top, d, d, 180, 90);
            p.AddArc(bounds.Right-d, bounds.Top, d, d, 270, 90);
            p.AddArc(bounds.Right-d, bounds.Bottom-d, d, d, 0, 90);
            p.AddArc(bounds.Left, bounds.Bottom-d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            g.ScaleTransform(scale, scale);
            g.Clear(Color.FromArgb(25, 30, 37));
            Color accent = active ? Color.FromArgb(104, 222, 175) : Color.FromArgb(176, 189, 201);
            using (var border = new Pen(Color.FromArgb(66, 77, 88), 1))
            using (var borderPath = RoundedRect(new RectangleF(.5f, .5f, 157, 37), 8))
            using (var accentBrush = new SolidBrush(accent))
            using (var labelBrush = new SolidBrush(Color.FromArgb(244, 247, 250)))
            using (var f = new Font("Segoe UI", 12.5f, FontStyle.Regular, GraphicsUnit.Pixel))
            using (var small = new Font("Segoe UI", 11.5f, FontStyle.Bold, GraphicsUnit.Pixel))
            using (var middleLeft = new StringFormat { Alignment = StringAlignment.Near, LineAlignment = StringAlignment.Center })
            {
                g.DrawPath(border, borderPath);
                g.FillEllipse(accentBrush, 10, 16, 6, 6);
                g.DrawString(Preferences.KeyName(displayKey), f, labelBrush, new RectangleF(23, 0, 88, 38), middleLeft);
                RectangleF pill = new RectangleF(112, 8, 38, 22);
                using (var dim = new SolidBrush(active ? Color.FromArgb(38, 62, 53) : Color.FromArgb(48, 56, 65)))
                using (var pillPath = RoundedRect(pill, 6))
                using (var center = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                {
                    g.FillPath(dim, pillPath);
                    g.DrawString(active ? "ON" : "OFF", small, accentBrush, pill, center);
                }
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                hideTimer.Stop();
                hideTimer.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
