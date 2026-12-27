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

[DataContract]
internal sealed class MouseConfig
{
    private static readonly DataContractJsonSerializer Serializer =
        new DataContractJsonSerializer(typeof(MouseConfig));

    [DataMember(Name = "devices", EmitDefaultValue = false)]
    public List<DeviceEntry> Devices = new List<DeviceEntry>();

    [DataMember(Name = "left", EmitDefaultValue = false)]
    public string LegacyLeft;

    [DataMember(Name = "right", EmitDefaultValue = false)]
    public string LegacyRight;

    public DeviceEntry FindEntry(string path)
    {
        if (String.IsNullOrEmpty(path) || Devices == null) return null;
        for (int i = 0; i < Devices.Count; i++)
        {
            var entry = Devices[i];
            if (entry != null && String.Equals(entry.Path, path, StringComparison.OrdinalIgnoreCase))
                return entry;
        }
        return null;
    }

    public Hand? FindHand(string path)
    {
        var entry = FindEntry(path);
        return entry == null ? (Hand?)null : entry.ParsedHand;
    }

    public MouseConfig SetHand(string path, string name, Hand hand)
    {
        if (String.IsNullOrEmpty(path)) return this;
        var next = new List<DeviceEntry>();
        bool replaced = false;
        if (Devices != null)
        {
            for (int i = 0; i < Devices.Count; i++)
            {
                var entry = Devices[i];
                if (entry == null || String.IsNullOrEmpty(entry.Path)) continue;
                if (String.Equals(entry.Path, path, StringComparison.OrdinalIgnoreCase))
                {
                    next.Add(new DeviceEntry
                    {
                        Path = path,
                        Name = String.IsNullOrEmpty(name) ? entry.Name : name,
                        HandValue = DeviceEntry.FormatHand(hand)
                    });
                    replaced = true;
                }
                else
                {
                    next.Add(new DeviceEntry
                    {
                        Path = entry.Path,
                        Name = entry.Name,
                        HandValue = entry.HandValue
                    });
                }
            }
        }
        if (!replaced)
        {
            next.Add(new DeviceEntry
            {
                Path = path,
                Name = name,
                HandValue = DeviceEntry.FormatHand(hand)
            });
        }
        return new MouseConfig { Devices = next };
    }

    public MouseConfig Forget(string path)
    {
        if (String.IsNullOrEmpty(path) || Devices == null) return this;
        var next = new List<DeviceEntry>();
        for (int i = 0; i < Devices.Count; i++)
        {
            var entry = Devices[i];
            if (entry == null || String.IsNullOrEmpty(entry.Path)) continue;
            if (!String.Equals(entry.Path, path, StringComparison.OrdinalIgnoreCase))
            {
                next.Add(new DeviceEntry
                {
                    Path = entry.Path,
                    Name = entry.Name,
                    HandValue = entry.HandValue
                });
            }
        }
        return new MouseConfig { Devices = next };
    }

    public void MigrateLegacy(Func<string, string> nameResolver)
    {
        if (Devices == null) Devices = new List<DeviceEntry>();
        if (Devices.Count == 0)
        {
            if (!String.IsNullOrEmpty(LegacyLeft))
            {
                string name = nameResolver != null ? nameResolver(LegacyLeft) : "左手鼠标";
                Devices.Add(new DeviceEntry { Path = LegacyLeft, Name = name, HandValue = "left" });
            }
            if (!String.IsNullOrEmpty(LegacyRight) &&
                !String.Equals(LegacyRight, LegacyLeft, StringComparison.OrdinalIgnoreCase))
            {
                string name = nameResolver != null ? nameResolver(LegacyRight) : "右手鼠标";
                Devices.Add(new DeviceEntry { Path = LegacyRight, Name = name, HandValue = "right" });
            }
        }
        LegacyLeft = null;
        LegacyRight = null;
    }

    public static MouseConfig LoadFrom(string filePath)
    {
        string ignored;
        return LoadFrom(filePath, null, out ignored);
    }

    public static MouseConfig LoadFrom(string filePath, Func<string, string> nameResolver)
    {
        string ignored;
        return LoadFrom(filePath, nameResolver, out ignored);
    }

    public static MouseConfig LoadFrom(string filePath, Func<string, string> nameResolver, out string error)
    {
        bool ignoredRecovered;
        return LoadFrom(filePath, nameResolver, out error, out ignoredRecovered);
    }

    public static MouseConfig LoadFrom(string filePath, Func<string, string> nameResolver, out string error, out bool recovered)
    {
        error = null;
        recovered = false;
        string backupPath = filePath + ".bak";
        string quarantine = null;
        try
        {
            return ReadObject(filePath, nameResolver);
        }
        catch (FileNotFoundException) { }
        catch (DirectoryNotFoundException) { return new MouseConfig(); }
        catch (Exception ex)
        {
            error = ex.Message;
            if (!(ex is SerializationException || ex is System.Xml.XmlException ||
                  ex is FormatException)) return new MouseConfig();

            quarantine = QuarantineCorruptFile(filePath);
            // Never overwrite the original if it could not be preserved.
            if (quarantine == null) return new MouseConfig();
            error += " (" + Path.GetFileName(quarantine) + ")";
        }

        try
        {
            MouseConfig restored;
            // A missing primary can also mean an interrupted recovery.
            // Never overwrite a file created concurrently or rotate the good backup.
            string temp = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                File.Copy(backupPath, temp);
                restored = ReadObject(temp, nameResolver);
                File.Move(temp, filePath);
            }
            finally { if (File.Exists(temp)) File.Delete(temp); }
            recovered = true;
            error = Path.GetFileName(backupPath);
            if (quarantine != null) error += "\n" + Path.GetFileName(quarantine);
            return restored;
        }
        catch (FileNotFoundException) { }
        catch (Exception ex)
        {
            error = (error == null ? "" : error + "\n") + ex.Message;
        }
        return new MouseConfig();
    }

    private static MouseConfig ReadObject(string path, Func<string, string> nameResolver)
    {
        using (var stream = File.OpenRead(path))
        {
            var cfg = (MouseConfig)Serializer.ReadObject(stream);
            if (cfg == null || (cfg.Devices == null &&
                String.IsNullOrWhiteSpace(cfg.LegacyLeft) && String.IsNullOrWhiteSpace(cfg.LegacyRight)))
                throw new SerializationException("Invalid configuration: missing devices.");
            cfg.MigrateLegacy(nameResolver);
            cfg.Validate();
            return cfg;
        }
    }

    private void Validate()
    {
        var paths = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (Devices == null) throw new SerializationException("Missing devices.");
        foreach (var entry in Devices)
        {
            if (entry == null || String.IsNullOrWhiteSpace(entry.Path) || !paths.Add(entry.Path) ||
                !(String.Equals(entry.HandValue, "left", StringComparison.OrdinalIgnoreCase) ||
                  String.Equals(entry.HandValue, "right", StringComparison.OrdinalIgnoreCase)))
                throw new SerializationException("Invalid or duplicate mouse entry.");
        }
    }

    private static string QuarantineCorruptFile(string filePath)
    {
        string dest = filePath + ".corrupt-" + DateTime.UtcNow.ToString("yyyyMMddHHmmssfff",
            System.Globalization.CultureInfo.InvariantCulture) + "-" + Guid.NewGuid().ToString("N") + ".bak";
        try { File.Move(filePath, dest); }
        catch (IOException) { return null; }
        catch (UnauthorizedAccessException) { return null; }

        // Only prune files with DualMouse's timestamped names, including the old numeric suffix.
        try
        {
            string name = Path.GetFileName(filePath);
            var pattern = new Regex("^" + Regex.Escape(name) + @"\.corrupt-[0-9]{17}(?:-(?:[0-9]+|[0-9a-f]{32}))?\.bak$");
            var copies = new List<FileInfo>();
            foreach (var file in new DirectoryInfo(Path.GetDirectoryName(Path.GetFullPath(filePath))).GetFiles(name + ".corrupt-*.bak"))
                if (pattern.IsMatch(file.Name) && file.Name != Path.GetFileName(dest)) copies.Add(file);
            copies.Sort((a, b) => String.CompareOrdinal(b.Name, a.Name));
            for (int i = 4; i < copies.Count; i++) copies[i].Delete();
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
        return dest;
    }

    // Both files are staged beside the destination, so each rename stays on one volume.
    [DllImport("kernel32.dll", EntryPoint = "MoveFileExW", CharSet = CharSet.Unicode,
        ExactSpelling = true, SetLastError = true)]
    private static extern bool MoveFileEx(string source, string destination, uint flags);

    private static void CommitFile(string staged, string destination)
    {
        const uint ReplaceExisting = 1;
        const uint WriteThrough = 8;
        if (!MoveFileEx(staged, destination, ReplaceExisting | WriteThrough))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    public void SaveTo(string filePath)
    {
        Validate();
        string dir = Path.GetDirectoryName(filePath);
        if (!String.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string temp = filePath + "." + Guid.NewGuid().ToString("N") + ".tmp";
        string previous = temp + ".previous.tmp";
        try
        {
            using (var stream = File.Open(temp, FileMode.CreateNew, FileAccess.Write, FileShare.None))
            {
                Serializer.WriteObject(stream, this);
                stream.Flush(true);
            }
            if (!File.Exists(filePath))
            {
                File.Move(temp, filePath);
                return;
            }

            // Validate the exact bytes being rotated. Until the final rename succeeds,
            // the old configuration remains readable at its original path.
            File.Copy(filePath, previous);
            ReadObject(previous, null);
            CommitFile(previous, filePath + ".bak");
            CommitFile(temp, filePath);
        }
        finally
        {
            if (File.Exists(temp)) File.Delete(temp);
            if (File.Exists(previous)) File.Delete(previous);
        }
    }
}
