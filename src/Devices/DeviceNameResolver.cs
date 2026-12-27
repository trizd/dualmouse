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

internal static class DeviceNameResolver
{
    public static string ResolveBaseName(string devicePath)
    {
        if (String.IsNullOrEmpty(devicePath)) return "鼠标";
        if (devicePath == Native.TouchpadPath) return "内置触控板";
        string hidName = TryHidProductString(devicePath);
        if (!String.IsNullOrEmpty(hidName)) return hidName;

        string regName = TryRegistryName(devicePath);
        if (!String.IsNullOrEmpty(regName)) return regName;

        string vidPid = ExtractVidPid(devicePath);
        return String.IsNullOrEmpty(vidPid) ? "鼠标" : "鼠标 (" + vidPid + ")";
    }

    public static string ShortDeviceName(string fullName)
    {
        if (String.IsNullOrWhiteSpace(fullName)) return "鼠标";
        string name = Regex.Replace(fullName.Trim(), @" · #[a-zA-Z0-9]+$", "");
        const RegexOptions opt = RegexOptions.IgnoreCase | RegexOptions.CultureInvariant;
        if (Regex.IsMatch(name, @"^(?:(?:Microsoft|Windows)\s+)?Precision Touchpad$|^(?:微软)?精[准确]式触控板$", opt))
            return "内置触控板";
        if (Regex.IsMatch(name, @"^(?:HID[- ]compliant mouse|符合 HID 标准的鼠标)$", opt))
            return "HID 鼠标";
        var vidPid = Regex.Match(name, @"VID_([0-9A-F]{4})&PID_([0-9A-F]{4})", opt);
        if (vidPid.Success)
            return vidPid.Groups[1].Value.ToUpperInvariant() + ":" + vidPid.Groups[2].Value.ToUpperInvariant();
        name = Regex.Replace(name, @"\bKeyboard\s*(?:and|&|\+)\s*Mouse\s+Combo(?:\s+\d+)?$", "", opt).Trim();
        string model = Regex.Replace(name, @"\b(?:2\.4\s*G(?:Hz)?|Device|Wireless|Bluetooth|USB|Receiver|Optical|Mouse|Cordless|HID)\b|无线鼠标|蓝牙鼠标|接收器", " ", opt);
        model = Regex.Replace(model, @"\s+", " ").Trim(' ', '-', '_', '(', ')');
        if (model.Length == 0) return Regex.IsMatch(fullName, @"\bReceiver\b", opt) ? "无线接收器" : "鼠标";
        var text = new System.Globalization.StringInfo(model);
        if (text.LengthInTextElements <= 15) return model;
        var code = Regex.Match(model, @"\b[A-Z]{1,5}[- ]?\d{2,6}[A-Z]*\b", opt);
        if (code.Success && code.Index > 0)
        {
            string compact = model.Split(' ')[0] + " " + code.Value;
            if (new System.Globalization.StringInfo(compact).LengthInTextElements <= 15) return compact;
        }
        var series = Regex.Match(model, @"\b(?:MX|ERGO)\s+[A-Za-z]+(?:\s+\d+[A-Z]*)?\b", opt);
        if (series.Success && new System.Globalization.StringInfo(series.Value).LengthInTextElements <= 18)
            return series.Value;
        var variant = Regex.Match(model, @"\b[A-Za-z]{3,}\s+V\d+(?:\s+(?:Pro|Mini|Plus|Lite|X))?\b", opt);
        if (variant.Success && new System.Globalization.StringInfo(variant.Value).LengthInTextElements <= 18)
            return variant.Value;
        return text.SubstringByTextElements(0, 14).TrimEnd() + "…";
    }

    public static string CleanDeviceDesc(string raw)
    {
        if (String.IsNullOrEmpty(raw)) return null;
        int semi = raw.LastIndexOf(';');
        string cleaned = semi >= 0 && semi + 1 < raw.Length ? raw.Substring(semi + 1) : raw;
        cleaned = cleaned.Trim();
        return cleaned.Length == 0 ? null : cleaned;
    }

    public static string ExtractVidPid(string devicePath)
    {
        if (String.IsNullOrEmpty(devicePath)) return null;
        var m = Regex.Match(devicePath, @"VID_[0-9A-Fa-f]{4}&PID_[0-9A-Fa-f]{4}", RegexOptions.IgnoreCase);
        return m.Success ? m.Value.ToUpperInvariant() : null;
    }

    public static string ShortTag(string devicePath)
    {
        unchecked
        {
            uint hash = 2166136261u;
            string norm = (devicePath ?? String.Empty).ToUpperInvariant();
            for (int i = 0; i < norm.Length; i++)
            {
                hash ^= norm[i];
                hash *= 16777619u;
            }
            uint folded = (hash ^ (hash >> 16)) & 0xFFFFu;
            return folded.ToString("X4");
        }
    }

    public static string FormatDisplayName(string baseName, string devicePath, IEnumerable<string> allPathsWithSameBaseName)
    {
        string label = String.IsNullOrEmpty(baseName) ? "鼠标" : baseName;
        if (String.IsNullOrEmpty(devicePath) || allPathsWithSameBaseName == null) return label;
        var unique = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (string p in allPathsWithSameBaseName)
        {
            if (!String.IsNullOrEmpty(p)) unique.Add(p);
            if (unique.Count > 1) return label + " · #" + ShortTag(devicePath);
        }
        return label;
    }

    private static string TryHidProductString(string devicePath)
    {
        const uint shareReadWrite = 0x00000001 | 0x00000002;
        const uint openExisting = 3;
        IntPtr handle = Native.CreateFile(devicePath, 0, shareReadWrite, IntPtr.Zero, openExisting, 0, IntPtr.Zero);
        if (handle == IntPtr.Zero || handle == new IntPtr(-1)) return null;
        try
        {
            var buf = new byte[256];
            if (!Native.HidD_GetProductString(handle, buf, (uint)buf.Length)) return null;
            string raw = Encoding.Unicode.GetString(buf);
            int nul = raw.IndexOf('\0');
            if (nul >= 0) raw = raw.Substring(0, nul);
            raw = raw.Trim();
            return raw.Length == 0 ? null : raw;
        }
        catch { return null; }
        finally { Native.CloseHandle(handle); }
    }

    private static string TryRegistryName(string devicePath)
    {
        try
        {
            string s = devicePath;
            if (s.StartsWith(@"\\?\") || s.StartsWith(@"\\.\")) s = s.Substring(4);
            int brace = s.IndexOf("#{", StringComparison.Ordinal);
            if (brace > 0) s = s.Substring(0, brace);
            s = s.Replace('#', '\\');
            using (var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + s))
            {
                if (key == null) return null;
                string friendly = key.GetValue("FriendlyName") as string;
                if (!String.IsNullOrEmpty(friendly)) return friendly.Trim();
                return CleanDeviceDesc(key.GetValue("DeviceDesc") as string);
            }
        }
        catch { return null; }
    }
}
