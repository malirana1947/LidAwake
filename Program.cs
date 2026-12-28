using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

namespace LidAwake
{
    static class NativeMethods
    {
        [Flags]
        public enum EXECUTION_STATE : uint
        {
            ES_SYSTEM_REQUIRED = 0x00000001,
            ES_DISPLAY_REQUIRED = 0x00000002,
            ES_CONTINUOUS = 0x80000000
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Auto, SetLastError = true)]
        public static extern EXECUTION_STATE SetThreadExecutionState(EXECUTION_STATE esFlags);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        public static extern bool DestroyIcon(IntPtr handle);
    }

    internal struct LidPolicy
    {
        public int AcIndex;
        public int DcIndex;

        public LidPolicy(int ac, int dc)
        {
            AcIndex = ac;
            DcIndex = dc;
        }
    }

    internal class LidAwakeContext : ApplicationContext
    {
        private const string AppName = "LidAwake";
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string SubButtonsGuid = "SUB_BUTTONS";
        private const string LidActionGuid = "LIDACTION";

        private readonly NotifyIcon _trayIcon;
        private readonly ToolStripMenuItem _statusItem;
        private readonly ToolStripMenuItem _toggleItem;
        private readonly ToolStripMenuItem _startupItem;
        private readonly Icon _iconOn;
        private readonly Icon _iconOff;
        private readonly string _stateFilePath;

        private bool _isEnabled;
        private LidPolicy? _savedOriginal;
        private bool _shownHardwareNote;

        public LidAwakeContext()
        {
            string appDataDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                AppName
            );
            Directory.CreateDirectory(appDataDir);
            _stateFilePath = Path.Combine(appDataDir, "original_lid_policy.txt");

            _iconOn = CreateTrayIcon(true);
            _iconOff = CreateTrayIcon(false);

            // Recover original policy if previous instance exited abnormally while ON
            _savedOriginal = LoadSavedPolicy();

            _statusItem = new ToolStripMenuItem("Status: OFF (Normal lid behavior)")
            {
                Enabled = false
            };

            _toggleItem = new ToolStripMenuItem("Keep Running When Lid Closed")
            {
                CheckOnClick = false
            };
            _toggleItem.Click += (s, e) => Toggle();

            _startupItem = new ToolStripMenuItem("Start with Windows")
            {
                Checked = IsStartupEnabled()
            };
            _startupItem.Click += (s, e) => ToggleStartup();

            var exitItem = new ToolStripMenuItem("Exit (Restore Normal)");
            exitItem.Click += (s, e) => ExitApplication();

            var menu = new ContextMenuStrip();
            menu.Items.Add(_statusItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(_toggleItem);
            menu.Items.Add(_startupItem);
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add(exitItem);

            _trayIcon = new NotifyIcon
            {
                Icon = _iconOff,
                ContextMenuStrip = menu,
                Text = "LidAwake: OFF (Click to keep running)",
                Visible = true
            };

            _trayIcon.MouseClick += (s, e) =>
            {
                if (e.Button == MouseButtons.Left)
                {
                    Toggle();
                }
            };

            SystemEvents.SessionEnding += OnSessionEnding;
            Application.ApplicationExit += OnApplicationExit;

            // If a previous crashed session left lid action overridden, restore cleanly on start
            if (_savedOriginal.HasValue)
            {
                ApplyLidPolicy(_savedOriginal.Value.AcIndex, _savedOriginal.Value.DcIndex);
                DeleteSavedPolicy();
                _savedOriginal = null;
            }

            UpdateUi();
        }

        private void Toggle()
        {
            if (_isEnabled)
            {
                Disable();
            }
            else
            {
                Enable();
            }
        }

        private void Enable()
        {
            try
            {
                LidPolicy current = ReadCurrentLidPolicy();
                _savedOriginal = current;
                SavePolicy(current);

                ApplyLidPolicy(0, 0);

                // Keep both system and display pipeline awake while enabled
                NativeMethods.SetThreadExecutionState(
                    NativeMethods.EXECUTION_STATE.ES_CONTINUOUS |
                    NativeMethods.EXECUTION_STATE.ES_SYSTEM_REQUIRED |
                    NativeMethods.EXECUTION_STATE.ES_DISPLAY_REQUIRED
                );

                _isEnabled = true;
                UpdateUi();

                string tipText = _shownHardwareNote
                    ? "Laptop and display pipeline will stay active even when the lid is closed."
                    : "Laptop & display pipeline stay active when lid closes. Note: some laptops still dim the physical panel in firmware.";
                _shownHardwareNote = true;
                _trayIcon.ShowBalloonTip(3000, "LidAwake: ON", tipText, ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                _trayIcon.ShowBalloonTip(4000, "LidAwake Error", "Could not enable: " + ex.Message, ToolTipIcon.Error);
            }
        }

        private void Disable()
        {
            try
            {
                RestoreOriginalPolicy();
                NativeMethods.SetThreadExecutionState(NativeMethods.EXECUTION_STATE.ES_CONTINUOUS);

                _isEnabled = false;
                UpdateUi();

                _trayIcon.ShowBalloonTip(2500, "LidAwake: OFF", "Normal lid-close behavior restored.", ToolTipIcon.Info);
            }
            catch (Exception ex)
            {
                _trayIcon.ShowBalloonTip(4000, "LidAwake Error", "Could not restore policy: " + ex.Message, ToolTipIcon.Error);
            }
        }

        private void RestoreOriginalPolicy()
        {
            LidPolicy target = _savedOriginal ?? new LidPolicy(1, 1); // Fallback to Sleep (1) if unknown
            ApplyLidPolicy(target.AcIndex, target.DcIndex);
            DeleteSavedPolicy();
            _savedOriginal = null;
        }

        private void UpdateUi()
        {
            if (_isEnabled)
            {
                _trayIcon.Icon = _iconOn;
                _trayIcon.Text = "LidAwake: ON (Lid close keeps running)";
                _statusItem.Text = "Status: ON (Keeping system & display active)";
                _toggleItem.Checked = true;
            }
            else
            {
                _trayIcon.Icon = _iconOff;
                _trayIcon.Text = "LidAwake: OFF (Click to keep running)";
                _statusItem.Text = "Status: OFF (Normal lid behavior)";
                _toggleItem.Checked = false;
            }
        }

        private void ToggleStartup()
        {
            try
            {
                bool enable = !_startupItem.Checked;
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true))
                {
                    if (key == null) return;
                    if (enable)
                    {
                        key.SetValue(AppName, "\"" + Application.ExecutablePath + "\"");
                    }
                    else
                    {
                        key.DeleteValue(AppName, false);
                    }
                }
                _startupItem.Checked = enable;
            }
            catch (Exception ex)
            {
                _trayIcon.ShowBalloonTip(3500, "LidAwake Error", "Startup setting failed: " + ex.Message, ToolTipIcon.Error);
            }
        }

        private static bool IsStartupEnabled()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, false))
                {
                    return key != null && key.GetValue(AppName) != null;
                }
            }
            catch
            {
                return false;
            }
        }

        private static LidPolicy ReadCurrentLidPolicy()
        {
            string output = RunPowerCfg("/qh SCHEME_CURRENT " + SubButtonsGuid + " " + LidActionGuid);
            Match acMatch = Regex.Match(output, @"Current AC Power Setting Index:\s*0x([0-9a-fA-F]+)");
            Match dcMatch = Regex.Match(output, @"Current DC Power Setting Index:\s*0x([0-9a-fA-F]+)");

            if (!acMatch.Success || !dcMatch.Success)
            {
                throw new InvalidOperationException("Unable to read current LIDACTION values from powercfg.");
            }

            int ac = Convert.ToInt32(acMatch.Groups[1].Value, 16);
            int dc = Convert.ToInt32(dcMatch.Groups[1].Value, 16);
            return new LidPolicy(ac, dc);
        }

        private static void ApplyLidPolicy(int acIndex, int dcIndex)
        {
            RunPowerCfg("/setacvalueindex SCHEME_CURRENT " + SubButtonsGuid + " " + LidActionGuid + " " + acIndex);
            RunPowerCfg("/setdcvalueindex SCHEME_CURRENT " + SubButtonsGuid + " " + LidActionGuid + " " + dcIndex);
            RunPowerCfg("/setactive SCHEME_CURRENT");
        }

        private static string RunPowerCfg(string arguments)
        {
            var psi = new ProcessStartInfo
            {
                FileName = "powercfg.exe",
                Arguments = arguments,
                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using (Process proc = Process.Start(psi))
            {
                if (proc == null)
                {
                    throw new InvalidOperationException("Failed to start powercfg.exe");
                }
                string stdout = proc.StandardOutput.ReadToEnd();
                string stderr = proc.StandardError.ReadToEnd();
                proc.WaitForExit(5000);

                if (proc.ExitCode != 0)
                {
                    string msg = string.IsNullOrWhiteSpace(stderr) ? stdout.Trim() : stderr.Trim();
                    throw new InvalidOperationException("powercfg exited with code " + proc.ExitCode + ": " + msg);
                }
                return stdout;
            }
        }

        private void SavePolicy(LidPolicy policy)
        {
            File.WriteAllText(_stateFilePath, policy.AcIndex + "," + policy.DcIndex);
        }

        private LidPolicy? LoadSavedPolicy()
        {
            try
            {
                if (!File.Exists(_stateFilePath)) return null;
                string[] parts = File.ReadAllText(_stateFilePath).Trim().Split(',');
                if (parts.Length == 2)
                {
                    int ac, dc;
                    if (int.TryParse(parts[0], out ac) && int.TryParse(parts[1], out dc))
                    {
                        return new LidPolicy(ac, dc);
                    }
                }
            }
            catch { }
            return null;
        }

        private void DeleteSavedPolicy()
        {
            try
            {
                if (File.Exists(_stateFilePath))
                {
                    File.Delete(_stateFilePath);
                }
            }
            catch { }
        }

        private void SafeCleanup()
        {
            if (_isEnabled || _savedOriginal.HasValue)
            {
                try { RestoreOriginalPolicy(); } catch { }
                try { NativeMethods.SetThreadExecutionState(NativeMethods.EXECUTION_STATE.ES_CONTINUOUS); } catch { }
                _isEnabled = false;
            }
        }

        private void OnSessionEnding(object sender, SessionEndingEventArgs e)
        {
            SafeCleanup();
        }

        private void OnApplicationExit(object sender, EventArgs e)
        {
            SafeCleanup();
        }

        private void ExitApplication()
        {
            SafeCleanup();
            _trayIcon.Visible = false;
            SystemEvents.SessionEnding -= OnSessionEnding;
            Application.ApplicationExit -= OnApplicationExit;
            ExitThread();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                SafeCleanup();
                _trayIcon.Dispose();
                _iconOn.Dispose();
                _iconOff.Dispose();
            }
            base.Dispose(disposing);
        }

        private static Icon CreateTrayIcon(bool active)
        {
            const int size = 32;
            using (var bmp = new Bitmap(size, size))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.Transparent);

                Color frameColor = active ? Color.FromArgb(20, 184, 118) : Color.FromArgb(130, 140, 155);
                Color screenColor = active ? Color.FromArgb(52, 232, 158) : Color.FromArgb(62, 68, 78);
                Color baseColor = active ? Color.FromArgb(16, 138, 90) : Color.FromArgb(95, 102, 114);

                // Laptop lid / screen
                using (var frameBrush = new SolidBrush(frameColor))
                using (var screenBrush = new SolidBrush(screenColor))
                using (var baseBrush = new SolidBrush(baseColor))
                {
                    // Outer lid rounded rect
                    FillRoundedRect(g, frameBrush, new Rectangle(4, 5, 24, 17), 3);
                    // Inner screen
                    FillRoundedRect(g, screenBrush, new Rectangle(6, 7, 20, 13), 1);
                    // Laptop base
                    FillRoundedRect(g, baseBrush, new Rectangle(1, 23, 30, 4), 2);
                }

                // Active indicator dot in center of screen
                if (active)
                {
                    using (var whiteBrush = new SolidBrush(Color.White))
                    {
                        g.FillEllipse(whiteBrush, 13, 10, 6, 6);
                    }
                }
                else
                {
                    using (var darkPen = new Pen(Color.FromArgb(160, 170, 182), 2f))
                    {
                        g.DrawLine(darkPen, 11, 13, 21, 13);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                using (Icon temp = Icon.FromHandle(hIcon))
                {
                    Icon cloned = (Icon)temp.Clone();
                    NativeMethods.DestroyIcon(hIcon);
                    return cloned;
                }
            }
        }

        private static void FillRoundedRect(Graphics g, Brush brush, Rectangle rect, int radius)
        {
            int d = radius * 2;
            using (var path = new GraphicsPath())
            {
                path.AddArc(rect.X, rect.Y, d, d, 180, 90);
                path.AddArc(rect.Right - d, rect.Y, d, d, 270, 90);
                path.AddArc(rect.Right - d, rect.Bottom - d, d, d, 0, 90);
                path.AddArc(rect.X, rect.Bottom - d, d, d, 90, 90);
                path.CloseFigure();
                g.FillPath(brush, path);
            }
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool createdNew;
            using (var mutex = new Mutex(true, "Local\\LidAwake_SingleInstance_Mutex", out createdNew))
            {
                if (!createdNew)
                {
                    return;
                }

                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new LidAwakeContext());
            }
        }
    }
}
