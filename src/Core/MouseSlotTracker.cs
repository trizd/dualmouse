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

internal sealed class MouseSlotTracker
{
    private readonly MouseSlot[] slots = new[] { new MouseSlot(), new MouseSlot() };
    private long seq;

    public int ActiveIndex { get; private set; }

    public MouseSlotTracker()
    {
        ActiveIndex = -1;
    }

    public MouseSlot GetSlot(int index)
    {
        return slots[index];
    }

    public string ActivePath { get { return ActiveIndex >= 0 ? slots[ActiveIndex].Path : null; } }
    public string ActiveBaseName { get { return ActiveIndex >= 0 ? slots[ActiveIndex].BaseName : null; } }

    public void OnMove(string path, string baseName)
    {
        if (String.IsNullOrEmpty(path)) return;
        for (int i = 0; i < slots.Length; i++)
        {
            if (!slots[i].IsEmpty && String.Equals(slots[i].Path, path, StringComparison.OrdinalIgnoreCase))
            {
                if (!String.IsNullOrEmpty(baseName)) slots[i].BaseName = baseName;
                slots[i].LastSeenSeq = ++seq;
                ActiveIndex = i;
                return;
            }
        }

        int target = -1;
        for (int i = 0; i < slots.Length; i++)
        {
            if (slots[i].IsEmpty)
            {
                target = i;
                break;
            }
        }
        if (target < 0)
        {
            target = slots[0].LastSeenSeq <= slots[1].LastSeenSeq ? 0 : 1;
        }

        slots[target].Path = path;
        slots[target].BaseName = baseName;
        slots[target].LastSeenSeq = ++seq;
        ActiveIndex = target;
    }

    public void OnDisconnect(string path)
    {
        if (String.IsNullOrEmpty(path)) return;
        for (int i = 0; i < slots.Length; i++)
        {
            if (!slots[i].IsEmpty && String.Equals(slots[i].Path, path, StringComparison.OrdinalIgnoreCase))
            {
                slots[i].Path = null;
                slots[i].BaseName = null;
                slots[i].LastSeenSeq = 0;
                if (ActiveIndex == i) ActiveIndex = -1;
            }
        }
    }
}
