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

internal sealed class HandModeButton : Control
{
    private sealed class HandModeAccessibleObject : ControlAccessibleObject
    {
        private readonly HandModeButton owner;

        public HandModeAccessibleObject(HandModeButton owner) : base(owner)
        {
            this.owner = owner;
        }

        public override AccessibleStates State
        {
            get
            {
                AccessibleStates state = base.State;
                if (owner.Checked) state |= AccessibleStates.Checked;
                return state;
            }
        }
    }

    private bool hovered;
    private bool pressed;
    private bool isChecked;
    private float currentDpi = 96f;

    private int ScalePx(int px)
    {
        return (int)Math.Round(px * currentDpi / 96.0);
    }

    public void ApplyDpi(float dpi)
    {
        if (dpi <= 0) return;
        currentDpi = dpi;
        MinimumSize = new Size(ScalePx(104), ScalePx(40));
        Invalidate();
    }

    public Hand HandSide { get; private set; }

    public bool Checked
    {
        get { return isChecked; }
        set
        {
            if (isChecked == value) return;
            isChecked = value;
            Invalidate();
        }
    }

    public HandModeButton(Hand hand, string text)
    {
        HandSide = hand;
        Text = text;
        TabStop = true;
        AccessibleRole = AccessibleRole.RadioButton;
        SetStyle(
            ControlStyles.AllPaintingInWmPaint |
            ControlStyles.UserPaint |
            ControlStyles.OptimizedDoubleBuffer |
            ControlStyles.ResizeRedraw,
            true);
        Cursor = Cursors.Hand;
        Size = new Size(104, 40);
        MinimumSize = new Size(104, 40);
    }

    protected override AccessibleObject CreateAccessibilityInstance()
    {
        return new HandModeAccessibleObject(this);
    }

    public override Size GetPreferredSize(Size proposedSize)
    {
        Size textSize = TextRenderer.MeasureText(Text, Font, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        int w = Math.Max(MinimumSize.Width, textSize.Width + ScalePx(24));
        int h = Math.Max(MinimumSize.Height, textSize.Height + ScalePx(16));
        return new Size(w, h);
    }

    protected override void OnEnabledChanged(EventArgs e)
    {
        base.OnEnabledChanged(e);
        Cursor = Enabled ? Cursors.Hand : Cursors.Default;
        if (!Enabled) { hovered = false; pressed = false; }
        Invalidate();
    }

    protected override void OnMouseEnter(EventArgs e)
    {
        base.OnMouseEnter(e);
        if (Enabled) { hovered = true; Invalidate(); }
    }

    protected override void OnMouseLeave(EventArgs e)
    {
        base.OnMouseLeave(e);
        hovered = false;
        pressed = false;
        Invalidate();
    }

    protected override void OnMouseDown(MouseEventArgs e)
    {
        base.OnMouseDown(e);
        if (Enabled && e.Button == MouseButtons.Left) { pressed = true; Invalidate(); }
    }

    protected override void OnMouseUp(MouseEventArgs e)
    {
        base.OnMouseUp(e);
        if (pressed) { pressed = false; Invalidate(); }
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Enabled && (e.KeyCode == Keys.Space || e.KeyCode == Keys.Enter))
        {
            e.Handled = true;
            OnClick(EventArgs.Empty);
        }
    }

    protected override void OnGotFocus(EventArgs e) { base.OnGotFocus(e); Invalidate(); }
    protected override void OnLostFocus(EventArgs e) { base.OnLostFocus(e); Invalidate(); }

    protected override void OnPaint(PaintEventArgs e)
    {
        bool left = HandSide == Hand.Left;
        Color accent = left ? Color.FromArgb(166, 74, 8) : Color.FromArgb(29, 78, 190);
        Color tint = left ? Color.FromArgb(255, 234, 207) : Color.FromArgb(219, 234, 254);
        Color fill = Checked ? (Enabled ? accent : tint) : Color.White;
        Color ink = Checked ? (Enabled ? Color.White : accent) : Color.FromArgb(30, 41, 59);
        Color border = Checked ? accent : SystemColors.ControlDark;
        if (!Enabled && !Checked) ink = Color.FromArgb(100, 110, 122);
        if (Enabled && hovered && !Checked) fill = tint;
        if (Enabled && pressed) fill = ControlPaint.Dark(fill, 0.1f);
        if (SystemInformation.HighContrast)
        {
            fill = Checked ? SystemColors.Highlight : SystemColors.Window;
            ink = Checked ? SystemColors.HighlightText : SystemColors.WindowText;
            border = Checked ? SystemColors.Highlight : SystemColors.WindowText;
        }
        e.Graphics.Clear(fill);
        ControlPaint.DrawBorder(e.Graphics, ClientRectangle, border, ButtonBorderStyle.Solid);
        TextRenderer.DrawText(e.Graphics, Text, Font, ClientRectangle, ink,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        if (Focused && ShowFocusCues)
        {
            int inset = -ScalePx(4);
            ControlPaint.DrawFocusRectangle(e.Graphics, Rectangle.Inflate(ClientRectangle, inset, inset), ink, fill);
        }
    }
}
