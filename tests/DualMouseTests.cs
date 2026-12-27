using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

internal static class DualMouseTests
{
    private static int passed;

    private static void Assert(bool condition, string message)
    {
        if (!condition) throw new Exception("Assertion failed: " + message);
        passed++;
    }

    public static int Main()
    {
        try
        {
            Assert(Lang.Resolve("zh-HK") == "zh-TW" && Lang.Resolve("zh-SG") == "zh-CN", "Chinese variants");
            Assert(Lang.Resolve("ja-JP") == "ja-JP" && Lang.Resolve("fr-CA") == "fr-FR" && Lang.Resolve("xx-XX") == "en-US", "language fallback");
            foreach (string code in Lang.Codes)
            {
                Lang.Load(code);
                if (code != "auto") Assert(Lang.Resolve(code) == code, "locale match " + code);
                Assert(!String.IsNullOrEmpty(Lang.Names[Array.IndexOf(Lang.Codes,code)]) || code == "auto", "language menu " + code);
                Assert(String.Format(Lang.T("set"), "A", "B").Contains("B"), "mode notice " + code);
                using (var menu = DualMouseContext.CreateTrayMenu())
                {
                    menu.Items.Add(Lang.T("pending")).Enabled = false;
                    foreach (string key in new[] { "lm", "rm", "pause", "settings", "startup", "language", "exit" })
                        menu.Items.Add(Lang.T(key));
                    ((ToolStripMenuItem)menu.Items[6]).DropDownItems.Add("English");
                    foreach (int selected in new[] { 1, 2 })
                    {
                        ((ToolStripMenuItem)menu.Items[selected]).Checked = true;
                        menu.Show(0, 0);
                        Assert(menu.Items[7].Bounds.Bottom <= menu.Height && menu.Items[1].Height >= menu.Font.Height, "menu height fits");
                        foreach (ToolStripItem item in menu.Items)
                        {
                            if (!item.Enabled) continue;
                            Assert(menu.GetItemAt(menu.Width - 3, item.Bounds.Top + item.Height / 2) == item,
                                "right edge " + code + item.Bounds + " " + menu.Size);
                        }
                        menu.Close();
                        ((ToolStripMenuItem)menu.Items[selected]).Checked = false;
                    }
                }
                using (var w = new SettingsWindow((path,name,hand) => {}, () => {}))
                {
                    var tr = new MouseSlotTracker();
                    w.UpdateState(tr, new MouseConfig(), false);
                    w.Show();
                    Application.DoEvents();
                    using (var g = w.CreateGraphics())
                        Assert(w.ClientSize.Width >= (int)Math.Round(280 * g.DpiX / 96) && w.Width <= Screen.FromControl(w).WorkingArea.Width && w.ClientSize.Height > 0 && w.Height <= Screen.FromControl(w).WorkingArea.Height, "window size " + code);
                    Assert(w.Text == Lang.T("title"), "localized title " + code);
                    tr.OnMove("pad", "内置触控板");
                    w.UpdateState(tr, new MouseConfig(), true);
                    Application.DoEvents();
                    Assert(w.GetSlotTitle(0).Contains(Lang.T("pad")), "localized pad " + code);
                    foreach (Control panel in w.Controls)
                    {
                        var scroll = panel as TableLayoutPanel;
                        if (scroll != null && scroll.Dock == DockStyle.Fill)
                            Assert(!scroll.VerticalScroll.Visible && !scroll.HorizontalScroll.Visible, "no scrollbar " + code);
                        foreach (Control child in panel.Controls)
                        {
                            Assert(panel.ClientRectangle.Contains(child.Bounds), "layout " + code + child.Text);
                            if (child is CheckBox) Assert(child.Width >= child.PreferredSize.Width, "startup fits " + code);
                        }
                    }
                }
            }
            Lang.Load("zh-CN");
            foreach (int dpi in new[] { 96, 120, 144, 168, 192 })
            {
                Assert(DualMouseContext.TrayWidth(dpi) == 220 * dpi / 96, "tray DPI " + dpi);
                Assert(SettingsWindow.ClientAtDpi(dpi) == new Size(280 * dpi / 96, (int)Math.Round(350 * dpi / 96.0)), "window DPI " + dpi);
            }
            TestConfigDefaultsAndPersistence();
            TestRecoveryEdges();
            TestLegacyMigrationAndCorruptJson();
            TestPause();
            TestAutomaticTakeover();
            TestInterleavedMotion();
            TestActivityDebounceAndGap();
            TestHeldDragBlockAndUacRecovery();
            TestUnrecordedDeviceSwitchesBackToRight();
            TestDeviceNameFormattingAndDisambiguation();
            TestTrayIconsAndSettingsWindow();
            TestSlotTrackerAndDisambiguation();
            TestOpenSourceHardeningFixes();
            Console.WriteLine("ALL PASS (" + passed + " assertions)");
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.ToString());
            if (ex.InnerException != null) Console.Error.WriteLine("Inner: " + ex.InnerException.Message);
            return 1;
        }
    }

    private static void TestConfigDefaultsAndPersistence()
    {
        var cfg = new MouseConfig();
        Assert(cfg.FindHand(@"\\?\HID#VID_1#A") == null, "unrecorded returns null");
        cfg = cfg.SetHand(@"\\?\HID#VID_1#A", "Mouse A", Hand.Left);
        Assert(cfg.FindHand(@"\\?\hid#vid_1#a") == Hand.Left, "case-insensitive lookup");

        string tmp = Path.Combine(Path.GetTempPath(), "dm_test_" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            cfg.SaveTo(tmp);
            var loaded = MouseConfig.LoadFrom(tmp);
            Assert(loaded.Devices.Count == 1 && loaded.FindHand(@"\\?\HID#VID_1#A") == Hand.Left, "roundtrip");
            loaded = loaded.Forget(@"\\?\HID#VID_1#A");
            Assert(loaded.Devices.Count == 0 && loaded.FindHand(@"\\?\HID#VID_1#A") == null, "forget removes");
        }
        finally { if (File.Exists(tmp)) File.Delete(tmp); }
    }

    private static void TestRecoveryEdges()
    {
        string dir = Directory.CreateDirectory(Path.Combine(Path.GetTempPath(), "dm-recovery-" + Guid.NewGuid().ToString("N"))).FullName;
        string path = Path.Combine(dir, "config.json");
        string bak = path + ".bak";
        string err;
        bool recovered;
        try
        {
            MouseConfig.LoadFrom(path, null, out err, out recovered);
            Assert(!recovered && err == null && !File.Exists(path), "silent first launch");
            new MouseConfig().SetHand("a", "A", Hand.Left).SaveTo(bak);
            string saved = File.ReadAllText(bak);
            File.WriteAllText(path + ".corrupt-manual.bak", "keep");
            foreach (string value in new[] { null, "null", "{}", "{\"devices\":null}",
                "{\"devices\":[null]}", "{\"devices\":[{\"path\":\"a\",\"hand\":\"other\"}]}",
                "{\"devices\":[{\"hand\":\"left\"}]}",
                "{\"devices\":[{\"path\":\"a\",\"hand\":\"left\"},{\"path\":\"A\",\"hand\":\"right\"}]}",
                "{bad" })
            {
                if (value != null) File.WriteAllText(path, value);
                var cfg = MouseConfig.LoadFrom(path, null, out err, out recovered);
                Assert(recovered && cfg.FindHand("a") == Hand.Left, "restore invalid or missing config: " + value);
                Assert(File.ReadAllText(path) == saved && File.ReadAllText(bak) == saved, "backup intact");
            }
            Assert(Directory.GetFiles(dir, "config.json.corrupt-*.bak").Length == 6, "five archives plus manual file");
            Assert(File.ReadAllText(path + ".corrupt-manual.bak") == "keep", "unrelated file untouched");
            File.WriteAllText(path, "{\"devices\":[]}");
            var empty = MouseConfig.LoadFrom(path, null, out err, out recovered);
            Assert(!recovered && err == null && empty.Devices.Count == 0, "explicit empty stays empty");
            using (var locked = File.Open(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None))
            {
                MouseConfig.LoadFrom(path, null, out err, out recovered);
                Assert(!recovered && err != null && File.Exists(path), "locked primary is not corrupt");
            }
            var changed = empty.SetHand("b", "B", Hand.Right);
            bool blocked = false;
            using (var locked = File.Open(bak, FileMode.Open, FileAccess.Read, FileShare.None))
            {
                try { changed.SaveTo(path); }
                catch (System.ComponentModel.Win32Exception) { blocked = true; }
                catch (IOException) { blocked = true; }
            }
            Assert(blocked && File.ReadAllText(bak) == saved, "locked backup preserved");
            Assert(File.ReadAllText(path) == "{\"devices\":[]}", "failed rotation leaves primary untouched");
            Assert(Directory.GetFiles(dir, "*.tmp").Length == 0, "failed save cleans staged files");
            changed.SaveTo(path);
            changed.SetHand("c", "C", Hand.Left).SaveTo(path);
            Assert(MouseConfig.LoadFrom(bak).Devices.Count == 1, "repeated save rotates previous version");
            Assert(MouseConfig.LoadFrom(path).Devices.Count == 2, "repeated save keeps latest version");
            saved = File.ReadAllText(bak);
            File.WriteAllText(path, "{bad");
            bool rejected = false;
            try { empty.SaveTo(path); }
            catch (System.Runtime.Serialization.SerializationException) { rejected = true; }
            Assert(rejected && File.ReadAllText(bak) == saved, "invalid primary never rolls over good backup");
            File.Delete(path);
            File.WriteAllText(bak, "null");
            MouseConfig.LoadFrom(path, null, out err, out recovered);
            Assert(!recovered && err != null && !File.Exists(path), "invalid backup never restored");
        }
        finally
        {
            foreach (var file in Directory.GetFiles(dir)) File.Delete(file);
            Directory.Delete(dir);
        }
    }

    private static void TestLegacyMigrationAndCorruptJson()
    {
        string tmp = Path.Combine(Path.GetTempPath(), "dm_leg_" + Guid.NewGuid().ToString("N") + ".json");
        try
        {
            File.WriteAllText(tmp, @"{""left"":""\\\\?\\HID#L"",""right"":""\\\\?\\HID#R""}");
            var loaded = MouseConfig.LoadFrom(tmp, p => p.EndsWith("L") ? "Left M" : "Right M");
            Assert(loaded.Devices.Count == 2, "migrated 2 devices");
            Assert(loaded.FindHand(@"\\?\HID#L") == Hand.Left, "migrated left");
            Assert(loaded.FindHand(@"\\?\HID#R") == Hand.Right, "migrated right");

            File.WriteAllText(tmp, "{bad json");
            string err;
            bool recovered;
            var corrupt = MouseConfig.LoadFrom(tmp, null, out err, out recovered);
            Assert(corrupt.Devices.Count == 0 && !recovered && !String.IsNullOrEmpty(err), "corrupt returns empty + error");
            Assert(!File.Exists(tmp), "corrupt file quarantined");
            string[] quarantined = Directory.GetFiles(Path.GetDirectoryName(tmp), Path.GetFileName(tmp) + ".corrupt-*.bak");
            Assert(quarantined.Length == 1 && File.ReadAllText(quarantined[0]) == "{bad json", "corrupt backup preserves raw content");
            foreach (string q in quarantined) File.Delete(q);

            // Rolling .bak + automatic recovery
            var v1 = new MouseConfig().SetHand(@"\\?\HID#1", "Mouse 1", Hand.Left);
            var v2 = v1.SetHand(@"\\?\HID#2", "Mouse 2", Hand.Right);
            v1.SaveTo(tmp);
            v2.SaveTo(tmp);
            Assert(File.Exists(tmp + ".bak"), "rolling backup created on overwrite");
            File.WriteAllText(tmp, "{broken");
            var restored = MouseConfig.LoadFrom(tmp, null, out err, out recovered);
            Assert(recovered && !String.IsNullOrEmpty(err), "reports recovery from backup");
            Assert(restored.FindHand(@"\\?\HID#1") == Hand.Left && restored.Devices.Count == 1, "restored previous valid config from .bak");
            Assert(File.Exists(tmp) && MouseConfig.LoadFrom(tmp).FindHand(@"\\?\HID#1") == Hand.Left, "restored file written back to config path");
            Assert(File.Exists(tmp + ".bak"), "backup preserved after recovery");
            foreach (string q in Directory.GetFiles(Path.GetDirectoryName(tmp), Path.GetFileName(tmp) + ".corrupt-*.bak")) File.Delete(q);

            // Corrupt primary AND corrupt backup falls back to defaults without throwing
            File.WriteAllText(tmp, "");
            File.WriteAllText(tmp + ".bak", "not json");
            var fallback = MouseConfig.LoadFrom(tmp, null, out err, out recovered);
            Assert(fallback.Devices.Count == 0 && !recovered && !String.IsNullOrEmpty(err), "corrupt primary and backup falls back to defaults");
        }
        finally
        {
            if (File.Exists(tmp)) File.Delete(tmp);
            if (File.Exists(tmp + ".bak")) File.Delete(tmp + ".bak");
            foreach (string q in Directory.GetFiles(Path.GetDirectoryName(tmp), Path.GetFileName(tmp) + ".corrupt-*.bak")) File.Delete(q);
        }
    }

    private static void TestPause()
    {
        bool down = true;
        var activity = new MouseActivity(() => down);
        Assert(!activity.CanChangeManually(), "block manual changes during a drag");
        down = false;
        Assert(activity.CanChangeManually(), "allow changes after release");
        down = true;
        activity.Reset(100);
        Assert(!activity.CanChangeManually(), "block resume even after resetting raw state");
        bool swapped = false;
        var cfg = new MouseConfig().SetHand("a", "A", Hand.Left);
        IntPtr a = (IntPtr)1, b = (IntPtr)2;
        bool? saved = false;
        var engine = new MouseSwitchEngine(true, () => swapped, v => swapped = v, () => saved);
        engine.ApplyDevice(a, "a", cfg);
        engine.SetPaused(true);
        Assert(engine.Paused && !swapped, "pause uses saved preference instead of startup or device");
        Assert(!engine.ApplyDevice(b, "b", cfg) && engine.ActiveDevice == a, "pause blocks takeover");
        Assert(!engine.RefreshActive("a", cfg) && !swapped, "pause blocks refresh");
        engine.SetPaused(false);
        Assert(swapped, "resume device mapping");
        engine.ApplyDevice(b, "b", cfg);
        saved = true;
        engine.SetPaused(true);
        Assert(swapped && engine.Paused, "pause uses latest left-handed preference");
        saved = swapped = false;
        engine.RestoreOnExit();
        Assert(!swapped, "respect Windows changes while paused");
        engine.SetPaused(false);
        Assert(!engine.Paused && !swapped, "resume restores device mapping");
        engine.ApplyDevice(a, "a", cfg);
        engine.ForgetDevice(a);
        engine.RestoreOnExit();
        Assert(!swapped, "exit reads current preference even after unplug");
        saved = null;
        engine.SetPaused(true);
        Assert(swapped, "unreadable preference falls back to startup");
        engine.SetPaused(false);
        Assert(!engine.Paused && swapped, "resume keeps current state when no active device");
        var act = new MouseActivity(() => false);
        act.ShouldActivate(b, new Native.RawMouse { X = 5 }, 1, a, true);
        act.Reset(2);
        Assert(!act.ShouldActivate(b, new Native.RawMouse { X = 1 }, 3, a, true), "discard old motion");
        using (var icon = TrayIconFactory.CreateBadgeIcon(Hand.Left, 16, 16, true))
        using (var bitmap = icon.ToBitmap())
        {
            Color pixel = bitmap.GetPixel(8, 8);
            Assert(pixel.A > 0 && pixel.R == pixel.G && pixel.G == pixel.B, "gray pause arrow");
        }
    }

    private static void TestAutomaticTakeover()
    {
        var a = new IntPtr(11);
        var b = new IntPtr(22);
        var motion = new Native.RawMouse { X = 6 };
        var wheel = new Native.RawMouse { ButtonFlags = 0x400 };
        var tilt = new Native.RawMouse { ButtonFlags = 0x800 };
        var down = new Native.RawMouse { ButtonFlags = 1 };
        var up = new Native.RawMouse { ButtonFlags = 2 };
        int[] idle = { 0, 100, 101, 300, 301, 500, 501 };
        int[] thresholds = { 6, 6, 3, 3, 2, 2, 1 };
        for (int i = 0; i < idle.Length; i++)
        {
            var test = new MouseActivity(() => false);
            test.ShouldActivate(a, motion, 1000, a, true);
            int t = 1000 + idle[i];
            Assert(!test.ShouldActivate(b, new Native.RawMouse { X = thresholds[i] - 1 }, t, a, true),
                   "below adaptive threshold at " + idle[i]);
            Assert(test.ShouldActivate(b, new Native.RawMouse { X = 1 }, t, a, true),
                   "adaptive threshold at " + idle[i]);
        }

        bool pressed = false, swapped = false;
        var act = new MouseActivity(() => pressed);
        var cfg = new MouseConfig().SetHand("a", "A", Hand.Left).SetHand("b", "B", Hand.Right);
        var engine = new MouseSwitchEngine(false, () => swapped, v => swapped = v);
        long now = 0;
        Action<IntPtr, Native.RawMouse> send = (d, packet) => {
            if (act.ShouldActivate(d, packet, now++, engine.ActiveDevice, true))
                engine.ApplyDevice(d, d == a ? "a" : "b", cfg);
        };
        send(a, motion);
        Assert(swapped && engine.ActiveDevice == a, "left mouse active");
        pressed = true;
        send(b, down);
        send(b, motion);
        send(b, wheel);
        Assert(swapped && engine.ActiveDevice == a, "no switch during press or drag");
        pressed = false;
        send(b, up);
        Assert(!swapped && engine.ActiveDevice == b, "stationary click takes over on release");
        send(a, tilt);
        Assert(swapped && engine.ActiveDevice == a, "horizontal wheel");
        send(b, wheel);
        Assert(!swapped && engine.ActiveDevice == b, "vertical wheel");

        pressed = true;
        send(a, down);
        send(a, new Native.RawMouse { ButtonFlags = 4 });
        send(a, up);
        Assert(!swapped, "wait for every button of the gesture");
        pressed = false;
        send(a, new Native.RawMouse { ButtonFlags = 8 });
        Assert(swapped, "last release completes single-device gesture");

        foreach (bool releaseOwnerFirst in new[] {true, false})
        {
            pressed = true;
            send(b, down);
            send(a, down);
            send(releaseOwnerFirst ? b : a, up);
            pressed = false;
            send(releaseOwnerFirst ? a : b, up);
            Assert(swapped && engine.ActiveDevice == a, "mixed presses cancel both release orders");
        }

        pressed = true;
        send(b, down);
        act.Forget(b);
        pressed = false;
        send(b, up);
        Assert(swapped, "disconnect cancels pending release");
        pressed = true;
        send(b, down);
        pressed = false;
        send(a, motion);
        send(b, up);
        Assert(swapped, "stale gesture cannot switch on late up");
        pressed = true;
        send(b, tilt);
        send(b, motion);
        Assert(swapped, "physical drag without raw down prevents takeover");
        pressed = false;
        send(b, down);
        send(b, up);
        Assert(!swapped, "click without motion switches after up");
        send(a, up);
        Assert(!swapped, "unmatched button up ignored");

        var fresh = new MouseActivity(() => false);
        Assert(!fresh.ShouldActivate(a, new Native.RawMouse { X = 2 }, 900, b, false), "new device needs three counts");
        Assert(fresh.ShouldActivate(a, new Native.RawMouse { X = 1 }, 901, b, false), "first detection at three");
        Assert(!fresh.ShouldActivate(b, new Native.RawMouse { X = 1 }, 902, a, true), "no jitter takeover immediately after switch");
    }

    private static void TestInterleavedMotion()
    {
        var a = new IntPtr(1);
        var b = new IntPtr(2);
        var act = new MouseActivity(() => true);
        var two = new Native.RawMouse { X = 2 };
        var one = new Native.RawMouse { Y = 1 };
        int hits = 0;
        for (int i = 0; i < 30; i++)
        {
            if (act.Observe(b, two, 2 * i, 3)) hits++;
            act.Observe(a, one, 2 * i + 1, 6);
        }
        Assert(hits == 15, "B reaches 3 every two samples despite A jitter, hits=" + hits);

        act = new MouseActivity(() => true);
        Assert(!act.Observe(a, two, 0, 3) && !act.Observe(b, two, 1, 3), "never pool different mice");
        Assert(act.Observe(b, one, 2, 3) && act.Observe(a, one, 120, 3), "one trigger preserves other mouse at 120 ms");
        act.Observe(a, two, 200, 3);
        act.Observe(b, two, 310, 3);
        Assert(!act.Observe(a, one, 321, 3), "B cannot extend A timeout");
        act.Forget(a);
        Assert(!act.Observe(a, two, 322, 3), "reused handle starts empty");
        Assert(act.Observe(b, one, 323, 3), "disconnect preserves other device");
        act.Observe(b, two, 324, 3);
        act.Observe(a, new Native.RawMouse { ButtonFlags = 1 }, 325);
        Assert(!act.Observe(b, two, 326, 3), "drag blocks other mouse");
        act.Observe(a, new Native.RawMouse { ButtonFlags = 2 }, 327);
        Assert(!act.Observe(a, one, 328, 3) && !act.Observe(b, one, 329, 3), "drag clears all partial motion");
    }

    private static void TestActivityDebounceAndGap()
    {
        var act = new MouseActivity(() => false);
        var d1 = new IntPtr(1);
        Assert(!act.Observe(d1, new Native.RawMouse { X = 3, Y = 2 }, 10), "below threshold");
        Assert(act.Observe(d1, new Native.RawMouse { X = 2, Y = 0 }, 60), "accumulates within 120ms");
        Assert(!act.Observe(d1, new Native.RawMouse { X = 3, Y = 0 }, 200), "gap resets");
        Assert(!act.Observe(d1, new Native.RawMouse { X = 2, Y = 0 }, 250), "still 5 < 6");
        Assert(act.Observe(d1, new Native.RawMouse { X = 1, Y = 0 }, 300), "reaches 6");
        Assert(!act.Observe(d1, new Native.RawMouse { Flags = 1, X = 100, Y = 100 }, 350), "absolute ignored");
        var familiar = new MouseActivity(() => false);
        Assert(!familiar.Observe(d1, new Native.RawMouse { X = 1 }, 0, 3), "ignore single-count jitter");
        Assert(familiar.Observe(d1, new Native.RawMouse { X = 2 }, 5, 3), "familiar mouse switches before six counts");
        Assert(!familiar.Observe(d1, new Native.RawMouse { X = 4, ButtonFlags = 1 }, 10, 3),
            "motion accompanying a click does not change the mapping mid-click");
    }

    private static void TestHeldDragBlockAndUacRecovery()
    {
        bool physicalDown = true;
        var act = new MouseActivity(() => physicalDown);
        var d1 = new IntPtr(1);
        var d2 = new IntPtr(2);
        Assert(!act.Observe(d1, new Native.RawMouse { ButtonFlags = 0x0001 }, 10), "button down holds");
        Assert(!act.Observe(d2, new Native.RawMouse { X = 20, Y = 0 }, 20), "blocked while held");
        physicalDown = false;
        Assert(act.Observe(d2, new Native.RawMouse { X = 20, Y = 0 }, 30), "self-heals stale held");
    }

    private static void TestUnrecordedDeviceSwitchesBackToRight()
    {
        var cfg = new MouseConfig().SetHand(@"\\?\L", "Left Mouse", Hand.Left);
        bool swapped = false;
        var engine = new MouseSwitchEngine(false, () => swapped, v => swapped = v);
        engine.ApplyDevice(new IntPtr(1), @"\\?\L", cfg);
        Assert(swapped == true, "recorded left swaps to true");
        engine.ApplyDevice(new IntPtr(2), @"\\?\UNRECORDED", cfg);
        Assert(swapped == false, "unrecorded reverts to right");
        engine.RestoreOnExit();
        Assert(swapped == false, "restores original");

        engine.ApplyDevice(new IntPtr(1), @"\\?\L", cfg);
        Assert(swapped == true, "left active again");
        var pad = Native.MouseSource(IntPtr.Zero);
        var external = new IntPtr(1);
        Assert(pad != IntPtr.Zero && Native.MouseSource(external) == external, "distinct pad token");
        var padPath = Native.DevicePath(pad);
        var padName = DeviceNameResolver.ResolveBaseName(padPath);
        Assert(padName == "内置触控板", "touchpad label");
        var movement = new MouseActivity(() => false);
        Assert(movement.ShouldActivate(pad, new Native.RawMouse { ButtonFlags = 0x400 }, 0, external, false), "touchpad scroll can take over");
        Assert(movement.Observe(pad, new Native.RawMouse { X = 8 }, 10), "relative touchpad motion");
        engine.ApplyDevice(pad, padPath, cfg);
        Assert(!swapped, "pad defaults to right");
        var withPad = cfg.SetHand(padPath, padName, Hand.Left);
        engine.RefreshActive(padPath, withPad);
        Assert(swapped, "pad can change mapping while active");
        withPad = withPad.SetHand(padPath, padName, Hand.Right);
        engine.ApplyDevice(external, @"\\?\L", withPad);
        Assert(swapped, "external keeps left");
        engine.ApplyDevice(Native.MouseSource(IntPtr.Zero), padPath, withPad);
        Assert(!swapped, "pad restores right");
        engine.ApplyDevice(external, @"\\?\L", withPad);
        Assert(swapped, "switch back to external");
        var cfgAfterForget = cfg.Forget(@"\\?\L");
        engine.RefreshActive(@"\\?\L", cfgAfterForget);
        Assert(swapped == false, "refresh after forget reverts to right");
        engine.ForgetDevice(new IntPtr(1));
    }

    private static void TestDeviceNameFormattingAndDisambiguation()
    {
        Assert(DeviceNameResolver.CleanDeviceDesc("@input.inf,%hid.mouse%;HID-compliant mouse") == "HID-compliant mouse", "strip inf prefix");
        Assert(DeviceNameResolver.ExtractVidPid(@"\\?\HID#VID_046D&PID_C548&MI_00#7&1234&0&0000#{378de44c}") == "VID_046D&PID_C548", "vid pid");

        string p1 = @"\\?\HID#VID_046D&PID_C548#7&1111&0&0000#{abc}";
        string p2 = @"\\?\HID#VID_046D&PID_C548#7&2222&0&0000#{abc}";
        string single = DeviceNameResolver.FormatDisplayName("Logitech G304", p1, new[] { p1 });
        Assert(single == "Logitech G304", "unique name has no suffix");
        string d1 = DeviceNameResolver.FormatDisplayName("Logitech G304", p1, new[] { p1, p2 });
        string d2 = DeviceNameResolver.FormatDisplayName("Logitech G304", p2, new[] { p1, p2 });
        Assert(d1.StartsWith("Logitech G304 · #") && d2.StartsWith("Logitech G304 · #") && d1 != d2, "identical models disambiguated");
    }

    private static void TestTrayIconsAndSettingsWindow()
    {
        using (var leftIcon = TrayIconFactory.CreateBadgeIcon(Hand.Left))
        using (var rightIcon = TrayIconFactory.CreateBadgeIcon(Hand.Right))
        {
            Assert(leftIcon != null && rightIcon != null && leftIcon.Width > 0 && rightIcon.Width > 0, "icons created");
            using (var li = TrayIconFactory.CreateBadgeIcon(Hand.Left, 16, 16))
            using (var ri = TrayIconFactory.CreateBadgeIcon(Hand.Right, 16, 16))
            using (var l = li.ToBitmap())
            using (var r = ri.ToBitmap())
            {
                Assert(l.GetPixel(0, 0).A == 0 && r.GetPixel(0, 0).A == 0, "transparent corners");
                Assert(l.GetPixel(6, 3).A > 120 && r.GetPixel(6, 3).A < 100, "left arrow head");
                Assert(r.GetPixel(9, 3).A > 120 && l.GetPixel(9, 3).A < 100, "right arrow head");
                Assert(l.GetPixel(12, 8).R > 200 && r.GetPixel(3, 8).B > 200, "solid colored shafts");
            }
        }

        string pickedPath = null;
        Hand? pickedHand = null;
        var cfg = new MouseConfig().SetHand(@"\\?\HID#1", "Logitech G304", Hand.Left);
        var tracker = new MouseSlotTracker();

        using (var win = new SettingsWindow((path, name, hand) => { pickedPath = path; pickedHand = hand; }, () => { }))
        {
            win.UpdateState(tracker, cfg, true);
            Assert(win.GetSlotDeviceText(0) == "等待识别", "empty slot 1 shows 等待识别");
            Assert(win.GetSlotDeviceText(1) == "等待识别", "empty slot 2 shows 等待识别");
            Assert(win.ActiveSlotIndex == -1, "no active slot initially");
            Assert(!win.IsSlotEditable(0) && !win.IsSlotEditable(1), "empty slots not editable");
            Assert(!win.TriggerKeyForTest(Keys.L) && pickedPath == null, "L key ignored when no active slot");

            tracker.OnMove(@"\\?\HID#1", "Logitech G304");
            win.UpdateState(tracker, cfg, true);
            Assert(win.GetSlotDeviceText(0) == "Logitech G304", "slot 1 shows first moved mouse");
            Assert(win.GetSlotDeviceText(1) == "等待识别", "slot 2 still shows 等待识别");
            Assert(win.ActiveSlotIndex == 0, "slot 1 active");
            Assert(win.IsSlotEditable(0) && !win.IsSlotEditable(1), "only active slot 1 editable");

            tracker.OnMove(@"\\?\HID#2", "DELL MS116");
            win.UpdateState(tracker, cfg, true);
            Assert(win.GetSlotDeviceText(0) == "Logitech G304", "slot 1 stays sticky");
            Assert(win.GetSlotDeviceText(1) == "DELL MS116", "slot 2 shows second moved mouse");
            Assert(win.ActiveSlotIndex == 1, "slot 2 active");
            Assert(!win.IsSlotEditable(0) && win.IsSlotEditable(1), "only active slot 2 editable");

            // Inactive slot 1 cannot be clicked; active slot 2 can
            win.TriggerSlotHandForTest(0, Hand.Right);
            Assert(pickedPath == null, "inactive slot 1 ignores clicks");
            win.TriggerSlotHandForTest(1, Hand.Left);
            Assert(pickedPath == @"\\?\HID#2" && pickedHand == Hand.Left, "active slot 2 callback fires");

            // L / R keys apply to active slot 2; modifier combos like Ctrl+L are ignored
            pickedPath = null; pickedHand = null;
            Assert(!win.TriggerKeyForTest(Keys.L | Keys.Control) && pickedPath == null, "Ctrl+L ignored");
            Assert(win.TriggerKeyForTest(Keys.R) && pickedPath == @"\\?\HID#2" && pickedHand == Hand.Right, "R key sets active slot 2 to right");
            Assert(win.TriggerKeyForTest(Keys.L | Keys.Shift) && pickedPath == @"\\?\HID#2" && pickedHand == Hand.Left, "Shift+L sets active slot 2 to left");

            // Moving slot 1 mouse again keeps slot 1 and slot 2 positions stable
            tracker.OnMove(@"\\?\HID#1", "Logitech G304");
            win.UpdateState(tracker, cfg, true);
            Assert(win.GetSlotDeviceText(0) == "Logitech G304", "slot 1 stays in place when re-activated");
            Assert(win.GetSlotDeviceText(1) == "DELL MS116", "slot 2 stays in place");
            Assert(win.ActiveSlotIndex == 0, "slot 1 active again");
            Assert(win.IsSlotEditable(0) && !win.IsSlotEditable(1), "slot 1 editable again, slot 2 disabled");
            Assert(win.GetSlotBackColor(0) != win.GetSlotBackColor(1), "active slot uses colored highlight vs inactive gray");

            pickedPath = null;
            win.UpdateState(tracker, cfg, true, null, true);
            Assert(!win.IsSlotEditable(0) && !win.IsSlotEditable(1), "pause disables both cards");
            win.TriggerSlotHandForTest(0, Hand.Right);
            win.TriggerKeyForTest(Keys.L);
            Assert(pickedPath == null, "pause blocks both clicks and shortcuts");
            win.UpdateState(tracker, cfg, true);
            win.TriggerSlotHandForTest(1, Hand.Right);
            Assert(pickedPath == null, "inactive slot 2 ignores clicks");
            win.TriggerSlotHandForTest(0, Hand.Right);
            Assert(pickedPath == @"\\?\HID#1" && pickedHand == Hand.Right, "active slot 1 callback fires");
            Assert(win.TriggerKeyForTest(Keys.L) && pickedPath == @"\\?\HID#1" && pickedHand == Hand.Left, "L key targets newly active slot 1");
        }
    }

    private static void TestSlotTrackerAndDisambiguation()
    {
        string p1 = @"\\?\HID#VID_046D&PID_C548#7&1111&0&0000#{abc}";
        string p2 = @"\\?\HID#VID_046D&PID_C548#7&2222&0&0000#{abc}";
        string p3 = @"\\?\HID#VID_1234&PID_5678#7&3333&0&0000#{abc}";
        var cfg = new MouseConfig().SetHand(p1, "Logitech G304", Hand.Left);
        var allPaths = new[] { p1, p2 };
        Func<string, string, string> formatter = (path, bn) => DeviceNameResolver.FormatDisplayName(bn, path, allPaths);

        var tracker = new MouseSlotTracker();
        tracker.OnMove(p1, "Logitech G304");
        tracker.OnMove(p2, "Logitech G304");
        tracker.OnMove(p1, "Logitech G304");
        // Now p1 is most recent (slot 0), p2 is LRU (slot 1); p3 should replace slot 1
        tracker.OnMove(p3, "Third Mouse");
        Assert(tracker.GetSlot(0).Path == p1 && tracker.GetSlot(1).Path == p3 && tracker.ActiveIndex == 0 + 1, "3rd mouse replaces LRU slot");

        tracker.OnDisconnect(p1);
        Assert(tracker.GetSlot(0).IsEmpty && tracker.GetSlot(1).Path == p3, "disconnect clears only that slot without shifting");

        string exeCommand = "\"" + Application.ExecutablePath + "\"";
        Assert(!DualMouseContext.MatchesStartupCommand(null), "fresh install defaults off");
        Assert(!DualMouseContext.MatchesStartupCommand("other"), "ignore unrelated command");
        Assert(DualMouseContext.MatchesStartupCommand(exeCommand), "recognize legacy startup");
        Assert(DualMouseContext.MatchesStartupCommand(exeCommand + " --tray"), "recognize explicit opt-in");
        using (var popup = DualMouseContext.CreateTrayMenu())
        {
            var header = popup.Items.Add("Mouse");
            popup.Items.Add("Settings");
            popup.Show(0, 0);
            int shortWidth = popup.Width;
            using (var g = popup.CreateGraphics())
                Assert(shortWidth == DualMouseContext.TrayWidth(g.DpiX), "220 logical px menu");
            popup.Close();
            header.Text = DualMouseContext.TrayCaption(popup, "Xiaomi " + new string('W', 100));
            popup.Show(0, 0);
            Assert(header.Text.EndsWith("…"), "long menu caption abbreviated");
            Assert(shortWidth == popup.MinimumSize.Width && popup.Width == shortWidth, "stable tray width");
            Assert(popup.Height >= header.Height * 2, "menu height fits items");
            popup.Close();
        }
        var tracker2 = new MouseSlotTracker();
        tracker2.OnMove(p1, "Logitech G304");
        tracker2.OnMove(p2, "Logitech G304");
        using (var win = new SettingsWindow((path, name, hand) => { }, () => { }))
        {
            Assert(win.AutoScaleDimensions == new SizeF(96f, 96f), "dpi AutoScaleDimensions set to 96");
            Assert(win.ModeButtonsAutoSize, "mode buttons use AutoSize");

            win.UpdateState(tracker2, cfg, false, formatter);
            Assert(win.GetSlotDeviceText(0) == formatter(p1, "Logitech G304"), "slot 1 shows disambiguated name");
            Assert(win.GetSlotDeviceText(1) == formatter(p2, "Logitech G304"), "slot 2 shows disambiguated name");
            Assert(win.GetSlotTitle(0) == "鼠标: Logitech G304 #1" && win.GetSlotTitle(1).EndsWith("#2"), "short device numbers");
            win.UpdateState(tracker2, cfg, false, (path, name) => "Xiaomi Wireless Mouse");
            Assert(win.GetSlotTitle(0) == "鼠标: Xiaomi #1", "Xiaomi title");
            win.UpdateState(tracker2, cfg, false, (path, name) => path == p1 ? "Xiaomi Wireless Mouse" : "Xiaomi USB Receiver");
            Assert(win.GetSlotTitle(1) == "鼠标: Xiaomi #2", "different names compact to same title");
            win.UpdateState(tracker2, cfg, false, (path, name) => path == p1 ? "Xiaomi Wireless Mouse" : "Logitech G304 Wireless");
            Assert(win.GetSlotTitle(0) == "鼠标: Xiaomi" && win.GetSlotTitle(1) == "鼠标: Logitech G304", "unique names drop numbers");
            Assert(DeviceNameResolver.ShortDeviceName("Logitech USB Receiver") == "Logitech", "receiver");
            Assert(DeviceNameResolver.ShortDeviceName("HID-compliant mouse") == "HID 鼠标", "generic HID");
            Assert(DeviceNameResolver.ShortDeviceName("Precision Touchpad") == "内置触控板", "touchpad");
            win.UpdateState(tracker2, cfg, false, (path, name) => path == p1 ? "Xiaomi Wireless Keyboard and Mouse Combo 2" : "Rapoo 2.4G Wireless Device");
            Assert(win.GetSlotTitle(0) == "鼠标: Xiaomi", "Xiaomi combo title");
            Assert(win.GetSlotTitle(1) == "鼠标: Rapoo", "Rapoo title");
            Assert(DeviceNameResolver.ShortDeviceName("2.4G Receiver") == "无线接收器", "generic receiver");
            Assert(DeviceNameResolver.ShortDeviceName("鼠标 (VID_046D&PID_C548)") == "046D:C548", "vid pid compact");
            Assert(DeviceNameResolver.ShortDeviceName("Logitech MX Master 3S Wireless") == "MX Master 3S", "MX Master 3S");
            Assert(DeviceNameResolver.ShortDeviceName("Razer DeathAdder V3 Pro Wireless") == "DeathAdder V3 Pro", "DeathAdder V3 Pro");
            Assert(DeviceNameResolver.ShortDeviceName("Logitech G304 Lightspeed Wireless Gaming Mouse") == "Logitech G304", "G304 compact");
            Assert(DeviceNameResolver.ShortDeviceName("微软精准式触控板") == "内置触控板", "Chinese touchpad");
            using (var shortBtn = new HandModeButton(Hand.Left, "L"))
            using (var longBtn = new HandModeButton(Hand.Left, "Very Long Mode Caption (L)"))
            {
                Assert(longBtn.PreferredSize.Width > shortBtn.PreferredSize.Width, "preferred size tracks text");
                shortBtn.Checked = true;
                Assert((shortBtn.AccessibilityObject.State & AccessibleStates.Checked) != 0, "accessible checked state");
                shortBtn.Checked = false;
                Assert((shortBtn.AccessibilityObject.State & AccessibleStates.Checked) == 0, "accessible unchecked state");
            }
            win.Show();
            Application.DoEvents();
            foreach (Control container in win.Controls)
            {
                if (container.Dock == DockStyle.Fill)
                    Assert(container.Controls.Count == 3, "hint label and two cards");
                foreach (Control child in container.Controls)
                {
                    Assert(container.ClientRectangle.Contains(child.Bounds), "card or footer fits: " + child.Text);
                    if (child is LinkLabel)
                    {
                        var done = (Control)win.CancelButton;
                        Assert(child.Right == done.Right && child.Top >= done.Bottom, "website aligned below Done");
                        Assert(child.Font.Size < win.Font.Size, "smaller website font");
                    }
                    if (child is GroupBox)
                        Assert(child.Font.Bold && !child.Controls[0].Font.Bold, "bold title only");
                    if (child is GroupBox)
                        foreach (Control item in child.Controls[0].Controls)
                            {
                                Assert(item.Parent.ClientRectangle.Contains(item.Bounds), "card content fits: " + item.Text);
                                if (item is HandModeButton && item == item.Parent.Controls[1])
                                    using (var g = item.CreateGraphics())
                                        Assert(item.Parent.Controls[2].Left - item.Right == (int)Math.Round(12 * g.DpiX / 96), "12 px button gap");
                                if (item is HandModeButton)
                                    using (var g = item.CreateGraphics())
                                        Assert(item.Width >= (int)Math.Round(110 * g.DpiX / 96), "110 px min button");
                            }
                }
            }
            var width = win.ClientSize.Width;
            using (var g = win.CreateGraphics())
                Assert(width >= (int)Math.Round(280 * g.DpiX / 96), "280 logical pixel min settings width");
            foreach (Control panel in win.Controls)
            {
                var layout = panel as TableLayoutPanel;
                if (layout == null) continue;
                Assert(!layout.HorizontalScroll.Visible, "settings fits horizontally");
                foreach (Control item in layout.Controls)
                    if (item is CheckBox) Assert(item.Text == "开机启动", "startup caption");
            }
            var longName = "Xiaomi " + new string('W', 100);
            win.UpdateState(tracker2, cfg, false, (path, name) => longName);
            win.PerformLayout();
            Assert(win.ClientSize.Width == width, "long name preserves window width");
            Assert(win.GetSlotDeviceText(0) == longName, "full name retained for hover");
            Assert(win.GetSlotTitle(0).EndsWith(" #1") && win.GetSlotTitle(1).EndsWith(" #2"), "long duplicate preserves #1/#2 suffix");
            foreach (Control container in win.Controls)
                foreach (Control child in container.Controls)
                    if (child is GroupBox)
                    {
                        int tw = TextRenderer.MeasureText(child.Text, child.Font, Size.Empty, TextFormatFlags.SingleLine).Width;
                        Assert(tw <= child.Width - 16, "title fits GroupBox: " + child.Text + " (" + tw + "/" + child.Width + ")");
                    }
            var wideW = new string('W', 30);
            win.UpdateState(tracker2, cfg, false, (path, name) => wideW);
            win.PerformLayout();
            Assert(win.GetSlotTitle(0).EndsWith(" #1") && win.GetSlotTitle(0).Contains("…"), "wide title elided preserving #1");
            foreach (Control container in win.Controls)
                foreach (Control child in container.Controls)
                    if (child is GroupBox)
                    {
                        int tw = TextRenderer.MeasureText(child.Text, child.Font, Size.Empty, TextFormatFlags.SingleLine).Width;
                        Assert(tw <= child.Width - 16, "wide title fits GroupBox: " + child.Text + " (" + tw + "/" + child.Width + ")");
                    }
        }
    }

    private static void TestOpenSourceHardeningFixes()
    {
        Assert(!MouseWindow.IsDeviceRemoval(0x00FE, (IntPtr)1), "GIDC_ARRIVAL does not trigger removal");
        Assert(MouseWindow.IsDeviceRemoval(0x00FE, (IntPtr)2), "GIDC_REMOVAL triggers removal");
        Assert(!MouseWindow.IsDeviceRemoval(0x00FF, (IntPtr)2), "non-device-change message ignored");

        Lang.Load("en-US");
        Assert(Lang.Device("内置触控板") == "Touchpad", "exact touchpad token translated");
        Assert(Lang.Device("HID 鼠标 · #1A2B") == "HID mouse · #1A2B", "disambiguated HID token translated");
        Assert(Lang.Device("鼠标 (VID_046D&PID_C548)") == "Mouse (VID_046D&PID_C548)", "VID/PID fallback prefix translated");
        Assert(Lang.Device("左手鼠标") == "Left-handed", "legacy left fallback translated");
        Assert(Lang.Device("右手鼠标") == "Right-handed", "legacy right fallback translated");
        Assert(Lang.Device("游戏鼠标") == "游戏鼠标", "hardware name containing 鼠标 is preserved");

        string emojiTip = new string('A', 61) + "🖱️" + "tail";
        string truncated = DualMouseContext.TruncateTrayText(emojiTip, 63);
        Assert(truncated.Length <= 63 && truncated.EndsWith("…"), "tray tooltip fits within 63 UTF-16 code units");
        Assert(!Char.IsHighSurrogate(truncated[truncated.Length - 2]), "tray tooltip does not split surrogate pair");
        Assert(DualMouseContext.TruncateTrayText("short", 63) == "short", "short tray tooltip unchanged");
    }
}
