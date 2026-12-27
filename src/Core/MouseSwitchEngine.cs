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

internal sealed class MouseSwitchEngine
{
    private readonly bool originalSwap;
    private readonly Func<bool> isSwapped;
    private readonly Action<bool> setSwap;
    private readonly Func<bool?> savedSwap;
    private bool deviceSwap;
    private bool applied;
    public bool Paused { get; private set; }

    private bool manualPause;

    public void SetPaused(bool paused)
    {
        manualPause = paused;
        UpdatePause();
    }

    private void UpdatePause()
    {
        bool paused = manualPause;
        if (Paused == paused) return;
        Paused = paused;
        if (paused)
        {
            ApplySwap(savedSwap() ?? originalSwap);
            applied = false;
        }
        else if (ActiveDevice != IntPtr.Zero) ApplySwap(deviceSwap);
    }

    private static bool? ReadWindowsPreference()
    {
        try
        {
            object value = Registry.GetValue(@"HKEY_CURRENT_USER\Control Panel\Mouse", "SwapMouseButtons", null);
            string text = Convert.ToString(value).Trim();
            if (text == "0") return false;
            if (text == "1") return true;
        }
        catch (UnauthorizedAccessException) { }
        catch (System.Security.SecurityException) { }
        catch (IOException) { }
        return null;
    }

    public IntPtr ActiveDevice { get; private set; }

    public MouseSwitchEngine()
        : this(Native.IsSwapped(), Native.IsSwapped, v => Native.SwapMouseButton(v), ReadWindowsPreference) { }

    public MouseSwitchEngine(bool originalSwap, Func<bool> isSwapped, Action<bool> setSwap, Func<bool?> savedSwap = null)
    {
        this.originalSwap = originalSwap;
        this.isSwapped = isSwapped;
        this.setSwap = setSwap;
        this.savedSwap = savedSwap ?? (() => null);
    }

    public static Hand EffectiveHand(string path, MouseConfig cfg)
    {
        if (cfg == null) return Hand.Right;
        return cfg.FindHand(path) ?? Hand.Right;
    }

    public bool ApplyDevice(IntPtr device, string path, MouseConfig cfg)
    {
        if (Paused) return false;
        ActiveDevice = device;
        return ApplyPath(path, cfg);
    }

    public bool RefreshActive(string path, MouseConfig cfg)
    {
        if (Paused || ActiveDevice == IntPtr.Zero || String.IsNullOrEmpty(path)) return false;
        return ApplyPath(path, cfg);
    }

    private bool ApplyPath(string path, MouseConfig cfg)
    {
        deviceSwap = EffectiveHand(path, cfg) == Hand.Left;
        return ApplySwap(deviceSwap);
    }

    private bool ApplySwap(bool swap)
    {
        if (isSwapped() == swap) return false;
        setSwap(swap);
        applied = true;
        return true;
    }

    public void ForgetDevice(IntPtr device)
    {
        if (ActiveDevice == device) ActiveDevice = IntPtr.Zero;
    }

    public void RestoreOnExit()
    {
        // While paused Windows already owns the setting.
        if (!Paused && applied) ApplySwap(savedSwap() ?? originalSwap);
        applied = false;
    }
}
