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

internal sealed class SettingsWindow : Form
{
    private sealed class SlotCard
    {
        public readonly GroupBox Box;
        public string DeviceText { get; private set; }
        private readonly ToolTip titleTip = new ToolTip();
        private readonly int slotIndex;
        private float currentDpi = 96f;

        private void SetTitle(string name)
        {
            if (DeviceText == name) return;
            DeviceText = name;
            titleTip.SetToolTip(Box, Lang.Device(name));
            ShortName = name == Lang.T("wait") ? name : Lang.Device(DeviceNameResolver.ShortDeviceName(name));
            ApplyTitle("");
        }

        public string ShortName { get; private set; }
        private string titleSuffix = "";
        public void ApplyTitle(string suffix)
        {
            titleSuffix = suffix ?? "";
            string prefix = Lang.T("mouse") + ": ";
            string shown = ShortName ?? "";
            int margin = ScalePx(20, currentDpi);
            int budget = Box.Width > margin * 2 ? Box.Width - margin : ScalePx(276, currentDpi);
            string candidate = prefix + shown.Replace("&", "&&") + titleSuffix;
            var flags = TextFormatFlags.SingleLine;
            if (TextRenderer.MeasureText(candidate, Box.Font, Size.Empty, flags).Width > budget)
            {
                var info = new System.Globalization.StringInfo(shown);
                for (int n = info.LengthInTextElements - 1; n >= 0; n--)
                {
                    string trimmed = (n == 0 ? "" : info.SubstringByTextElements(0, n).TrimEnd()) + "…";
                    candidate = prefix + trimmed.Replace("&", "&&") + titleSuffix;
                    if (TextRenderer.MeasureText(candidate, Box.Font, Size.Empty, flags).Width <= budget) break;
                }
            }
            Box.Text = candidate;
        }
        public readonly Label StateLabel;

        private bool dotActive;

        private void ShowActiveDot(bool active)
        {
            int inset = StateLabel.Font.Height;
            StateLabel.Padding = Lang.Rtl ? new Padding(0, 0, inset, 0) : new Padding(inset, 0, 0, 0);
            if (dotActive == active) return;
            dotActive = active;
            StateLabel.Invalidate();
        }

        private void PaintActiveDot(object sender, PaintEventArgs e)
        {
            int space = Lang.Rtl ? StateLabel.Padding.Right : StateLabel.Padding.Left;
            if (space == 0) return;
            int size = Math.Max(8, (int)Math.Round(space * 0.60));
            int x = Lang.Rtl ? StateLabel.Width - size - 1 : 1;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            using (var dot = new SolidBrush(dotActive ? Color.FromArgb(0, 128, 56) : Color.FromArgb(100, 110, 122)))
                e.Graphics.FillEllipse(dot, x, (StateLabel.Height - size) / 2, size, size);
        }
        public readonly HandModeButton LeftButton;
        public readonly HandModeButton RightButton;
        public string CurrentPath { get; private set; }
        public string CurrentBaseName { get; private set; }

        public SlotCard(int slotNumber, Action<int, Hand> onSelect)
        {
            int index = slotNumber - 1;
            slotIndex = index;
            Box = new GroupBox
            {
                Text = Lang.T("mouse"),
                Dock = DockStyle.Top,
                AutoSize = true,
                Padding = new Padding(10, 6, 10, 8),
                Margin = new Padding(0, 0, 0, index == 0 ? 18 : 6),
                BackColor = Color.FromArgb(222, 226, 232)
            };
            StateLabel = new Label { AutoSize = true, Text = Lang.T("wait"), ForeColor = Color.FromArgb(75, 85, 99), Margin = new Padding(0, 2, 8, 8), Anchor = AnchorStyles.Left | AnchorStyles.Top };
            LeftButton = new HandModeButton(Hand.Left, Lang.T("left") + " (L)") { Margin = new Padding(4, 2, 0, 2), Enabled = false };
            RightButton = new HandModeButton(Hand.Right, Lang.T("right") + " (R)") { Margin = new Padding(0, 2, 0, 2), Enabled = false };
            LeftButton.AutoSize = RightButton.AutoSize = true;
            LeftButton.AccessibleName = Lang.T("mouse") + " " + slotNumber + " " + Lang.T("lm");
            RightButton.AccessibleName = Lang.T("mouse") + " " + slotNumber + " " + Lang.T("rm");
            LeftButton.Click += (s, e) => onSelect(index, Hand.Left);
            RightButton.Click += (s, e) => onSelect(index, Hand.Right);

            var grid = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 2 };
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            grid.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
            for (int row = 0; row < 2; row++)
                grid.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            if (Lang.Rtl)
            {
                Box.RightToLeft = RightToLeft.Yes;
                StateLabel.RightToLeft = RightToLeft.Yes;
                LeftButton.RightToLeft = RightToLeft.Yes;
                RightButton.RightToLeft = RightToLeft.Yes;
            }
            StateLabel.Paint += PaintActiveDot;
            ShowActiveDot(false);
            grid.Controls.Add(StateLabel, 0, 0);
            grid.SetColumnSpan(StateLabel, 2);
            LeftButton.Anchor = RightButton.Anchor = AnchorStyles.Left | AnchorStyles.Right;
            LeftButton.Margin = new Padding(2, 2, 6, 2);
            RightButton.Margin = new Padding(6, 2, 2, 2);
            grid.Controls.Add(LeftButton, 0, 1);
            grid.Controls.Add(RightButton, 1, 1);
            Box.Controls.Add(grid);
            Box.SizeChanged += (s, e) => { if (ShortName != null) ApplyTitle(titleSuffix); };
            Box.Disposed += (s, e) => titleTip.Dispose();
            SetTitle(Lang.T("wait"));
        }

        public void ApplyDpi(float dpi)
        {
            currentDpi = dpi;
            Box.Padding = ScalePadding(10, 6, 10, 8, dpi);
            Box.Margin = ScalePadding(0, 0, 0, slotIndex == 0 ? 18 : 6, dpi);
            StateLabel.Margin = ScalePadding(0, 2, 8, 8, dpi);
            LeftButton.Margin = ScalePadding(2, 2, 6, 2, dpi);
            RightButton.Margin = ScalePadding(6, 2, 2, 2, dpi);
            LeftButton.ApplyDpi(dpi);
            RightButton.ApplyDpi(dpi);
        }

        public void Update(string path, string baseName, string displayName, Hand effectiveHand, bool hasMouse, bool isActive, bool paused)
        {
            CurrentPath = path;
            CurrentBaseName = baseName;
            ShowActiveDot(!paused && isActive && !String.IsNullOrEmpty(path));
            SetTitle(String.IsNullOrEmpty(path) ? Lang.T("wait") :
                (String.IsNullOrEmpty(displayName) ? "鼠标" : displayName));
            if (String.IsNullOrEmpty(path))
            {
                StateLabel.Text = paused ? Lang.T("paused") : hasMouse ? Lang.T("other") : Lang.T("move");
                StateLabel.ForeColor = Color.FromArgb(75, 85, 99);
                Box.BackColor = Color.FromArgb(222, 226, 232);
                LeftButton.Enabled = false;
                RightButton.Enabled = false;
                LeftButton.Checked = false;
                RightButton.Checked = false;
                return;
            }

            StateLabel.Text = paused ? Lang.T("paused") : isActive ? Lang.T("active") : Lang.T("edit");
            StateLabel.ForeColor = isActive ? Color.FromArgb(51, 65, 85) : Color.FromArgb(75, 85, 99);
            Box.BackColor = isActive
                ? (effectiveHand == Hand.Left ? Color.FromArgb(255, 243, 224) : Color.FromArgb(232, 242, 255))
                : Color.FromArgb(229, 231, 235);
            LeftButton.Enabled = isActive;
            RightButton.Enabled = isActive;
            LeftButton.Checked = effectiveHand == Hand.Left;
            RightButton.Checked = effectiveHand == Hand.Right;
        }
    }

    private const string WebsiteHost = "dualmouse.com";
    private const string WebsiteUrl = "https://dualmouse.com/";

    private readonly Action<string, string, Hand> selectSlotHand;
    private readonly Action toggleStartup;

    private readonly SlotCard[] slotCards = new SlotCard[2];
    private readonly TableLayoutPanel rootPanel;
    private readonly TableLayoutPanel footerPanel;
    private readonly CheckBox startupCheck = new CheckBox { Text = Lang.T("startup"), AutoSize = true, AutoCheck = false };
    private readonly Label hintLabel;
    private readonly Button closeBtn;
    private readonly Label versionLabel;
    private readonly LinkLabel website;
    private readonly Font uiFont, websiteFont, titleFont;

    public int ActiveSlotIndex { get; private set; }
    public bool ModeButtonsAutoSize
    {
        get
        {
            foreach (var card in slotCards)
            {
                if (!card.LeftButton.AutoSize || !card.RightButton.AutoSize) return false;
                if (card.LeftButton.Width < card.LeftButton.PreferredSize.Width) return false;
                if (card.RightButton.Width < card.RightButton.PreferredSize.Width) return false;
            }
            return true;
        }
    }
    public string GetSlotTitle(int index) { return slotCards[index].Box.Text; }
    public string GetSlotDeviceText(int index) { return slotCards[index].DeviceText; }
    public Color GetSlotBackColor(int index) { return slotCards[index].Box.BackColor; }
    public bool IsSlotEditable(int index) { return slotCards[index].LeftButton.Enabled && slotCards[index].RightButton.Enabled; }

    private static Icon LoadAppIcon()
    {
        try
        {
            var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (icon != null) return icon;
        }
        catch { }
        return TrayIconFactory.CreateBadgeIcon(Hand.Right);
    }

    public SettingsWindow(Action<string, string, Hand> selectSlotHand, Action toggleStartup)
    {
        this.selectSlotHand = selectSlotHand;
        this.toggleStartup = toggleStartup;
        ActiveSlotIndex = -1;

        Text = Lang.T("title");
        Icon = LoadAppIcon();
        uiFont = new Font(SystemFonts.MessageBoxFont.FontFamily, SystemFonts.MessageBoxFont.SizeInPoints + 2.5f);
        Font = uiFont;
        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        MinimizeBox = true;
        StartPosition = FormStartPosition.CenterScreen;
        ClientSize = ClientAtDpi(96);

        websiteFont = new Font(uiFont.FontFamily, uiFont.SizeInPoints - 1f);
        hintLabel = new Label
        {
            Text = Lang.T("hint"),
            Font = websiteFont,
            ForeColor = Color.FromArgb(75, 85, 99),
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Margin = new Padding(2, 0, 2, 8)
        };
        if (Lang.Rtl) hintLabel.RightToLeft = RightToLeft.Yes;
        rootPanel = new TableLayoutPanel { Dock = DockStyle.Fill, Padding = new Padding(12, 10, 12, 0), ColumnCount = 1, RowCount = 3, AutoScroll = true };
        rootPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rootPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        rootPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));

        Action<int, Hand> handleSlotClick = (idx, hand) =>
        {
            var card = slotCards[idx];
            if (!String.IsNullOrEmpty(card.CurrentPath))
                this.selectSlotHand(card.CurrentPath, card.CurrentBaseName, hand);
        };

        slotCards[0] = new SlotCard(1, handleSlotClick);
        slotCards[1] = new SlotCard(2, handleSlotClick);
        titleFont = new Font(uiFont, FontStyle.Bold);
        foreach (var card in slotCards)
        {
            card.Box.Controls[0].Font = uiFont;
            card.Box.Font = titleFont;
        }
        rootPanel.Controls.Add(hintLabel, 0, 0);
        rootPanel.Controls.Add(slotCards[0].Box, 0, 1);
        rootPanel.Controls.Add(slotCards[1].Box, 0, 2);

        footerPanel = new TableLayoutPanel { Dock = DockStyle.Bottom, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = new Padding(0, 6, 0, 0) };
        footerPanel.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        footerPanel.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        if (Lang.Rtl) startupCheck.RightToLeft = RightToLeft.Yes;
        startupCheck.Anchor = AnchorStyles.Left;
        startupCheck.Margin = new Padding(3);
        startupCheck.Click += (s, e) => this.toggleStartup();
        closeBtn = new Button { Text = Lang.T("done"), AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, MinimumSize = new Size(88, 40), Padding = new Padding(2, 2, 2, 2), Anchor = AnchorStyles.Right };
        if (Lang.Rtl) closeBtn.RightToLeft = RightToLeft.Yes;
        closeBtn.Click += (s, e) => Close();
        CancelButton = closeBtn;
        footerPanel.Controls.Add(startupCheck, 0, 0);
        footerPanel.Controls.Add(closeBtn, 1, 0);
        footerPanel.Padding = new Padding(12, 2, 12, 12);

        website = new LinkLabel
        {
            Text = WebsiteHost,
            AccessibleName = Lang.T("site") + " " + WebsiteHost,
            AutoSize = true,
            Anchor = AnchorStyles.Right,
            Font = websiteFont,
            LinkColor = SystemColors.GrayText,
            LinkBehavior = LinkBehavior.HoverUnderline,
            Margin = new Padding(3, 7, closeBtn.Margin.Right, 0)
        };
        website.MouseEnter += (s, e) => website.LinkColor = SystemColors.HotTrack;
        website.MouseLeave += (s, e) => website.LinkColor = SystemColors.GrayText;
        website.LinkClicked += (s, e) =>
        {
            try
            {
                Process.Start(new ProcessStartInfo(WebsiteUrl) { UseShellExecute = true });
            }
            catch (Exception)
            {
                MessageBox.Show(this, Lang.T("browser") + " " + WebsiteUrl, "DualMouse");
            }
        };
        Version appVersion = Assembly.GetExecutingAssembly().GetName().Version;
        versionLabel = new Label
        {
            Text = appVersion != null ? "v" + appVersion.ToString(3) : "",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            Font = websiteFont,
            ForeColor = SystemColors.GrayText,
            Margin = new Padding(3, 7, 3, 0)
        };
        var bottomRow = new TableLayoutPanel { Dock = DockStyle.Fill, AutoSize = true, ColumnCount = 2, RowCount = 1, Margin = Padding.Empty, Padding = Padding.Empty };
        bottomRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        bottomRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        bottomRow.Controls.Add(versionLabel, 0, 0);
        bottomRow.Controls.Add(website, 1, 0);
        footerPanel.RowCount = 2;
        footerPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        footerPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        footerPanel.Controls.Add(bottomRow, 0, 1);
        footerPanel.SetColumnSpan(bottomRow, 2);

        Controls.Add(rootPanel);
        Controls.Add(footerPanel);
        Shown += (s, e) =>
        {
            using (var g = CreateGraphics()) FitToScreen(g.DpiX);
        };
    }

    private static int ScalePx(int px, float dpi)
    {
        return (int)Math.Round(px * dpi / 96.0);
    }

    private static Padding ScalePadding(int left, int top, int right, int bottom, float dpi)
    {
        return new Padding(ScalePx(left, dpi), ScalePx(top, dpi), ScalePx(right, dpi), ScalePx(bottom, dpi));
    }

    internal static Size ClientAtDpi(float dpi)
    {
        return new Size(ScalePx(280, dpi), ScalePx(350, dpi));
    }

    private void ApplyDpi(float dpi)
    {
        rootPanel.Padding = ScalePadding(12, 10, 12, 0, dpi);
        hintLabel.Margin = ScalePadding(2, 0, 2, 8, dpi);
        footerPanel.Margin = ScalePadding(0, 6, 0, 0, dpi);
        footerPanel.Padding = ScalePadding(12, 2, 12, 12, dpi);
        startupCheck.Margin = ScalePadding(3, 3, 3, 3, dpi);
        closeBtn.MinimumSize = new Size(ScalePx(88, dpi), ScalePx(40, dpi));
        closeBtn.Padding = ScalePadding(2, 2, 2, 2, dpi);
        versionLabel.Margin = new Padding(ScalePx(3, dpi), ScalePx(7, dpi), ScalePx(3, dpi), 0);
        website.Margin = new Padding(ScalePx(3, dpi), ScalePx(7, dpi), closeBtn.Margin.Right, 0);
        foreach (var card in slotCards)
            card.ApplyDpi(dpi);
    }

    private void FitToScreen(float dpi)
    {
        Rectangle area = Screen.FromControl(this).WorkingArea;
        SuspendLayout();
        ApplyDpi(dpi);
        int baseWidth = ScalePx(280, dpi);
        int hintWidth = TextRenderer.MeasureText(hintLabel.Text, hintLabel.Font, Size.Empty,
            TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix).Width
            + hintLabel.Margin.Horizontal + rootPanel.Padding.Horizontal + ScalePx(4, dpi);
        int targetWidth = Math.Max(baseWidth, hintWidth);
        int maxWidth = area.Width - (Width - ClientSize.Width);
        if (maxWidth > 0) targetWidth = Math.Min(targetWidth, maxWidth);
        rootPanel.AutoScrollPosition = Point.Empty;
        rootPanel.AutoScroll = false;
        int measureHeight = Math.Max(ClientSize.Height, area.Height > 0 ? area.Height : ScalePx(600, dpi));
        ClientSize = new Size(targetWidth, measureHeight);
        ResumeLayout(true);
        PerformLayout();
        int cardsBottom = 0;
        for (int i = 0; i < slotCards.Length; i++)
            cardsBottom = Math.Max(cardsBottom, slotCards[i].Box.Bottom + slotCards[i].Box.Margin.Bottom);
        int neededHeight = cardsBottom + rootPanel.Padding.Bottom + footerPanel.Height;
        int available = area.Height - (Height - ClientSize.Height);
        int targetHeight = available > 0 ? Math.Min(neededHeight, available) : neededHeight;
        rootPanel.AutoScroll = targetHeight < neededHeight;
        ClientSize = new Size(targetWidth, targetHeight);
        if (Right > area.Right) Left = Math.Max(area.Left, area.Right - Width);
        if (Bottom > area.Bottom) Top = Math.Max(area.Top, area.Bottom - Height);
    }

    protected override void WndProc(ref Message m)
    {
        const int WM_DPICHANGED = 0x02E0;
        if (m.Msg != WM_DPICHANGED) { base.WndProc(ref m); return; }
        int dpi = (int)(m.WParam.ToInt64() & 0xffff);
        base.WndProc(ref m);
        if (dpi > 0 && IsHandleCreated && !IsDisposed) FitToScreen(dpi);
    }

    public void UpdateState(MouseSlotTracker tracker, MouseConfig config, bool startsWithWindows)
    {
        UpdateState(tracker, config, startsWithWindows, null);
    }

    public void UpdateState(MouseSlotTracker tracker, MouseConfig config, bool startsWithWindows,
        Func<string, string, string> displayNameFormatter, bool paused = false)
    {
        bool hasMouse = tracker != null && (!tracker.GetSlot(0).IsEmpty || !tracker.GetSlot(1).IsEmpty);
        int newIndex = tracker != null ? tracker.ActiveIndex : -1;
        ActiveSlotIndex = newIndex;
        for (int i = 0; i < 2; i++)
        {
            MouseSlot slot = tracker != null ? tracker.GetSlot(i) : null;
            if (slot == null || slot.IsEmpty)
            {
                slotCards[i].Update(null, null, null, Hand.Right, hasMouse, false, paused);
                continue;
            }
            string bn = String.IsNullOrEmpty(slot.BaseName) ? "鼠标" : slot.BaseName;
            string display = displayNameFormatter != null ? displayNameFormatter(slot.Path, bn) : bn;
            Hand? recordedHand = config != null ? config.FindHand(slot.Path) : null;
            Hand effectiveHand = recordedHand ?? Hand.Right;
            bool isActive = !paused && tracker.ActiveIndex == i;
            slotCards[i].Update(slot.Path, slot.BaseName, display, effectiveHand, hasMouse, isActive, paused);
        }

        bool duplicate = !String.IsNullOrEmpty(slotCards[0].CurrentPath)
            && !String.IsNullOrEmpty(slotCards[1].CurrentPath)
            && String.Equals(slotCards[0].ShortName, slotCards[1].ShortName, StringComparison.OrdinalIgnoreCase);
        slotCards[0].ApplyTitle(duplicate ? " #1" : "");
        slotCards[1].ApplyTitle(duplicate ? " #2" : "");
        startupCheck.Checked = startsWithWindows;
    }


    private void SelectSlotHand(int slotIndex, Hand hand)
    {
        if (slotIndex < 0 || slotIndex >= slotCards.Length || !IsSlotEditable(slotIndex)) return;
        var card = slotCards[slotIndex];
        if (!String.IsNullOrEmpty(card.CurrentPath))
            selectSlotHand(card.CurrentPath, card.CurrentBaseName, hand);
    }

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        Keys bare = keyData & ~Keys.Shift;
        if (bare == Keys.L || bare == Keys.R)
        {
            if (ActiveSlotIndex >= 0 && ActiveSlotIndex < slotCards.Length && IsSlotEditable(ActiveSlotIndex))
            {
                SelectSlotHand(ActiveSlotIndex, bare == Keys.L ? Hand.Left : Hand.Right);
                return true;
            }
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    internal bool TriggerKeyForTest(Keys keyData)
    {
        Message dummy = new Message();
        return ProcessCmdKey(ref dummy, keyData);
    }

    internal void TriggerSlotHandForTest(int slotIndex, Hand hand)
    {
        SelectSlotHand(slotIndex, hand);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            if (Icon != null)
            {
                var icon = Icon;
                Icon = null;
                icon.Dispose();
            }
            titleFont.Dispose();
            websiteFont.Dispose();
            uiFont.Dispose();
        }
        base.Dispose(disposing);
    }
}
