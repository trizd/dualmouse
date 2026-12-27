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

internal static class TrayIconFactory
{
    public static Icon CreateBadgeIcon(Hand hand, bool paused = false)
    {
        Size size = SystemInformation.SmallIconSize;
        return CreateBadgeIcon(hand, Math.Max(16, size.Width), Math.Max(16, size.Height), paused);
    }

    internal static Icon CreateBadgeIcon(Hand hand, int w, int h, bool paused = false)
    {
        using (var bmp = new Bitmap(w, h))
        using (var g = Graphics.FromImage(bmp))
        {
            g.Clear(Color.Transparent);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.Half;
            bool left = hand == Hand.Left;
            var points = new PointF[] {
                new PointF(1, 8), new PointF(8, 1), new PointF(8, 5.5f),
                new PointF(15, 5.5f), new PointF(15, 10.5f),
                new PointF(8, 10.5f), new PointF(8, 15)
            };
            g.ScaleTransform(w / 16f, h / 16f);
            if (!left)
            {
                g.TranslateTransform(16, 0);
                g.ScaleTransform(-1, 1);
            }
            Color color = paused ? Color.FromArgb(140, 140, 140) : left ? Color.FromArgb(242, 133, 15) : Color.FromArgb(40, 124, 244);
            using (var brush = new SolidBrush(color))
            using (var edge = new Pen(color, 1f) { LineJoin = LineJoin.Round })
            {
                g.FillPolygon(brush, points);
                g.DrawPolygon(edge, points);
            }

            IntPtr hIcon = bmp.GetHicon();
            try
            {
                using (var temp = Icon.FromHandle(hIcon))
                {
                    return (Icon)temp.Clone();
                }
            }
            finally
            {
                Native.DestroyIcon(hIcon);
            }
        }
    }

}
