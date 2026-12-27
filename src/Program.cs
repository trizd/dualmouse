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

[assembly: AssemblyTitle("DualMouse")]
[assembly: AssemblyDescription("Automatic left/right primary button switching for multiple mice on Windows")]
[assembly: AssemblyCompany("DualMouse")]
[assembly: AssemblyProduct("DualMouse")]
[assembly: AssemblyCopyright("Copyright (c) 2026 trizd")]
[assembly: AssemblyVersion("0.2.0.0")]
[assembly: AssemblyFileVersion("0.2.0.0")]
[assembly: AssemblyInformationalVersion("0.2.0")]

internal static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        bool created;
        using (var instance = new Mutex(false, @"Local\DualMouse", out created))
        {
            if (!created)
            {
                IntPtr existing = Native.FindWindowEx(new IntPtr(-3), IntPtr.Zero, null, Native.MessageWindowTitle);
                if (existing != IntPtr.Zero) Native.PostMessage(existing, Native.WmShowSettings, IntPtr.Zero, IntPtr.Zero);
                return 0;
            }
            Lang.Initialize();
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                bool silentTray = args != null && Array.Exists(args,
                    a => String.Equals(a, "--tray", StringComparison.OrdinalIgnoreCase));
                using (var app = new DualMouseContext())
                {
                    if (silentTray) app.ShowSettingsIfUnconfigured();
                    else app.ShowSettings();
                    Application.Run(app);
                }
                return 0;
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.Message, Lang.T("fail"), MessageBoxButtons.OK, MessageBoxIcon.Error);
                return 1;
            }
        }
    }
}
