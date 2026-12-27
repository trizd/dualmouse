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

internal sealed class MouseSlot
{
    public string Path { get; set; }
    public string BaseName { get; set; }
    public long LastSeenSeq { get; set; }
    public bool IsEmpty { get { return String.IsNullOrEmpty(Path); } }
}
