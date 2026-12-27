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

internal sealed class MouseActivity
{
    private readonly Dictionary<IntPtr, int> held = new Dictionary<IntPtr, int>();
    private readonly Func<bool> anyMouseButtonDown;
    private const int DownMask = 0x155;
    private const int UpMask = 0x2AA;
    private const int WheelMask = 0x0400 | 0x0800;
    private IntPtr pressOwner;
    private long lastActiveAt;

    private struct Motion
    {
        public long LastMoveAt;
        public long X;
        public long Y;
    }

    private readonly Dictionary<IntPtr, Motion> pending = new Dictionary<IntPtr, Motion>();

    public MouseActivity() : this(null) { }

    public MouseActivity(Func<bool> anyMouseButtonDown)
    {
        this.anyMouseButtonDown = anyMouseButtonDown ?? Native.AnyMouseButtonDown;
    }

    internal static int FamiliarThreshold(long idleMs)
    {
        if (idleMs <= 100) return 6;
        if (idleMs <= 300) return 3;
        if (idleMs <= 500) return 2;
        return 1;
    }

    public bool ShouldActivate(IntPtr device, Native.RawMouse mouse, long now,
                               IntPtr active, bool familiar)
    {
        int threshold = device == active ? 6 :
            (familiar && active != IntPtr.Zero ? FamiliarThreshold(now - lastActiveAt) : 3);
        if (!Observe(device, mouse, now, threshold)) return false;
        if (device == active)
        {
            lastActiveAt = now;
            return false;
        }
        // A press can already be in progress before our first raw packet arrives.
        if (anyMouseButtonDown()) return false;
        pending.Remove(active);
        lastActiveAt = now;
        return true;
    }

    internal bool Observe(IntPtr device, Native.RawMouse mouse, long now, int threshold = 6)
    {
        int flags = mouse.ButtonFlags;
        int downs = flags & DownMask;
        int ups = (flags & UpMask) >> 1;
        if ((downs | ups) != 0)
        {
            pending.Clear();
            int buttons;
            held.TryGetValue(device, out buttons);
            if (downs != 0)
            {
                if (held.Count == 0) pressOwner = device;
                else if (pressOwner != device) pressOwner = IntPtr.Zero;
            }
            buttons = (buttons | downs) & ~ups;
            if (buttons != 0) held[device] = buttons;
            else held.Remove(device);

            // Only a complete, single-device gesture can request a switch on release.
            if (held.Count != 0) return false;
            bool completed = pressOwner == device && ups != 0;
            pressOwner = IntPtr.Zero;
            return completed;
        }

        if (held.Count != 0)
        {
            if (anyMouseButtonDown()) return false;
            // Lost button-up: discard the old gesture, then process this fresh packet.
            held.Clear();
            pressOwner = IntPtr.Zero;
        }
        if ((flags & WheelMask) != 0)
        {
            pending.Remove(device);
            return true;
        }
        if ((mouse.Flags & 1) != 0 || (mouse.X == 0 && mouse.Y == 0)) return false;
        // Each device has its own 120 ms gap; another mouse cannot reset or extend it.
        Motion motion;
        if (!pending.TryGetValue(device, out motion) || now - motion.LastMoveAt > 120)
            motion = new Motion();
        motion.LastMoveAt = now;
        motion.X += mouse.X;
        motion.Y += mouse.Y;
        if (Math.Abs(motion.X) + Math.Abs(motion.Y) < threshold)
        {
            pending[device] = motion;
            return false;
        }
        pending.Remove(device);
        return true;
    }

    // The physical state also covers a drag started before startup or while paused.
    public bool CanChangeManually()
    {
        return !anyMouseButtonDown();
    }

    public void Reset(long now)
    {
        held.Clear();
        pending.Clear();
        pressOwner = IntPtr.Zero;
        lastActiveAt = now;
    }

    public void Forget(IntPtr device)
    {
        if (pressOwner == device) pressOwner = IntPtr.Zero;
        held.Remove(device);
        pending.Remove(device);
    }
}
