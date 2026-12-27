using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal sealed class DualMouseContext : ApplicationContext
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private static readonly string ConfigPath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        "DualMouse", "config.json");

    private readonly MouseWindow window;
    private readonly MouseActivity activity = new MouseActivity();
    private readonly MouseSwitchEngine engine = new MouseSwitchEngine();
    private readonly Dictionary<IntPtr, string> paths = new Dictionary<IntPtr, string>();
    private readonly Dictionary<IntPtr, string> baseNames = new Dictionary<IntPtr, string>();
    private readonly Icon pausedLeftIcon;
    private readonly Icon pausedRightIcon;
    private readonly ToolStripMenuItem menuPause = new ToolStripMenuItem();
    private readonly Icon leftIcon;
    private readonly Icon rightIcon;
    private readonly Font boldMenuFont;
    private readonly NotifyIcon tray;
    internal static int TrayWidth(float dpi)
    {
        return (int)Math.Round(220 * dpi / 96);
    }

    private static void UpdateTrayWidth(ContextMenuStrip popup)
    {
        using (var g = popup.CreateGraphics())
        {
            int width = TrayWidth(g.DpiX);
            if (popup.MinimumSize.Width == width) return;
            popup.MaximumSize = Size.Empty;
            popup.MinimumSize = popup.MaximumSize = new Size(width, 0);
        }
    }

    internal static ContextMenuStrip CreateTrayMenu()
    {
        var popup = new ContextMenuStrip();
        UpdateTrayWidth(popup);
        var font = new Font(popup.Font.FontFamily, popup.Font.SizeInPoints + 1f);
        popup.Font = font;
        popup.Disposed += (s, e) => font.Dispose();
        popup.Opening += (s, e) =>
        {
            UpdateTrayWidth(popup);
            popup.SuspendLayout();
            try
            {
                foreach (ToolStripItem item in popup.Items)
                {
                    if (!(item is ToolStripMenuItem)) continue;
                    int height = item.GetPreferredSize(Size.Empty).Height;
                    item.AutoSize = false;
                    item.Size = new Size(popup.MinimumSize.Width - 1, height);
                }
            }
            finally { popup.ResumeLayout(true); }
        };
        return popup;
    }

    internal static string TruncateTrayText(string tip, int maxCodeUnits = 63)
    {
        if (String.IsNullOrEmpty(tip) || tip.Length <= maxCodeUnits) return tip;
        var text = new System.Globalization.StringInfo(tip);
        int maxPrefix = Math.Max(0, maxCodeUnits - 1);
        int keep = 0;
        for (int n = 1; n <= text.LengthInTextElements; n++)
        {
            string candidate = text.SubstringByTextElements(0, n);
            if (candidate.Length > maxPrefix) break;
            keep = n;
        }
        return (keep == 0 ? "" : text.SubstringByTextElements(0, keep)) + "…";
    }

    internal static string TrayCaption(ContextMenuStrip popup, string title)
    {
        int budget = popup.MinimumSize.Width * 7 / 10;
        var flags = TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix;
        var text = new System.Globalization.StringInfo(title);
        string shown = title;
        for (int n = text.LengthInTextElements - 1; n >= 0 &&
            TextRenderer.MeasureText(shown, popup.Font, Size.Empty, flags).Width > budget; n--)
            shown = (n == 0 ? "" : text.SubstringByTextElements(0, n)) + "…";
        return shown.Replace("&", "&&");
    }

    private readonly ContextMenuStrip menu = CreateTrayMenu();
    private readonly ToolStripMenuItem menuHeader = new ToolStripMenuItem(Lang.T("pending")) { Enabled = false };
    private readonly ToolStripMenuItem menuLeft = new ToolStripMenuItem(Lang.T("lm") + " (L)");
    private readonly ToolStripMenuItem menuRight = new ToolStripMenuItem(Lang.T("rm") + " (R)");
    private readonly ToolStripMenuItem menuStartup = new ToolStripMenuItem(Lang.T("startup"));
    private readonly Stopwatch clock = Stopwatch.StartNew();

    private readonly MouseSlotTracker slots = new MouseSlotTracker();
    private MouseConfig config;
    private SettingsWindow settings;
    private bool disposed;

    public DualMouseContext()
    {
        string loadError;
        bool recovered;
        config = MouseConfig.LoadFrom(ConfigPath, DeviceNameResolver.ResolveBaseName, out loadError, out recovered);
        if (!String.IsNullOrEmpty(loadError))
        {
            string notice = recovered ? Lang.T("recovered") : Lang.T("load");
            MessageBox.Show(notice + "\n" + loadError, "DualMouse");
        }

        pausedLeftIcon = TrayIconFactory.CreateBadgeIcon(Hand.Left, true);
        pausedRightIcon = TrayIconFactory.CreateBadgeIcon(Hand.Right, true);
        leftIcon = TrayIconFactory.CreateBadgeIcon(Hand.Left);
        rightIcon = TrayIconFactory.CreateBadgeIcon(Hand.Right);

        window = new MouseWindow();
        window.Input += OnInput;
        window.DeviceChanged += OnDeviceChanged;
        window.ShowRequested += ShowSettings;

        menuLeft.Click += (s, e) => SelectSlotHand(slots.ActivePath, slots.ActiveBaseName, Hand.Left);
        menuRight.Click += (s, e) => SelectSlotHand(slots.ActivePath, slots.ActiveBaseName, Hand.Right);
        menuPause.Click += (s, e) => {
            if (!activity.CanChangeManually()) return;
            activity.Reset(clock.ElapsedMilliseconds);
            engine.SetPaused(!engine.Paused);
            RefreshUi();
        };
        menuStartup.Click += (s, e) => ToggleStartup();
        var openSettings = new ToolStripMenuItem(Lang.T("settings"));
        boldMenuFont = new Font(menu.Font, FontStyle.Bold);
        openSettings.Font = boldMenuFont;
        openSettings.Click += (s, e) => ShowSettings();
        var exit = new ToolStripMenuItem(Lang.T("exit"));
        exit.Click += (s, e) => ExitThread();

        var language = new ToolStripMenuItem();
        string[] names = Lang.Names;
        Action localize = () => {
            language.Text = Lang.T("language");
            foreach (ToolStripItem entry in menu.Items)
                entry.RightToLeft = Lang.Rtl ? RightToLeft.Yes : RightToLeft.No;
            language.DropDownItems[0].Text = Lang.T("system");
            foreach (ToolStripItem entry in language.DropDownItems)
            {
                var item = entry as ToolStripMenuItem;
                if (item != null) item.Checked = (string)item.Tag == Lang.Choice;
            }
            menuLeft.Text = Lang.T("lm") + " (L)";
            menuRight.Text = Lang.T("rm") + " (R)";
            menuPause.Text = Lang.T("pause");
            menuStartup.Text = Lang.T("startup");
            openSettings.Text = Lang.T("settings");
            exit.Text = Lang.T("exit");
        };
        for (int i = 0; i < names.Length; i++)
        {
            // English, Europe, East and Southeast Asia, South Asia, Americas, Middle East and Africa.
            switch (Lang.Codes[i])
            {
                case "en-US": case "de-DE": case "zh-CN": case "hi-IN": case "pt-BR": case "ar-SA":
                    language.DropDownItems.Add(new ToolStripSeparator());
                    break;
            }
            var option = new ToolStripMenuItem(names[i]) { Tag = Lang.Codes[i] };
            option.Click += (sender, args) => {
                string code = (string)option.Tag;
                try { Lang.Save(code); }
                catch (Exception ex) { ShowNotice(Lang.T("save") + " " + ex.Message, true); return; }
                Lang.Load(code);
                localize();
                if (settings != null)
                {
                    Point location = settings.Location;
                    settings.Close();
                    ShowSettings();
                    Rectangle area = Screen.FromPoint(location).WorkingArea;
                    int x = Math.Max(area.Left, Math.Min(location.X, area.Right - settings.Width));
                    int y = Math.Max(area.Top, Math.Min(location.Y, area.Bottom - settings.Height));
                    settings.Location = new Point(x, y);
                }
                else RefreshUi();
            };
            option.RightToLeft = RightToLeft.No;
            language.DropDownItems.Add(option);
        }
        menu.Items.AddRange(new ToolStripItem[]
        {
            menuHeader, menuLeft, menuRight, menuPause, new ToolStripSeparator(),
            openSettings, menuStartup, language, new ToolStripSeparator(), exit
        });
        localize();
        menu.Opening += (s, e) => RefreshUi();

        tray = new NotifyIcon
        {
            Icon = Native.IsSwapped() ? leftIcon : rightIcon,
            Text = "DualMouse",
            ContextMenuStrip = menu,
            Visible = true
        };
        tray.MouseClick += (s, e) => {
            if (e.Button != MouseButtons.Left) return;
            ShowSettings();
        };
        RefreshUi();
    }

    public void ShowSettingsIfUnconfigured()
    {
        if (config.Devices == null || config.Devices.Count == 0) ShowSettings();
    }

    public void ShowSettings()
    {
        if (settings == null)
        {
            settings = new SettingsWindow(SelectSlotHand, ToggleStartup);
            settings.FormClosed += (s, e) => { settings = null; };
        }
        RefreshUi();
        if (!settings.Visible) settings.Show();
        if (settings.WindowState == FormWindowState.Minimized) settings.WindowState = FormWindowState.Normal;
        settings.BringToFront();
        settings.Activate();
    }

    private static string StartupCommand { get { return "\"" + Application.ExecutablePath + "\" --tray"; } }
    private static string LegacyStartupCommand { get { return "\"" + Application.ExecutablePath + "\""; } }

    private bool IsStartupEnabled()
    {
        try
        {
            using (var key = Registry.CurrentUser.OpenSubKey(RunKey))
            {
                if (key == null) return false;
                string value = key.GetValue("DualMouse") as string;
                return MatchesStartupCommand(value);
            }
        }
        catch (System.Security.SecurityException) { return false; }
        catch (UnauthorizedAccessException) { return false; }
    }

    internal static bool MatchesStartupCommand(string value)
    {
        return String.Equals(value, StartupCommand, StringComparison.OrdinalIgnoreCase) ||
               String.Equals(value, LegacyStartupCommand, StringComparison.OrdinalIgnoreCase);
    }

    private void ToggleStartup()
    {
        bool enabled = IsStartupEnabled();
        try
        {
            using (var key = Registry.CurrentUser.CreateSubKey(RunKey))
            {
                if (enabled) key.DeleteValue("DualMouse", false);
                else key.SetValue("DualMouse", StartupCommand);
            }
        }
        catch (Exception ex) { ShowNotice(Lang.T("toggle") + " " + ex.Message, true); }
        RefreshUi();
    }

    private void SelectSlotHand(string path, string baseName, Hand hand)
    {
        if (engine.Paused || !activity.CanChangeManually() || String.IsNullOrEmpty(path)) return;
        string bn = String.IsNullOrEmpty(baseName) ? DeviceNameResolver.ResolveBaseName(path) : baseName;
        var updated = config.SetHand(path, bn, hand);
        if (!TrySaveConfig(updated)) return;
        if (!String.IsNullOrEmpty(slots.ActivePath) && String.Equals(slots.ActivePath, path, StringComparison.OrdinalIgnoreCase))
        {
            engine.RefreshActive(slots.ActivePath, config);
        }
        RefreshUi();
        if (settings == null || !settings.Visible)
            ShowNotice(String.Format(Lang.T("set"), Lang.Device(FormatDisplayName(path, bn)), Lang.T(hand == Hand.Left ? "lm" : "rm")));
    }

    private bool TrySaveConfig(MouseConfig updated)
    {
        try
        {
            updated.SaveTo(ConfigPath);
            config = updated;
            return true;
        }
        catch (Exception ex)
        {
            ShowNotice(Lang.T("save") + " " + ex.Message, true);
            return false;
        }
    }

    private void OnInput(IntPtr device, Native.RawMouse mouse)
    {
        if (engine.Paused) return;
        long now = clock.ElapsedMilliseconds;
        IntPtr active = engine.ActiveDevice;
        bool familiar = device != active && paths.ContainsKey(device);
        if (!activity.ShouldActivate(device, mouse, now, active, familiar)) return;

        string path;
        if (!paths.TryGetValue(device, out path))
        {
            path = Native.DevicePath(device);
            if (String.IsNullOrEmpty(path)) return;
            paths[device] = path;
        }

        // Apply the mapping before any synchronous HID name lookup or UI work.
        engine.ApplyDevice(device, path, config);
        string bn;
        if (!baseNames.TryGetValue(device, out bn))
        {
            var saved = config.FindEntry(path);
            bn = saved != null && !String.IsNullOrEmpty(saved.Name)
                ? saved.Name
                : DeviceNameResolver.ResolveBaseName(path);
            baseNames[device] = bn;
        }

        slots.OnMove(path, bn);
        RefreshUi();
    }

    private void OnDeviceChanged(IntPtr device)
    {
        string path;
        paths.TryGetValue(device, out path);
        paths.Remove(device);
        baseNames.Remove(device);
        activity.Forget(device);
        slots.OnDisconnect(path);
        if (engine.ActiveDevice == device)
        {
            engine.ForgetDevice(device);
        }
        RefreshUi();
    }

    private string FormatDisplayName(string path, string baseName)
    {
        if (String.IsNullOrEmpty(path)) return "鼠标";
        string bn = String.IsNullOrEmpty(baseName) ? "鼠标" : baseName;
        var matching = new List<string>();
        foreach (var kv in baseNames)
        {
            if (String.Equals(kv.Value, bn, StringComparison.OrdinalIgnoreCase))
            {
                string p;
                if (paths.TryGetValue(kv.Key, out p)) matching.Add(p);
            }
        }
        for (int i = 0; i < 2; i++)
        {
            var slot = slots.GetSlot(i);
            if (!slot.IsEmpty && String.Equals(slot.BaseName, bn, StringComparison.OrdinalIgnoreCase))
                matching.Add(slot.Path);
        }
        if (config != null && config.Devices != null)
        {
            for (int i = 0; i < config.Devices.Count; i++)
            {
                var entry = config.Devices[i];
                if (entry != null && String.Equals(entry.Name, bn, StringComparison.OrdinalIgnoreCase))
                    matching.Add(entry.Path);
            }
        }
        return DeviceNameResolver.FormatDisplayName(bn, path, matching);
    }

    private void RefreshUi()
    {
        string activePath = slots.ActivePath;
        bool hasActive = !String.IsNullOrEmpty(activePath);
        Hand effective = hasActive ? MouseSwitchEngine.EffectiveHand(activePath, config) : (Native.IsSwapped() ? Hand.Left : Hand.Right);
        string display = hasActive ? FormatDisplayName(activePath, slots.ActiveBaseName) : null;

        bool swapped = Native.IsSwapped();
        bool paused = engine.Paused;
        menuPause.Enabled = true;
        menuPause.Checked = paused;
        string pauseLabel = Lang.T("paused");
        tray.Icon = paused ? (swapped ? pausedLeftIcon : pausedRightIcon) : (swapped ? leftIcon : rightIcon);
        string displayTag = hasActive ? Regex.Match(display, @" · #[a-zA-Z0-9]+$").Value : "";
        string briefDevice = hasActive ? Lang.Device(DeviceNameResolver.ShortDeviceName(display)) + displayTag : null;
        string tip = hasActive
            ? "DualMouse - " + (swapped ? Lang.T("left") : Lang.T("right")) + " (" + briefDevice + ")"
            : "DualMouse - " + (swapped ? Lang.T("lm") : Lang.T("rm"));
        if (paused)
        {
            effective = swapped ? Hand.Left : Hand.Right;
            tip = "DualMouse - " + pauseLabel + " · " + Lang.T(swapped ? "lm" : "rm");
        }
        tray.Text = TruncateTrayText(tip);

        string title = paused ? tip : hasActive ? Lang.T("current") + briefDevice : Lang.T("pending");
        if (menuHeader.ToolTipText != title)
        {
            menuHeader.Text = TrayCaption(menu, paused ? pauseLabel : title);
            menuHeader.ToolTipText = title;
        }
        bool canSelect = !paused && hasActive;
        menuLeft.Enabled = menuRight.Enabled = canSelect;
        menuLeft.Checked = (paused || canSelect) && effective == Hand.Left;
        menuRight.Checked = (paused || canSelect) && effective == Hand.Right;

        bool startup = IsStartupEnabled();
        menuStartup.Checked = startup;

        if (settings != null)
            settings.UpdateState(slots, config, startup, FormatDisplayName, paused);
    }

    private void ShowNotice(string text, bool isError = false)
    {
        if (settings != null && settings.Visible)
        {
            if (isError) MessageBox.Show(settings, text, "DualMouse", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
        else
        {
            tray.ShowBalloonTip(3000, "DualMouse", text, isError ? ToolTipIcon.Warning : ToolTipIcon.Info);
        }
    }

    protected override void Dispose(bool disposing)
    {
        try
        {
            if (!disposing || disposed) return;
            disposed = true;
            try
            {
                window.Dispose();
                if (settings != null) settings.Dispose();
                tray.Dispose();
                menu.Dispose();
                pausedLeftIcon.Dispose();
                pausedRightIcon.Dispose();
                leftIcon.Dispose();
                rightIcon.Dispose();
                boldMenuFont.Dispose();
            }
            finally { engine.RestoreOnExit(); }
        }
        finally { base.Dispose(disposing); }
    }
}
