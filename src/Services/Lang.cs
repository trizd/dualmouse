using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

internal static class Lang
{
    internal static readonly string Preference = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "DualMouse", "language.txt");

    internal static void Save(string code)
    {
        string dir = Path.GetDirectoryName(Preference);
        if (!String.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        string tempPath = Preference + ".tmp";
        try
        {
            File.WriteAllText(tempPath, code);
            if (File.Exists(Preference)) File.Replace(tempPath, Preference, null);
            else File.Move(tempPath, Preference);
        }
        finally
        {
            if (File.Exists(tempPath)) File.Delete(tempPath);
        }
    }
    internal static readonly string[] Codes = { "auto", "en-US", "de-DE", "fr-FR", "es-ES", "pt-PT", "ru-RU", "zh-CN", "zh-TW", "ja-JP", "id-ID", "hi-IN", "mr-IN", "bn-BD", "ur-PK", "pt-BR", "ar-SA", "ar-EG", "pcm-NG" };
    internal static readonly string[] Names = { "", "English", "Deutsch", "Français", "Español", "Português (Portugal)", "Русский", "简体中文", "繁體中文", "日本語", "Bahasa Indonesia", "हिन्दी", "मराठी", "বাংলা", "اردو", "Português (Brasil)", "العربية", "العربية (مصر)", "Naijá (Pidgin)" };
    internal static bool Rtl { get; private set; }
    internal static string Choice = "auto";
    static Dictionary<string,string> words;
    static Dictionary<string,string> fallbackWords;

    internal static string Resolve(string culture)
    {
        string c = culture.ToLowerInvariant();
        if (c == "ja" || c.StartsWith("ja-")) return "ja-JP";
        if (c == "zh" || c.StartsWith("zh-"))
            return Regex.IsMatch(c, @"-(tw|hk|mo|hant|cht)(-|$)") ? "zh-TW" : "zh-CN";
        string language = c.Split('-')[0];
        if (language == "pt") return c == "pt-br" || c == "pt" ? "pt-BR" : "pt-PT";
        if (c == "ar-eg" || language == "arz") return "ar-EG";
        foreach (string code in Codes)
            if (code.StartsWith(language + "-", StringComparison.OrdinalIgnoreCase)) return code;
        return "en-US";
    }

    static Dictionary<string,string> ReadDictionary(string id)
    {
        byte[] json = ReadLanguageBytes(id);
        using (var data = new MemoryStream(json))
        {
            var serializer = new DataContractJsonSerializer(typeof(Dictionary<string,string>),
                new DataContractJsonSerializerSettings { UseSimpleDictionaryFormat = true });
            return (Dictionary<string,string>)serializer.ReadObject(data);
        }
    }

    internal static void Load(string code)
    {
        if (Array.IndexOf(Codes, code) < 0) code = "auto";
        string id = code == "auto" ? Resolve(System.Globalization.CultureInfo.CurrentUICulture.Name) : code;
        words = ReadDictionary(id);
        Rtl = id == "ar-SA" || id == "ar-EG" || id == "ur-PK";
        Choice = code;
    }

    static byte[] ReadLanguageBytes(string id)
    {
        using (var stream = typeof(Lang).Assembly.GetManifestResourceStream("langs.bin"))
        {
            if (stream == null) throw new InvalidOperationException("Missing embedded resource: langs.bin");
            using (var deflate = new DeflateStream(stream, CompressionMode.Decompress))
            using (var reader = new BinaryReader(deflate, Encoding.UTF8))
            {
                while (true)
                {
                    string code;
                    try { code = reader.ReadString(); }
                    catch (EndOfStreamException) { break; }
                    int length = reader.ReadInt32();
                    byte[] json = reader.ReadBytes(length);
                    if (code == id) return json;
                }
            }
        }
        throw new InvalidOperationException("Missing language resource: " + id);
    }

    internal static void Initialize()
    {
        string choice = "auto";
        try { if (File.Exists(Preference)) choice = File.ReadAllText(Preference).Trim(); }
        catch (UnauthorizedAccessException) { }
        catch (IOException) { }
        catch (System.Security.SecurityException) { }
        Load(choice);
    }

    internal static string T(string key)
    {
        string value;
        if (words != null && words.TryGetValue(key, out value)) return value;
        if (fallbackWords == null) fallbackWords = ReadDictionary("en-US");
        return fallbackWords[key];
    }

    internal static string Device(string name)
    {
        if (name == null) return "";
        Match tagMatch = Regex.Match(name, @" · #[a-zA-Z0-9]+$");
        string suffix = tagMatch.Success ? tagMatch.Value : "";
        string core = tagMatch.Success ? name.Substring(0, tagMatch.Index) : name;
        if (core == "内置触控板") return T("pad") + suffix;
        if (core == "无线接收器") return T("receiver") + suffix;
        if (core == "HID 鼠标") return T("hid") + suffix;
        if (core == "鼠标") return T("mouse") + suffix;
        if (core == "左手鼠标") return T("lm") + suffix;
        if (core == "右手鼠标") return T("rm") + suffix;
        if (core.StartsWith("鼠标 (", StringComparison.Ordinal))
            return T("mouse") + core.Substring(2) + suffix;
        return name;
    }
}
