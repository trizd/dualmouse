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
internal sealed class DeviceEntry
{
    [DataMember(Name = "path")] public string Path;
    [DataMember(Name = "name")] public string Name;
    [DataMember(Name = "hand")] public string HandValue;

    public Hand ParsedHand
    {
        get
        {
            return String.Equals(HandValue, "left", StringComparison.OrdinalIgnoreCase)
                ? Hand.Left : Hand.Right;
        }
    }

    public static string FormatHand(Hand hand)
    {
        return hand == Hand.Left ? "left" : "right";
    }
}
