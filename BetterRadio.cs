using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Collections.Generic;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Authentication;
using System.Text;
using System.Text.RegularExpressions;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("BetterRadio")]
[assembly: AssemblyDescription("Internet Radio Player")]
[assembly: AssemblyCompany("Better Radio")]
[assembly: AssemblyProduct("BetterRadio")]
[assembly: AssemblyCopyright("© 2026")]
[assembly: AssemblyVersion("2.0.4.0")]
[assembly: AssemblyFileVersion("2.0.4.0")]
[assembly: AssemblyInformationalVersion("2.0.4")]

namespace BetterRadio
{
    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("shell32.dll")] static extern int SetCurrentProcessExplicitAppUserModelID([MarshalAs(UnmanagedType.LPWStr)] string AppID);

        [STAThread]
        static void Main()
        {
            bool created;
            using (var mx = new Mutex(true, "BetterRadio_SingleInstance", out created))
            {
                if (!created) return;
                try { SetProcessDPIAware(); } catch { }
                try { SetCurrentProcessExplicitAppUserModelID(AUMID); } catch { }
                RegisterAumid();
                TagStartMenuShortcut();
                SetFeature("FEATURE_BROWSER_EMULATION", 11001);
                SetFeature("FEATURE_DISABLE_NAVIGATION_SOUNDS", 1);
                SetFeature("FEATURE_GPU_RENDERING", 1);
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072 | (SecurityProtocolType)12288 | SecurityProtocolType.Tls;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new MainForm());
            }
        }

        // Changed from "BetterRadio.Player": Windows had cached an old toast icon for that ID and ignored the new IconUri.
        const string AUMID = "BetterRadio.App";
        const string OldAUMID = "BetterRadio.Player";

        /* Notifications: Windows resolves the toast name/icon from the AppUserModelID. With no shortcut carrying
           this AUMID it falls back to the exe and caches that icon (stale after an icon change). Registering the
           AUMID with an explicit IconUri makes Windows use the current BetterRadio.ico.
           Registry values are only written when they differ, so a normal launch makes no registry writes. */
        static void RegisterAumid()
        {
            try
            {
                string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "BetterRadio");
                Directory.CreateDirectory(dir);
                string png = Path.Combine(dir, "notify-icon.png");
                string ico = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "BetterRadio.ico");
                bool stale = !File.Exists(png) || (File.Exists(ico) && File.GetLastWriteTimeUtc(ico) > File.GetLastWriteTimeUtc(png));
                if (stale)
                {
                    byte[] b = File.Exists(ico) ? LargestPngFrame(File.ReadAllBytes(ico)) : null;
                    if (b != null) File.WriteAllBytes(png, b);
                    else using (var ic = Icon.ExtractAssociatedIcon(Application.ExecutablePath))
                        using (var bmp = ic.ToBitmap()) bmp.Save(png, System.Drawing.Imaging.ImageFormat.Png);
                }
                bool hasOld;
                using (var o = Registry.CurrentUser.OpenSubKey(@"Software\Classes\AppUserModelId\" + OldAUMID)) hasOld = o != null;
                if (hasOld) try { Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\AppUserModelId\" + OldAUMID, false); } catch { }
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Classes\AppUserModelId\" + AUMID))
                {
                    SetIfChanged(k, "DisplayName", "BetterRadio");
                    if (File.Exists(png)) SetIfChanged(k, "IconUri", png);
                }
            }
            catch { }
        }

        static void SetIfChanged(RegistryKey k, string name, string value)
        {
            if (!string.Equals(k.GetValue(name) as string, value, StringComparison.Ordinal)) k.SetValue(name, value);
        }

        // Largest PNG-compressed frame of an .ico (Vista+ icons store 256px frames as PNG)
        static byte[] LargestPngFrame(byte[] d)
        {
            if (d.Length < 6 || BitConverter.ToUInt16(d, 2) != 1) return null;
            int n = BitConverter.ToUInt16(d, 4), bestOff = -1, bestSize = 0, bestW = 0;
            for (int i = 0; i < n; i++)
            {
                int e = 6 + 16 * i;
                if (e + 16 > d.Length) break;
                int w = d[e] == 0 ? 256 : d[e];
                int size = BitConverter.ToInt32(d, e + 8), off = BitConverter.ToInt32(d, e + 12);
                if (off < 0 || size <= 8 || (long)off + size > d.Length) continue;
                bool isPng = d[off] == 0x89 && d[off + 1] == 0x50 && d[off + 2] == 0x4E && d[off + 3] == 0x47;
                if (isPng && w > bestW) { bestW = w; bestOff = off; bestSize = size; }
            }
            if (bestOff < 0) return null;
            var r = new byte[bestSize];
            Buffer.BlockCopy(d, bestOff, r, 0, bestSize);
            return r;
        }

        /* Windows takes a desktop app's toast name/icon from the Start Menu shortcut that carries its AUMID.
           The installer can't set that property (stock NSIS), so the app stamps it on its own shortcut. Idempotent. */
        [DllImport("ole32.dll")] static extern int PropVariantClear(ref PropVariant pv);
        static void TagStartMenuShortcut()
        {
            string lnk = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), @"Better Radio\Better Radio.lnk");
            if (!File.Exists(lnk)) return;
            object link = null;
            try
            {
                link = new CShellLink();
                var pf = (System.Runtime.InteropServices.ComTypes.IPersistFile)link;
                pf.Load(lnk, 2 /* STGM_READWRITE */);
                var ps = (IPropertyStore)link;
                var key = new PropertyKey { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = 5 }; // PKEY_AppUserModel_ID
                var cur = new PropVariant();
                string have = null;
                if (ps.GetValue(ref key, out cur) == 0)
                {
                    if (cur.vt == 31 /* VT_LPWSTR */) have = Marshal.PtrToStringUni(cur.p);
                    PropVariantClear(ref cur);
                }
                if (have == AUMID) return;
                var pv = new PropVariant { vt = 31, p = Marshal.StringToCoTaskMemUni(AUMID) };
                try
                {
                    if (ps.SetValue(ref key, ref pv) == 0 && ps.Commit() == 0) pf.Save(lnk, true);
                }
                finally { Marshal.FreeCoTaskMem(pv.p); }
            }
            catch { }
            finally { if (link != null) try { Marshal.ReleaseComObject(link); } catch { } }
        }

        // IE FeatureControl for the embedded WebBrowser; only written when missing or different
        static void SetFeature(string key, int value)
        {
            try
            {
                string exe = Path.GetFileName(Application.ExecutablePath);
                using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Internet Explorer\Main\FeatureControl\" + key))
                {
                    object cur = k.GetValue(exe);
                    if (!(cur is int) || (int)cur != value) k.SetValue(exe, value, RegistryValueKind.DWord);
                }
            }
            catch { }
        }
    }

    public class MainForm : Form
    {
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr hWnd, int msg, int wParam, int lParam);
        [DllImport("gdi32.dll")] static extern IntPtr CreateRoundRectRgn(int l, int t, int r, int b, int w, int h);
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);
        bool dwmCorners = false;

        public WebBrowser Web;
        NotifyIcon trayIcon;
        ContextMenu trayMenu;
        bool fs = false;
        bool closeToTray = false;
        bool forceClose = false;
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern uint RegisterWindowMessage(string s);
        [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] static extern bool SetForegroundWindow(IntPtr h);
        uint tbCreatedMsg = RegisterWindowMessage("TaskbarButtonCreated");
        // Broadcast by the installer/uninstaller to make a running instance exit cleanly (even from the tray)
        uint quitMsg = RegisterWindowMessage("BetterRadio.Quit");
        ITaskbarList3 tb; bool tbReady = false;
        bool stPlaying = false, stMuted = false;
        Icon icPlay, icPause, icMute, icUnmute, icStop, icMax;
        const uint ID_PLAY = 1, ID_MUTE = 2, ID_STOP = 3, ID_MAX = 4;
        Rectangle savedBounds;
        float scale = 1f;
        const int BaseW = 860, BaseH = 440;

        public MainForm()
        {
            Text = "BetterRadio";
            // Real caption/frame styles (so DWM animates minimize/restore like any app),
            // but WM_NCCALCSIZE below collapses the non-client area to nothing.
            FormBorderStyle = FormBorderStyle.Sizable;
            ControlBox = true; MinimizeBox = true; MaximizeBox = false;
            BackColor = Color.FromArgb(18, 18, 20);
            StartPosition = FormStartPosition.CenterScreen;
            try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

            using (var g = CreateGraphics()) scale = g.DpiX / 96f;

            Web = new WebBrowser();
            Web.Dock = DockStyle.Fill;
            Web.ScriptErrorsSuppressed = true;
            Web.IsWebBrowserContextMenuEnabled = false;
            Web.AllowWebBrowserDrop = false;
            Web.WebBrowserShortcutsEnabled = true;
            Web.AllowNavigation = false;
            Web.ObjectForScripting = new Bridge(this);
            Controls.Add(Web);

            string page = Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "BetterRadio.html");
            Web.Navigate(new Uri(page));

            // System tray
            trayMenu = new ContextMenu(new[] {
                new MenuItem("Show BetterRadio", (s, e) => RestoreFromTray()),
                new MenuItem("-"),
                new MenuItem("Play / Pause", (s, e) => Call("togglePlay")),
                new MenuItem("Mute / Unmute", (s, e) => Call("toggleMute")),
                new MenuItem("-"),
                new MenuItem("Exit", (s, e) => { forceClose = true; Application.Exit(); })
            });
            trayIcon = new NotifyIcon();
            trayIcon.Text = "Better Radio";
            try { trayIcon.Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }
            trayIcon.ContextMenu = trayMenu;
            trayIcon.DoubleClick += (s, e) => RestoreFromTray();
            trayIcon.Visible = true;
        }

        void RestoreFromTray()
        {
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }

        public void ShowNotify(string title, string text)
        {
            if (trayIcon == null) return;
            // Title = station name, body = artist / song. The "BetterRadio" app name already shows in the toast header.
            title = (title ?? "").Trim(); text = (text ?? "").Trim();
            if (title.Length == 0) title = "BetterRadio";
            if (text.Length == 0) text = " ";                       // ShowBalloonTip rejects empty text
            if (title.Length > 63) title = title.Substring(0, 62) + "…";   // NOTIFYICONDATA limits: 64 / 256 chars
            if (text.Length > 255) text = text.Substring(0, 254) + "…";
            try { trayIcon.BalloonTipTitle = title; trayIcon.BalloonTipText = text; trayIcon.ShowBalloonTip(3000); } catch { }
        }

        void ApplyRegion()
        {
            if (fs || dwmCorners) { Region = null; return; }
            int r = (int)(14 * scale);
            Region = Region.FromHrgn(CreateRoundRectRgn(0, 0, Width + 1, Height + 1, r, r));
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            var k = keyData & Keys.KeyCode;
            if ((keyData & Keys.Control) == Keys.Control)
            {
                // Let clipboard keys pass through to WebBrowser (MSHTML handles them)
                if (k == Keys.V || k == Keys.C || k == Keys.X || k == Keys.A)
                    return false;
                // Block dangerous browser shortcuts
                if (k == Keys.N || k == Keys.O || k == Keys.P || k == Keys.L || k == Keys.H)
                    return true;
            }
            if (k == Keys.F5) return true;
            return base.ProcessCmdKey(ref msg, keyData);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            int dark = 1;   DwmSetWindowAttribute(Handle, 20, ref dark, 4);          // DWMWA_USE_IMMERSIVE_DARK_MODE
            int pref = 2;   dwmCorners = DwmSetWindowAttribute(Handle, 33, ref pref, 4) == 0; // DWMWA_WINDOW_CORNER_PREFERENCE = ROUND (Win11)
            int border = 0x00302C2C; DwmSetWindowAttribute(Handle, 34, ref border, 4); // DWMWA_BORDER_COLOR (#2c2c30)
        }

        protected override void OnLoad(EventArgs e)
        {
            base.OnLoad(e);
            var sz = new Size((int)(BaseW * scale), (int)(BaseH * scale));
            MinimumSize = sz; MaximumSize = sz; Size = sz;
            CenterToScreen();
            ApplyRegion();
        }

        /* ── Taskbar thumbnail buttons ── */
        static readonly System.Collections.Generic.Dictionary<string, string> PNG = new System.Collections.Generic.Dictionary<string, string> {
            {"play", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAADjUlEQVR42u2aP4hcVRSHv/PmRYSsfwJKBBHTiKC1hTaCkMbCYJVKLEQD2tgoiKKkiGChhQgmgiAiarFsIkpAIRqLRIREbaKNWEgCiqKoWERn3mfhvXgZZll3d2Zn3pv3g+ENzMzjnu/+zjl33r3Qq1evXr169VpWxXZ+rMaE+wgQEXaanFpt9HkBqHPBR7quqIfUU+rX6mn1MfWa4rt1V4Pfp551si6oB9VdGUKn3KBeqZ5JwY7UZuyVdUK9p4TXahDqIF0fKIKfpEYdpve/qa+pN5Vp0UoQOZ/Vd1Pw6wHI+rt4/4P6uLqncMOgbQByTp9KQQ3dWONp8bl6f+mq1rihAPDJJgBMSgvVNfXOVtWHbQKw+E12xK/qS+reVrTNKQGY5IaL6iN5/bCTaVHNcQk+SMtmgRuBY8B76n0RMYoIdyItqjmbKtJLYAjcDaymLnNbRJhAzMwR1YJkVwB1grALOAh8ph5Wry8cUXcVQFad3NAAVwPPAmfSwuuKiBhO2w2LBiC7IY+rAW4B3gQ+UPdPuz4sIoDx8TXACNgPrKlvqDcX9aHuMoA8xirVhxXgQeAr9Un1upQWVZcBlEUyt81rgReAkyktmq2mQ1sAjLdNkiPuAI6rB3Jd6DqA8Y4xBHYDR9W9W4HQZgAZQgPckGrDpmNqOwCKunDXsgLItWH3MhTB9YIX+L5wxNIAsOgMq8XqcSkANAWANeBDNSJiKQAMixXiSeDQZgNvKwDT/4Ia+BF4BjgQET+n2d/0fmTdosBNEzYAjgNHIuI8/PtAdaubsW0AMEpBB3AJeBp4JyL+UuuIGG5nJ7puid0vA28Bz0XEpTTrg4gYTmMpuagVvkrjO5fsfiIFXgFGxGhaa+lFCzw/Ebqc/vK+EhE/pW20ZqvVvg0AhsV4TgNPRMS5NOv1NOy+qAByha+Bi8CLwMvpIUcFMKvg5w2gbG0BvA08HxEXitbWzHoQ8wJQtrZvgaciYrW0+04dsqrnMOu5tf0JvA4cjohfptnaFhVA2drOpsA/mkVr2wkAbiHwCvgdOAK8GhF/zKq1zc6//x2RWf0fR2SasSMy76u3F/dq1/GYctDqw0WQkzQqPvtOfai4R7WdjYxFAbGinh8LtrxmHVP35bbWibOCxUHJW9Uv1nHAl+q9rbb7BhCqdN2Tjr59qn6jfqw+ql5VzHpFF9WVw9L9cflevXr16tWr19LqH1hReqq5pUVyAAAAAElFTkSuQmCC"},
            {"pause", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAABxklEQVR42u2aQUrDUBiE508XVkSPoYtW3bjWXqPuFYTqrp7EhV5GPICioPUeFWq7acZF38MQkuhL0ljpfBASeMnk75c0qwGEEEIIsa5YlYtJWkAGzYx/mVsrbsiVoMosVvKGLTObkzwEcAngCMBWzukzAO8A7szsnmRkZnFObmRmMckTABcAOgDaObkTAE8Abszs2c/UmG2SpyQ/GcZ13hNL5F4HZk5I9ht5KxND7pEcuwHmJGO3z9r8mqeXHjaR23Pnh+Z+kNwtIyEKdNBy+zMAOwDoMsztsza/RrcNCvIH7vzQ3G0A56kZlyLA2+26G8clXqRuwdq+yw0hdtd0ynzXopL/ho2SH1ADsJkxqD9uV8htl/khEdYcCZAACZAACZAACZAACZAACZAACZAACZAACZAACZAACZAACZAACZAACZAACZAACZCAPGYIr7LAXTNNHCN1PK0hd6kC/HAjfJeUQjAArwXrbwivyPjC1ChDbL3UUJPzJci6a3LjsjW5KhL6rqQYwjBvyETusMmiZNWq7AGAK/xclR0BuDWzh19WZY+xqMp2UVyVfcSiKvvSWFU2/cRWgcbL0qkbr2ddXgghhBD/ni8EzXqFRtqZvQAAAABJRU5ErkJggg=="},
            {"mute", "iVBORw0KGgoAAAANSUhEUgAAAEAAAABACAYAAACqaXHeAAAEqElEQVR42u2aS4gcVRSGv1NV7RgdUaIhUcTHQgwM40IGlQiaqITgAx9RSQQXwQjKiBEFISBxLyFBBHVWRoloEAXBnSCKoOMj6BBwF8EMutAIARWT6e76XfQpvRbT1aMz3V1dUz9cbtd0Mdzz3/P47+kLNWrUqFGjRo0aJYIkk2Sr1fAoeE4knS8pWQ2Gx8HzmKRJSTOSTvq81r+LqmZ4krm7pIakKUmvSmqrg6bP92desZJrSIZofALIzFr+vBl4AHgEGANSHy0gAhr9WEcyBMNjIDKzpj9vA+4BHgLOA+RGx4D56JvbJwM0PAJiN7zthu8E7gTW+mtNX9PA1pUMIs59x9tAKmkrsBvYDKwLDI/75eZDJcDM5Dt+M/AMsAm40L/ua3yXxQNuAJ4HbvQYx5PbUJPwkgnw2LUeu9zOuXwDuBbYB9wW7LB8Lk0tT3rFr5mlS01y/u4GYAa4K/9KLyJLRUBmkKQrgEu6vJsZ9YUnMoCNbvxp4OzQUcooxpKinXf1tQ+Y7PF/LjezE0FiS/tpsIdlBKSLeaiHYexCq/2fCHChknryeg0YBxaC+A2R+kJauZ3uZ4xnYZnmQi803gKFGReRsNhCEy9djwLnunENl6f5cZbPA3NvM2tKukDSNkkXuafGOeNTSbdImjCzdtHRuminNgQ7Wpr49VPhEeAN4G1JG93IhhOUSnoJOAwckbTFzNTtFFlEgJUscWVr2QRsdRV5K3DISWgCkaSXgSeAi4EJ4OEiW0fpbJ3loDlgPpDQ1wOvS5oAXgAeD4TWAvBhTnyV4zi8jBwwL+k+4ANgvRNzHTALrAk2VsBeM3urSM+MXHdFUmJmXwN3AD8G3jGelT7gd+BZMzsQnEeoBAGBTjkKPOi5QT4y/fGKme0P22xVIsA8q48B24O/t4I8MSXpaq8OUdUISL2dth94OhBjDQ+BNrAFOOwkpP9XB5QZB73ULbjLnwFeBL5zEprAlFeHKwORNNIEZAbcBEwHXaQW8JyZPUWnoXrCvWHBS+S0J8G4KjrgVCDPI2AvcNCrwyydzvJPLtMBfhtqR6gP+BbYAdzrWuAdj/PID0ZfSrrdveQH4IBXjVZVCIjM7D1J72envFDo+Oc5SY8tpZkzkmUw34YLhU72eamdrGiJcVdZFBFwMiBBq4mALFkc8lKS+HymYKgyBGQdFDP7CNgDfN+lGzQGnONzkgubdFQISLqIbXlJmZE0C1zF4r/eZF3hX4LeXFafW16LbeQICFpLkZnNeROi1wkt86bjwGfeuSHQ6iOXBDMSYr/E0HXkys48nd8F7gaOjvB5Y0XO7WskbZd0TFKqf5Dmnotw2uedWUNkYB6wnIaFe8WfZvaumU3SaU4e80NM1nBtD7uC9IWAxVpQZvammV0DPAl8w79vgbQqL7rCK3CeO/ZI+jxw9VZwIWpgITAMIuLgl5xxJ+LjwOAFJ6OaBATe0Aiux62TNC3pkxwRbSegVSkC8kQEz5dK2i3pq4CIP3zeUTkCQhGVI+IySbu8fErSp35PYcVvilrZiOgUjL8bHevpXKH72cx+XU0CKhrUbXEre44o0hY1atSoUaNGjRrLwV8dGmOmYDFW5gAAAABJRU5ErkJggg=="},
            {"spk", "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"},
        };

        Icon MakeIcon(string key)
        {
            int sz = SystemInformation.SmallIconSize.Width;
            using (var ms = new MemoryStream(Convert.FromBase64String(PNG[key])))
            using (var src = new Bitmap(ms))
            using (var bmp = new Bitmap(sz, sz))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.InterpolationMode = InterpolationMode.HighQualityBicubic;
                    g.SmoothingMode = SmoothingMode.HighQuality;
                    g.PixelOffsetMode = PixelOffsetMode.HighQuality;
                    g.Clear(Color.Transparent);
                    g.DrawImage(src, new Rectangle(0, 0, sz, sz));
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        void BuildIcons()
        {
            icPlay = MakeIcon("play"); icPause = MakeIcon("pause");
            icMute = MakeIcon("mute"); icUnmute = MakeIcon("spk");
        }

        THUMBBUTTON[] Buttons()
        {
            const uint THB_ICON = 0x2, THB_TOOLTIP = 0x4, THB_FLAGS = 0x8, THBF_ENABLED = 0;
            Func<uint, Icon, string, THUMBBUTTON> B = (id, ic, tip) => new THUMBBUTTON { dwMask = THB_ICON | THB_TOOLTIP | THB_FLAGS, iId = id, hIcon = ic.Handle, szTip = tip, dwFlags = THBF_ENABLED };
            return new[] {
                B(ID_MUTE, stMuted ? icMute : icUnmute, stMuted ? "Unmute" : "Mute"),
                B(ID_PLAY, stPlaying ? icPause : icPlay, stPlaying ? "Pause" : "Play")
            };
        }

        void InitThumbBar()
        {
            try
            {
                if (icPlay == null) BuildIcons();
                tb = (ITaskbarList3)new TaskbarListCo();
                tb.HrInit();
                tb.ThumbBarAddButtons(Handle, 2, Buttons());
                tbReady = true;
            }
            catch { tbReady = false; }
        }

        public void SetStationName(string name)
        {
            Text = string.IsNullOrEmpty(name) ? "BetterRadio" : name + " — BetterRadio";
            if (tbReady) { try { tb.SetThumbnailTooltip(Handle, Text); } catch { } }
        }

        public void SetState(bool playing, bool muted)
        {
            stPlaying = playing; stMuted = muted;
            if (tbReady) { try { tb.ThumbBarUpdateButtons(Handle, 2, Buttons()); } catch { } }
        }

        void Call(string fn) { try { if (Web.Document != null) Web.Document.InvokeScript(fn); } catch { } }

        protected override void WndProc(ref Message m)
        {
            const int WM_NCCALCSIZE = 0x83, WM_NCHITTEST = 0x84, HTCLIENT = 1, WM_COMMAND = 0x111;
            if (m.Msg == tbCreatedMsg) { InitThumbBar(); }
            if (quitMsg != 0 && m.Msg == quitMsg)
            {
                // Installer/uninstaller asked us to exit: bypass close-to-tray
                forceClose = true;
                BeginInvoke((Action)Close);
                return;
            }
            if (m.Msg == WM_COMMAND && ((m.WParam.ToInt64() >> 16) & 0xFFFF) == 0x1800) // THBN_CLICKED
            {
                uint id = (uint)(m.WParam.ToInt64() & 0xFFFF);
                IntPtr prev = GetForegroundWindow();
                if (id == ID_PLAY) Call("togglePlay"); else if (id == ID_MUTE) Call("toggleMute");
                else if (id == ID_STOP) Call("stopStream_"); else if (id == ID_MAX) Call("setMax");
                // Don't steal focus from whatever the user was working in
                if (prev != IntPtr.Zero && prev != Handle)
                {
                    Action restore = () => { if (GetForegroundWindow() == Handle) SetForegroundWindow(prev); };
                    BeginInvoke(restore);
                    var t = new System.Windows.Forms.Timer { Interval = 120 };
                    t.Tick += (o, e) => { t.Stop(); t.Dispose(); restore(); };
                    t.Start();
                }
                return;
            }
            if (m.Msg == WM_NCCALCSIZE && m.WParam != IntPtr.Zero) { m.Result = IntPtr.Zero; return; } // client = whole window
            base.WndProc(ref m);
            if (m.Msg == WM_NCHITTEST)
            {
                int r = m.Result.ToInt32();
                if (r >= 10 && r <= 17) m.Result = (IntPtr)HTCLIENT; // no edge resizing
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (closeToTray && !forceClose && e.CloseReason == CloseReason.UserClosing)
            {
                e.Cancel = true;
                Hide();
                return;
            }
            if (trayIcon != null) { trayIcon.Visible = false; trayIcon.Dispose(); trayIcon = null; }
            try { Web.Navigate("about:blank"); } catch { }
            try { Web.Dispose(); } catch { }
            base.OnFormClosing(e);
        }

        public void SetCloseToTray(bool val) { closeToTray = val; }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (!fs && WindowState == FormWindowState.Normal) ApplyRegion();
        }

        public void BeginDrag()
        {
            if (fs) return;
            ReleaseCapture();
            SendMessage(Handle, 0xA1, 0x2, 0); // WM_NCLBUTTONDOWN, HTCAPTION
        }

        public bool ToggleFullscreen()
        {
            if (!fs)
            {
                savedBounds = Bounds;
                fs = true;
                Region = null;
                Bounds = Screen.FromControl(this).Bounds;
            }
            else
            {
                fs = false;
                Bounds = savedBounds;
                ApplyRegion();
            }
            return fs;
        }

        public void Minimize()
        {
            WindowState = FormWindowState.Minimized;
        }

        public void FetchStatus(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return;
            if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps) return; // blocks file://, ftp:// etc.
            ThreadPool.QueueUserWorkItem(_ =>
            {
                string body = "";
                try
                {
                    var req = (HttpWebRequest)WebRequest.Create(u);
                    req.Timeout = 6000; req.UserAgent = "BetterRadio/1.0";
                    using (var resp = req.GetResponse())
                    using (var sr = new StreamReader(resp.GetResponseStream()))
                    {
                        // Cap at 512 KB: status-json is a few KB; a hostile server can't exhaust memory
                        var buf = new char[524288]; int n, tot = 0;
                        while (tot < buf.Length && (n = sr.Read(buf, tot, buf.Length - tot)) > 0) tot += n;
                        body = new string(buf, 0, tot);
                    }
                }
                catch { }
                try { BeginInvoke((Action)(() => { if (Web.Document != null) Web.Document.InvokeScript("onMeta", new object[] { body }); })); } catch { }
            });
        }

        public void FetchNowPlaying(string url)
        {
            Uri pu;
            if (string.IsNullOrEmpty(url) || !Uri.TryCreate(url, UriKind.Absolute, out pu)) return;
            if (pu.Scheme != Uri.UriSchemeHttp && pu.Scheme != Uri.UriSchemeHttps) return;
            if (!NowPlaying.TryBegin(url)) return;   // one probe per stream at a time
            ThreadPool.QueueUserWorkItem(_ =>
            {
                NowPlayingResult r;
                try { r = NowPlaying.Fetch(url); } catch { r = new NowPlayingResult(); }
                finally { NowPlaying.End(url); }
                try
                {
                    BeginInvoke((Action)(() =>
                    {
                        if (Web.Document != null)
                            Web.Document.InvokeScript("onNowPlaying", new object[] { url, r.Title, r.Info, r.StatusJson, r.IcyName, r.FinalPath });
                    }));
                }
                catch { }
            });
        }
    }

    /* ── Now playing: ICY in-band metadata, then server status pages ── */
    public class NowPlayingResult
    {
        public string Title = "", Info = "", StatusJson = "", IcyName = "", FinalPath = "";
    }

    static class NowPlaying
    {
        const string UA = "Mozilla/5.0 (Windows NT 10.0; Win64; x64) BetterRadio/2.0";
        // Per stream URL: which source worked. 0 unknown, 1 ICY, 2 Icecast status-json, 3 SHOUTcast v2 stats, 4 SHOUTcast 7.html, -1 none
        static readonly Dictionary<string, int> mode = new Dictionary<string, int>();
        static readonly Dictionary<string, Uri> finalUri = new Dictionary<string, Uri>();
        static readonly Dictionary<string, int> misses = new Dictionary<string, int>();
        static readonly HashSet<string> busy = new HashSet<string>();
        static readonly object gate = new object();

        public static bool TryBegin(string url) { lock (gate) return busy.Add(url); }
        public static void End(string url) { lock (gate) busy.Remove(url); }

        public static NowPlayingResult Fetch(string url)
        {
            var r = new NowPlayingResult();
            int m; Uri fin;
            lock (gate)
            {
                if (!mode.TryGetValue(url, out m)) m = 0;
                finalUri.TryGetValue(url, out fin);
                if (m == -1)
                {
                    int n; misses.TryGetValue(url, out n); misses[url] = ++n;
                    if (n % 6 != 0) return r;   // nothing found before: re-probe about every 2 minutes
                    m = 0;
                }
            }

            if (m == 0 || m == 1)
            {
                Uri u = TryIcy(url, r);
                if (u != null) { fin = u; lock (gate) finalUri[url] = u; }
                if (Useful(r)) { Remember(url, 1); return r; }
                if (m == 1) return r;           // known ICY station, no title right now
            }
            if (fin == null) { try { fin = new Uri(url); } catch { return r; } }

            if ((m == 0 || m == 2) && TryIcecast(fin, r)) { Remember(url, 2); return r; }
            if ((m == 0 || m == 3) && TryShoutcast2(fin, r)) { Remember(url, 3); return r; }
            if ((m == 0 || m == 4) && TryShoutcast1(fin, r)) { Remember(url, 4); return r; }
            if (m == 0) Remember(url, -1);
            return r;
        }

        static void Remember(string url, int m) { lock (gate) { mode[url] = m; misses.Remove(url); } }

        static bool Useful(NowPlayingResult r)
        {
            return !string.IsNullOrEmpty(r.Title) && !string.Equals(r.Title, r.IcyName, StringComparison.OrdinalIgnoreCase);
        }

        /* ICY via HttpWebRequest (follows redirects, handles chunked + TLS) */
        static Uri TryIcy(string url, NowPlayingResult r)
        {
            HttpWebRequest req = null; HttpWebResponse resp = null;
            try
            {
                req = (HttpWebRequest)WebRequest.Create(url);
                req.Timeout = 8000; req.ReadWriteTimeout = 8000; req.KeepAlive = false;
                req.UserAgent = UA; req.Headers.Add("Icy-MetaData", "1");
                req.AllowAutoRedirect = true; req.MaximumAutomaticRedirections = 5;
                resp = (HttpWebResponse)req.GetResponse();
                r.IcyName = resp.Headers["icy-name"] ?? "";
                r.Info = Info(resp.Headers["icy-br"], resp.Headers["Server"]);
                int metaint;
                if (int.TryParse(resp.Headers["icy-metaint"], out metaint))
                    r.Title = ReadIcyTitle(resp.GetResponseStream(), metaint);
                return resp.ResponseUri;
            }
            catch (WebException ex)
            {
                // SHOUTcast v1 answers "ICY 200 OK", which HttpWebRequest rejects
                if (ex.Status == WebExceptionStatus.ServerProtocolViolation)
                {
                    try { return TryIcyRaw(new Uri(url), r, 0); } catch { }
                }
                return null;
            }
            catch { return null; }
            finally
            {
                // Abort first: Close() on an endless stream would try to drain it
                if (req != null) try { req.Abort(); } catch { }
                if (resp != null) try { resp.Close(); } catch { }
            }
        }

        /* ICY over a raw socket for servers with a non-HTTP status line */
        static Uri TryIcyRaw(Uri u, NowPlayingResult r, int depth)
        {
            if (depth > 4) return null;
            using (var tcp = new TcpClient())
            {
                var ar = tcp.BeginConnect(u.Host, u.Port, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(8000)) return null;
                tcp.EndConnect(ar);
                tcp.ReceiveTimeout = 8000; tcp.SendTimeout = 8000;
                Stream s = tcp.GetStream();
                if (u.Scheme == Uri.UriSchemeHttps)
                {
                    var ssl = new SslStream(s, false);
                    ssl.AuthenticateAsClient(u.Host, null, (SslProtocols)3072 | SslProtocols.Tls, false);
                    s = ssl;
                }
                var q = "GET " + u.PathAndQuery + " HTTP/1.0\r\nHost: " + u.Authority + "\r\nUser-Agent: " + UA +
                        "\r\nIcy-MetaData: 1\r\nConnection: close\r\n\r\n";
                var b = Encoding.ASCII.GetBytes(q);
                s.Write(b, 0, b.Length);

                string status = ReadLine(s);
                if (status == null) return null;
                var h = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                string line;
                while (!string.IsNullOrEmpty(line = ReadLine(s)))
                {
                    int c = line.IndexOf(':');
                    if (c > 0) h[line.Substring(0, c).Trim()] = line.Substring(c + 1).Trim();
                }
                var parts = status.Split(new[] { ' ' });
                int code;
                if (parts.Length < 2 || !int.TryParse(parts[1], out code)) return null;
                string v;
                if (code >= 300 && code < 400 && h.TryGetValue("Location", out v))
                {
                    Uri next;
                    if (!Uri.TryCreate(u, v, out next) || (next.Scheme != Uri.UriSchemeHttp && next.Scheme != Uri.UriSchemeHttps)) return null;
                    return TryIcyRaw(next, r, depth + 1);
                }
                if (code != 200) return null;

                if (h.TryGetValue("icy-name", out v)) r.IcyName = v;
                string br = h.TryGetValue("icy-br", out v) ? v : null;
                string srv = h.TryGetValue("Server", out v) ? v : (status.StartsWith("ICY") ? "SHOUTcast" : null);
                r.Info = Info(br, srv);
                int metaint;
                if (h.TryGetValue("icy-metaint", out v) && int.TryParse(v, out metaint) && !h.ContainsKey("Transfer-Encoding"))
                    r.Title = ReadIcyTitle(s, metaint);
                return u;
            }
        }

        static string ReadLine(Stream s)
        {
            var ms = new MemoryStream();
            int c;
            while ((c = s.ReadByte()) != -1)
            {
                if (c == '\n') break;
                if (c != '\r') ms.WriteByte((byte)c);
                if (ms.Length > 8192) return null;
            }
            if (c == -1 && ms.Length == 0) return null;
            var a = ms.ToArray();
            return Decode(a, a.Length);
        }

        static string ReadIcyTitle(Stream s, int metaint)
        {
            if (metaint <= 0 || metaint > 262144) return "";
            var buf = new byte[8192];
            int skip = metaint;
            while (skip > 0)
            {
                int n = s.Read(buf, 0, Math.Min(buf.Length, skip));
                if (n <= 0) return "";
                skip -= n;
            }
            int lb = s.ReadByte();
            if (lb <= 0) return "";
            int len = lb * 16, off = 0;
            var meta = new byte[len];
            while (off < len)
            {
                int n = s.Read(meta, off, len - off);
                if (n <= 0) break;
                off += n;
            }
            var m = Regex.Match(Decode(meta, off), "StreamTitle='(.*?)';", RegexOptions.Singleline);
            return m.Success ? m.Groups[1].Value.Trim() : "";
        }

        /* UTF-8 if valid, otherwise Windows-1253 (legacy Greek) */
        static string Decode(byte[] b, int n)
        {
            string t;
            try { t = new UTF8Encoding(false, true).GetString(b, 0, n); }
            catch
            {
                try { t = Encoding.GetEncoding(1253).GetString(b, 0, n); }
                catch { t = Encoding.GetEncoding(28591).GetString(b, 0, n); }
            }
            return t.TrimEnd('\0');
        }

        static string HttpGet(string url, int max)
        {
            HttpWebRequest req = null;
            try
            {
                req = (HttpWebRequest)WebRequest.Create(url);
                req.Timeout = 6000; req.ReadWriteTimeout = 6000; req.KeepAlive = false; req.UserAgent = UA;
                using (var resp = (HttpWebResponse)req.GetResponse())
                {
                    string ct = (resp.ContentType ?? "").ToLowerInvariant();
                    if (ct.StartsWith("audio/") || ct.StartsWith("video/") || ct.Contains("ogg")) { req.Abort(); return ""; }
                    var s = resp.GetResponseStream();
                    var ms = new MemoryStream();
                    var buf = new byte[8192];
                    int n;
                    while (ms.Length < max && (n = s.Read(buf, 0, buf.Length)) > 0) ms.Write(buf, 0, n);
                    if (ms.Length >= max) req.Abort();
                    var a = ms.ToArray();
                    return Decode(a, a.Length);
                }
            }
            catch { if (req != null) try { req.Abort(); } catch { } return ""; }
        }

        /* Icecast: status-json.xsl at the server root, or next to the mount (reverse-proxied setups) */
        static bool TryIcecast(Uri fin, NowPlayingResult r)
        {
            string root = fin.GetLeftPart(UriPartial.Authority);
            var cands = new List<string> { root + "/status-json.xsl" };
            string path = fin.AbsolutePath;
            int slash = path.LastIndexOf('/');
            if (slash > 0) cands.Add(root + path.Substring(0, slash) + "/status-json.xsl");
            foreach (var c in cands)
            {
                string body = HttpGet(c, 262144);
                if (body.IndexOf("icestats", StringComparison.Ordinal) >= 0 && body.IndexOf("\"title\"", StringComparison.Ordinal) >= 0)
                {
                    r.StatusJson = body; r.FinalPath = path;
                    return true;
                }
            }
            return false;
        }

        /* SHOUTcast v2: /stats?sid=1&json=1 */
        static bool TryShoutcast2(Uri fin, NowPlayingResult r)
        {
            string body = HttpGet(fin.GetLeftPart(UriPartial.Authority) + "/stats?sid=1&json=1", 65536);
            var m = Regex.Match(body, "\"songtitle\"\\s*:\\s*\"((?:[^\"\\\\]|\\\\.)*)\"");
            if (!m.Success) return false;
            r.Title = JsonUnescape(m.Groups[1].Value).Trim();
            var br = Regex.Match(body, "\"bitrate\"\\s*:\\s*\"?(\\d+)");
            if (br.Success && string.IsNullOrEmpty(r.Info)) r.Info = Info(br.Groups[1].Value, "SHOUTcast");
            return r.Title.Length > 0;
        }

        /* SHOUTcast v1 (and v2 compat): /7.html → "listeners,status,peak,max,unique,bitrate,song" */
        static bool TryShoutcast1(Uri fin, NowPlayingResult r)
        {
            string body = HttpGet(fin.GetLeftPart(UriPartial.Authority) + "/7.html", 16384);
            string txt = Regex.Replace(body, "<[^>]*>", "").Trim();
            var p = txt.Split(new[] { ',' });
            int dummy;
            if (p.Length < 7 || !int.TryParse(p[0].Trim(), out dummy)) return false;
            r.Title = WebUtility.HtmlDecode(string.Join(",", p, 6, p.Length - 6)).Trim();
            if (string.IsNullOrEmpty(r.Info)) r.Info = Info(p[5], "SHOUTcast");
            return r.Title.Length > 0;
        }

        static string JsonUnescape(string s)
        {
            var sb = new StringBuilder();
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (c != '\\' || i + 1 >= s.Length) { sb.Append(c); continue; }
                char n = s[++i];
                switch (n)
                {
                    case 'n': case 'r': case 't': sb.Append(' '); break;
                    case 'b': case 'f': break;
                    case 'u':
                        int cp;
                        if (i + 4 < s.Length && int.TryParse(s.Substring(i + 1, 4), System.Globalization.NumberStyles.HexNumber, null, out cp))
                        { sb.Append((char)cp); i += 4; }
                        break;
                    default: sb.Append(n); break;
                }
            }
            return sb.ToString();
        }

        static string Info(string br, string server)
        {
            var parts = new List<string>();
            if (!string.IsNullOrEmpty(br))
            {
                int x;
                if (int.TryParse(br.Split(new[] { ',' })[0].Trim(), out x) && x > 0) parts.Add(x + " kbps");
            }
            if (!string.IsNullOrEmpty(server))
            {
                var m = Regex.Match(server, @"^[A-Za-z][A-Za-z\-\. ]*?(?=[ /]?\d|/|$)");
                string name = (m.Success ? m.Value : server).Trim();
                if (name.Length > 24) name = name.Split(new[] { ' ' })[0];
                if (name.Length > 0) parts.Add(name);
            }
            return string.Join("   |   ", parts.ToArray());
        }
    }


    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    public struct THUMBBUTTON
    {
        public uint dwMask; public uint iId; public uint iBitmap; public IntPtr hIcon;
        [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szTip;
        public uint dwFlags;
    }

    [ComImport, Guid("ea1afb91-9e28-4b86-90e9-9e9f8a5eefaf"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface ITaskbarList3
    {
        void HrInit(); void AddTab(IntPtr h); void DeleteTab(IntPtr h); void ActivateTab(IntPtr h); void SetActiveAlt(IntPtr h);
        void MarkFullscreenWindow(IntPtr h, bool f);
        void SetProgressValue(IntPtr h, ulong a, ulong b); void SetProgressState(IntPtr h, int st);
        void RegisterTab(IntPtr a, IntPtr b); void UnregisterTab(IntPtr a); void SetTabOrder(IntPtr a, IntPtr b); void SetTabActive(IntPtr a, IntPtr b, uint r);
        [PreserveSig] int ThumbBarAddButtons(IntPtr h, uint n, [MarshalAs(UnmanagedType.LPArray)] THUMBBUTTON[] b);
        [PreserveSig] int ThumbBarUpdateButtons(IntPtr h, uint n, [MarshalAs(UnmanagedType.LPArray)] THUMBBUTTON[] b);
        void ThumbBarSetImageList(IntPtr h, IntPtr il); void SetOverlayIcon(IntPtr h, IntPtr ic, string d);
        void SetThumbnailTooltip(IntPtr h, string t); void SetThumbnailClip(IntPtr h, IntPtr r);
    }
    [ComImport, Guid("56FDF344-FD6D-11d0-958A-006097C9A090"), ClassInterface(ClassInterfaceType.None)]
    public class TaskbarListCo { }

    [ComImport, Guid("00021401-0000-0000-C000-000000000046"), ClassInterface(ClassInterfaceType.None)]
    public class CShellLink { }

    [StructLayout(LayoutKind.Sequential)]
    public struct PropertyKey { public Guid fmtid; public uint pid; }

    // PROPVARIANT: 16 bytes on x86, 24 on x64; the extra field keeps it at least that large on both
    [StructLayout(LayoutKind.Explicit)]
    public struct PropVariant
    {
        [FieldOffset(0)] public ushort vt;
        [FieldOffset(8)] public IntPtr p;
        [FieldOffset(16)] public IntPtr p2;
    }

    [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    public interface IPropertyStore
    {
        [PreserveSig] int GetCount(out uint c);
        [PreserveSig] int GetAt(uint i, out PropertyKey k);
        [PreserveSig] int GetValue(ref PropertyKey k, out PropVariant v);
        [PreserveSig] int SetValue(ref PropertyKey k, ref PropVariant v);
        [PreserveSig] int Commit();
    }

    [ComVisible(true)]
    public class Bridge
    {
        MainForm f;
        string settingsPath;
        public Bridge(MainForm form)
        {
            f = form;
            string dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "BetterRadio");
            try { Directory.CreateDirectory(dir); } catch { }
            settingsPath = Path.Combine(dir, "settings.txt");
        }

        public void dragStart() { f.BeginDrag(); }
        public bool toggleFullscreen() { return f.ToggleFullscreen(); }
        public void minimize() { f.Minimize(); }
        public void close() { f.Close(); }
        public void setCloseToTray(string val) { f.SetCloseToTray(val == "1"); }
        public void fetchStatus(string url) { f.FetchStatus(url); }
        public void fetchNowPlaying(string url) { f.FetchNowPlaying(url); }
        public void setState(bool playing, bool muted) { f.SetState(playing, muted); }
        public void showNotify(string title, string text) { f.ShowNotify(title, text); }
        public void openUrl(string url)
        {
            Uri u;
            if (!Uri.TryCreate(url, UriKind.Absolute, out u)) return;
            if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps) return;
            try { System.Diagnostics.Process.Start(u.AbsoluteUri); } catch { }
        }
        public void openSpotify(string query)
        {
            try
            {
                var uri = "spotify:search:" + Uri.EscapeDataString(query);
                System.Diagnostics.Process.Start(uri);
            }
            catch
            {
                try { System.Diagnostics.Process.Start("https://open.spotify.com/search/" + Uri.EscapeDataString(query)); } catch { }
            }
        }

        string stationsPath { get { return Path.Combine(Path.GetDirectoryName(settingsPath), "stations.json"); } }
        public string getStations() { try { return File.Exists(stationsPath) ? File.ReadAllText(stationsPath) : ""; } catch { return ""; } }
        public void saveStations(string json) { try { File.WriteAllText(stationsPath, json); } catch { } }
        public void setStation(string name) { f.SetStationName(name); }

        const string StationsFilter = "BetterRadio stations (*.json)|*.json|All files (*.*)|*.*";

        // Returns "ok", "cancel" or "err"
        public string exportStations(string json)
        {
            try
            {
                using (var d = new SaveFileDialog())
                {
                    d.Title = "Export stations"; d.Filter = StationsFilter;
                    d.FileName = "BetterRadio-stations-" + DateTime.Now.ToString("yyyy-MM-dd") + ".json";
                    d.DefaultExt = "json"; d.AddExtension = true; d.OverwritePrompt = true;
                    d.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                    if (d.ShowDialog(f) != DialogResult.OK) return "cancel";
                    File.WriteAllText(d.FileName, json ?? "[]", new UTF8Encoding(false));
                    return "ok";
                }
            }
            catch { return "err"; }
        }

        // Returns file text, "" if cancelled, "!big" / "!read" on error. Validation happens in JS (parseStations).
        public string importStations()
        {
            try
            {
                using (var d = new OpenFileDialog())
                {
                    d.Title = "Import stations"; d.Filter = StationsFilter;
                    d.CheckFileExists = true; d.Multiselect = false;
                    d.InitialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                    if (d.ShowDialog(f) != DialogResult.OK) return "";
                    if (new FileInfo(d.FileName).Length > 16L * 1024 * 1024) return "!big";
                    return File.ReadAllText(d.FileName);
                }
            }
            catch { return "!read"; }
        }

        public string getSettings()
        {
            try { return File.Exists(settingsPath) ? File.ReadAllText(settingsPath) : ""; } catch { return ""; }
        }
        public void saveSettings(string text)
        {
            try { File.WriteAllText(settingsPath, text); } catch { }
        }
    }
}
