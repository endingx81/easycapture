using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace EasyCapture;

// clearMax v1.46 확정 기준 (2027-01-01 사용자 지시): 흰 배경, 본문 #1F2937,
// 보조 #6B7280, 섹션 제목 작은 회색, 네모 모서리(반경 0), 그림자 없음,
// 흰 카드+옅은 테두리, 주요 버튼 파랑, 일반 버튼 흰색+옅은 테두리,
// 체크박스 파랑, 입력칸 흰색, 콤보 등 옅은 회색 면 #F4F5F7.
internal static class PanelTheme
{
    public static readonly Color Bg = Color.White;
    public static readonly Color Card = Color.White;
    public static readonly Color Border = Color.FromArgb(0xE5, 0xE7, 0xEB);
    public static readonly Color BorderHover = Color.FromArgb(0xD1, 0xD5, 0xDB);
    public static readonly Color Text = Color.FromArgb(0x1F, 0x29, 0x37);
    public static readonly Color Muted = Color.FromArgb(0x6B, 0x72, 0x80);
    public static readonly Color Accent = Color.FromArgb(0x25, 0x63, 0xEB);
    public static readonly Color AccentHover = Color.FromArgb(0x1D, 0x4E, 0xD8);
    public static readonly Color Surface = Color.FromArgb(0xF4, 0xF5, 0xF7);
    public static readonly Color Tint = Color.FromArgb(0xEF, 0xF6, 0xFF);
}

// 트레이 메뉴도 같은 기준: 흰 배경, 선택 항목만 #F4F5F7, 옅은 테두리.
internal sealed class MenuColors : ProfessionalColorTable
{
    public override Color MenuBorder => PanelTheme.Border;
    public override Color MenuItemBorder => PanelTheme.Border;
    public override Color MenuItemSelected => PanelTheme.Surface;
    public override Color MenuItemSelectedGradientBegin => PanelTheme.Surface;
    public override Color MenuItemSelectedGradientEnd => PanelTheme.Surface;
    public override Color MenuItemPressedGradientBegin => PanelTheme.Surface;
    public override Color MenuItemPressedGradientMiddle => PanelTheme.Surface;
    public override Color MenuItemPressedGradientEnd => PanelTheme.Surface;
    public override Color ToolStripDropDownBackground => Color.White;
    public override Color ImageMarginGradientBegin => Color.White;
    public override Color ImageMarginGradientMiddle => Color.White;
    public override Color ImageMarginGradientEnd => Color.White;
    public override Color CheckBackground => PanelTheme.Tint;
    public override Color CheckSelectedBackground => PanelTheme.Tint;
    public override Color CheckPressedBackground => PanelTheme.Tint;
    public override Color SeparatorDark => PanelTheme.Border;
    public override Color SeparatorLight => Color.White;
}

internal sealed class CardPanel : Panel
{
    public CardPanel()
    {
        BackColor = PanelTheme.Card;
        DoubleBuffered = true;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(PanelTheme.Card);
        using var pen = new Pen(PanelTheme.Border);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        base.OnPaint(e);
    }
}

internal sealed class SquareButton : Button
{
    public bool Primary { get; set; }
    private bool _hover;
    private bool _down;
    public SquareButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = PanelTheme.Bg;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; _down = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnMouseDown(MouseEventArgs e) { _down = true; Invalidate(); base.OnMouseDown(e); }
    protected override void OnMouseUp(MouseEventArgs e) { _down = false; Invalidate(); base.OnMouseUp(e); }
    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.Clear(Color.White);
        var rect = new Rectangle(0, 0, Width - 1, Height - 1);
        Color fill = Primary
            ? (_down || _hover ? PanelTheme.AccentHover : PanelTheme.Accent)
            : (_down ? PanelTheme.Tint : _hover ? PanelTheme.Surface : Color.White);
        using (var brush = new SolidBrush(fill))
            g.FillRectangle(brush, 0, 0, Width, Height);
        if (!Primary)
        {
            using var pen = new Pen(_hover ? PanelTheme.BorderHover : PanelTheme.Border);
            g.DrawRectangle(pen, rect);
        }
        TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height),
            Primary ? Color.White : PanelTheme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        if (Focused)
            ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(rect, -3, -3));
    }
}

// 파란 체크박스 (네모 박스, 체크 시 파랑 채움 + 흰 체크). 클릭 영역은 기존과 동일.
internal sealed class BlueCheckBox : CheckBox
{
    private bool _hover;
    public BlueCheckBox()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        UseVisualStyleBackColor = false;
        BackColor = Color.White;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnCheckedChanged(EventArgs e) { Invalidate(); base.OnCheckedChanged(e); }
    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.Clear(Color.White);
        const int box = 16;
        int boxY = Math.Max(0, (Height - box) / 2);
        var boxRect = new Rectangle(1, boxY, box - 1, box - 1);
        using (var fill = new SolidBrush(Checked ? PanelTheme.Accent : Color.White))
            g.FillRectangle(fill, boxRect);
        using (var pen = new Pen(Checked ? PanelTheme.Accent
                   : _hover ? Color.FromArgb(0x9C, 0xA3, 0xAF) : PanelTheme.BorderHover))
            g.DrawRectangle(pen, boxRect);
        if (Checked)
        {
            // 체크 모양은 손으로 선을 긋지 않고 윈도우 기본 글리프
            // (Segoe MDL2 Assets CheckMark U+E73E)를 쓴다.
            g.TextRenderingHint =
                System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;
            using var glyphFont = new Font("Segoe MDL2 Assets",
                box * 72f / g.DpiY, FontStyle.Regular, GraphicsUnit.Point);
            using var glyphBrush = new SolidBrush(Color.White);
            using var glyphFormat = new StringFormat
            {
                Alignment = StringAlignment.Center,
                LineAlignment = StringAlignment.Center,
            };
            string glyph = CheckState == CheckState.Indeterminate
                ? "\uE73C" : "\uE73E";
            g.DrawString(glyph, glyphFont, glyphBrush,
                new RectangleF(boxRect.X, boxRect.Y,
                               boxRect.Width + 1, boxRect.Height + 1),
                glyphFormat);
        }
        var textRect = new Rectangle(box + 8, 0, Math.Max(0, Width - box - 8), Height);
        TextRenderer.DrawText(g, Text, Font, textRect,
            Enabled ? PanelTheme.Text : PanelTheme.Muted,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        if (Focused)
            ControlPaint.DrawFocusRectangle(g, textRect);
    }
}

// 콤보 드롭다운: 흰 배경, 선택/호버 항목만 #F4F5F7 (시스템 파란 선택 대체).
internal sealed class FlatComboBox : ComboBox
{
    public FlatComboBox()
    {
        DrawMode = DrawMode.OwnerDrawFixed;
        ItemHeight = 24;
        IntegralHeight = false;
        DropDownHeight = 96;
        DoubleBuffered = true;
    }
    protected override void OnDrawItem(DrawItemEventArgs e)
    {
        if (e.Index < 0) return;
        var g = e.Graphics;
        bool selected = (e.State & DrawItemState.Selected) != 0;
        bool edit = (e.State & DrawItemState.ComboBoxEdit) != 0;
        using (var bg = new SolidBrush(selected && !edit ? PanelTheme.Surface : Color.White))
            g.FillRectangle(bg, e.Bounds);
        string text = GetItemText(Items[e.Index]) ?? "";
        var textRect = new Rectangle(e.Bounds.X + 4, e.Bounds.Y,
            Math.Max(0, e.Bounds.Width - 4), e.Bounds.Height);
        TextRenderer.DrawText(g, text, Font, textRect, PanelTheme.Text,
            TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
    }
}

// 네모 테두리 입력 칸 (안에 BorderStyle=None 컨트롤을 넣는다)
internal sealed class FieldPanel : Panel
{
    public FieldPanel(Control inner)
    {
        BackColor = Color.White;
        DoubleBuffered = true;
        inner.BorderStyleSafe();
        inner.Location = new Point(10, 7);
        inner.Anchor = AnchorStyles.Left | AnchorStyles.Right | AnchorStyles.Top;
        Controls.Add(inner);
        inner.GotFocus += (_, _) => Invalidate();
        inner.LostFocus += (_, _) => Invalidate();
        Resize += (_, _) => inner.Width = Math.Max(10, Width - 20);
        Click += (_, _) => inner.Focus();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.Clear(Color.White);
        bool focused = ContainsFocus;
        using var pen = new Pen(focused ? PanelTheme.Accent : PanelTheme.Border);
        e.Graphics.DrawRectangle(pen, 0, 0, Width - 1, Height - 1);
        base.OnPaint(e);
    }
}

internal static class ControlExt
{
    public static void BorderStyleSafe(this Control c)
    {
        if (c is TextBox tb) { tb.BorderStyle = BorderStyle.None; tb.BackColor = Color.White; }
        if (c is ComboBox cb) { cb.FlatStyle = FlatStyle.Flat; cb.BackColor = Color.White; }
    }
}

internal sealed class SettingsForm : Form
{
    private readonly AppSettings _working;
    private readonly Action<AppSettings> _onSave;

    private readonly TextBox _folderBox = new();
    private readonly FlatComboBox _formatBox = new();
    private readonly TextBox _patternBox = new();
    private readonly BlueCheckBox _clipboardCheck = new();
    private readonly BlueCheckBox _notifyCheck = new();
    private readonly BlueCheckBox _startupCheck = new();
    private readonly BlueCheckBox _autoUpdateCheck = new();
    private readonly Dictionary<CaptureMode, TextBox> _hotkeyBoxes = new();
    private readonly Dictionary<CaptureMode, RadioButton> _defaultModeRadios = new();
    private readonly TextBox _defaultHotkeyBox = new();
    private readonly Label _statusLabel = new();

    private static Label MakeLabel(string text, int x, int y, int w, int h,
        float size = 9.5f, bool bold = false, Color? color = null)
    {
        return new Label
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(w, h),
            Font = new Font("Segoe UI", size, bold ? FontStyle.Bold : FontStyle.Regular),
            ForeColor = color ?? PanelTheme.Text,
            BackColor = Color.Transparent,
            TextAlign = ContentAlignment.MiddleLeft,
            AutoEllipsis = true,
        };
    }

    private static Label CardTitle(string text, int w)
        => MakeLabel(text, 18, 12, w, 24, 9f, true, PanelTheme.Muted);

    private static SquareButton MakeButton(string text, int x, int y, int w, int h = 34, bool primary = false)
    {
        return new SquareButton
        {
            Text = text,
            Location = new Point(x, y),
            Size = new Size(w, h),
            Primary = primary,
            Font = new Font("Segoe UI", 9.5f, primary ? FontStyle.Bold : FontStyle.Regular),
        };
    }

    private static FieldPanel MakeField(Control inner, int x, int y, int w, int h = 34)
    {
        var f = new FieldPanel(inner) { Location = new Point(x, y), Size = new Size(w, h) };
        inner.Width = w - 20;
        inner.Font = new Font("Segoe UI", 9.5f);
        inner.ForeColor = PanelTheme.Text;
        // 입력 글자 세로 가운데: 폰트 적용 후 실제 높이로 다시 맞춘다.
        inner.Location = new Point(10, Math.Max(0, (h - inner.Height) / 2));
        return f;
    }

    public SettingsForm(AppSettings settings, Action<AppSettings> onSave)
    {
        _working = settings.Clone();
        _onSave = onSave;

        Text = $"EasyCapture 설정  v{Updater.CurrentVersion}";
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        ShowInTaskbar = true;
        BackColor = PanelTheme.Bg;
        ForeColor = PanelTheme.Text;
        Font = new Font("Segoe UI", 9.5f);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(620, 792);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        const int pad = 22;
        int cardW = ClientSize.Width - pad * 2; // 576
        int innerW = cardW - 36;

        // 헤더
        Controls.Add(MakeLabel("EasyCapture 설정", pad + 2, 18, 360, 30, 16f, true));
        Controls.Add(MakeLabel($"단축키로 화면을 캡처해 저장합니다  ·  v{Updater.CurrentVersion}  ·  트레이 아이콘 우클릭에서도 열 수 있습니다",
            pad + 2, 50, cardW - 4, 20, 9f, false, PanelTheme.Muted));

        int y = 82;

        // 카드 1: 저장
        var card1 = new CardPanel { Location = new Point(pad, y), Size = new Size(cardW, 176) };
        card1.Controls.Add(CardTitle("저장", 60));
        card1.Controls.Add(MakeLabel("저장 폴더", 18, 44, 84, 34, 9.5f, false, PanelTheme.Muted));
        _folderBox.Text = _working.SaveFolder;
        card1.Controls.Add(MakeField(_folderBox, 104, 44, innerW - 86 - 92));
        var browse = MakeButton("찾아보기", 18 + innerW - 86, 44, 86);
        browse.Click += (_, _) =>
        {
            using var dlg = new FolderBrowserDialog
            {
                Description = "캡처 이미지를 저장할 폴더",
                SelectedPath = Directory.Exists(_folderBox.Text)
                    ? _folderBox.Text
                    : Environment.GetFolderPath(Environment.SpecialFolder.MyPictures),
            };
            if (dlg.ShowDialog(this) == DialogResult.OK)
                _folderBox.Text = dlg.SelectedPath;
        };
        card1.Controls.Add(browse);

        card1.Controls.Add(MakeLabel("이미지 형식", 18, 88, 84, 34, 9.5f, false, PanelTheme.Muted));
        _formatBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _formatBox.Items.AddRange(new object[] { "PNG", "JPG" });
        _formatBox.SelectedItem =
            string.Equals(_working.Format, "JPG", StringComparison.OrdinalIgnoreCase) ? "JPG" : "PNG";
        var formatField = MakeField(_formatBox, 104, 88, 94);
        _formatBox.Location = new Point(8, Math.Max(0, (34 - _formatBox.Height) / 2));
        card1.Controls.Add(formatField);

        card1.Controls.Add(MakeLabel("파일명 패턴", 214, 88, 84, 34, 9.5f, false, PanelTheme.Muted));
        _patternBox.Text = _working.FileNamePattern;
        card1.Controls.Add(MakeField(_patternBox, 300, 88, 18 + innerW - 300));
        card1.Controls.Add(MakeLabel("예: EasyCapture_{yyyyMMdd}_{HHmmss}_{mode}  ({mode}=full/window/pick/region)",
            18, 128, innerW, 20, 8.5f, false, PanelTheme.Muted));
        Controls.Add(card1);
        y += 176 + 14;

        // 카드 2: 동작 (체크박스 2열)
        var card2 = new CardPanel { Location = new Point(pad, y), Size = new Size(cardW, 128) };
        card2.Controls.Add(CardTitle("동작", 60));
        void StyleCheck(BlueCheckBox cb, string text, bool value, int cx, int cy, int cw)
        {
            cb.Text = text;
            cb.Checked = value;
            cb.Location = new Point(cx, cy);
            cb.Size = new Size(cw, 30);
            cb.Font = new Font("Segoe UI", 9.5f);
            cb.ForeColor = PanelTheme.Text;
            cb.BackColor = Color.White;
            cb.Cursor = Cursors.Hand;
            card2.Controls.Add(cb);
        }
        int colW = innerW / 2 - 6;
        StyleCheck(_clipboardCheck, "캡처 후 클립보드에도 복사", _working.CopyToClipboard, 18, 46, colW);
        StyleCheck(_notifyCheck, "캡처 후 알림 (클릭 시 폴더 열기)", _working.ShowNotification, 18 + colW + 12, 46, colW);
        StyleCheck(_startupCheck, "윈도우 시작 시 자동 실행", StartupRegistration.IsRegistered(), 18, 84, colW);
        StyleCheck(_autoUpdateCheck, "시작할 때 업데이트 자동 확인", _working.AutoCheckUpdate, 18 + colW + 12, 84, colW);
        Controls.Add(card2);
        y += 128 + 14;

        // 카드 3: 기본 캡처 (방식 pill 라디오 + 기본 단축키)
        var card3 = new CardPanel { Location = new Point(pad, y), Size = new Size(cardW, 140) };
        card3.Controls.Add(CardTitle("기본 캡처", 92));
        card3.Controls.Add(MakeLabel("기본 단축키를 누르면 선택한 방식으로 캡처합니다", 118, 12, innerW - 92, 24, 9f, false, PanelTheme.Muted));
        int pillX = 18;
        int pillW = (innerW - 18) / 4;
        foreach (var mode in CaptureModeInfo.All)
        {
            var radio = new RadioButton
            {
                Text = CaptureModeInfo.KoreanName(mode),
                Checked = mode == _working.GetDefaultMode(),
                Appearance = Appearance.Button,
                FlatStyle = FlatStyle.Flat,
                TextAlign = ContentAlignment.MiddleCenter,
                Location = new Point(pillX, 46),
                Size = new Size(pillW, 36),
                Font = new Font("Segoe UI", 9.5f),
                Cursor = Cursors.Hand,
            };
            radio.FlatAppearance.BorderColor = PanelTheme.Border;
            radio.FlatAppearance.BorderSize = 1;
            radio.FlatAppearance.CheckedBackColor = PanelTheme.Tint;
            radio.FlatAppearance.MouseOverBackColor = PanelTheme.Surface;
            radio.FlatAppearance.MouseDownBackColor = PanelTheme.Tint;
            radio.UseVisualStyleBackColor = false;
            void RefreshPill()
            {
                radio.BackColor = radio.Checked ? PanelTheme.Tint : Color.White;
                radio.ForeColor = radio.Checked ? PanelTheme.Accent : PanelTheme.Text;
                radio.FlatAppearance.BorderColor = radio.Checked ? PanelTheme.Accent : PanelTheme.Border;
                radio.Font = new Font("Segoe UI", 9.5f, radio.Checked ? FontStyle.Bold : FontStyle.Regular);
            }
            radio.CheckedChanged += (_, _) => RefreshPill();
            RefreshPill();
            _defaultModeRadios[mode] = radio;
            card3.Controls.Add(radio);
            pillX += pillW + 6;
        }
        card3.Controls.Add(MakeLabel("기본 단축키", 18, 94, 84, 34, 9.5f, false, PanelTheme.Muted));
        _defaultHotkeyBox.ReadOnly = true;
        _defaultHotkeyBox.Text = HotkeyText.Normalize(_working.DefaultHotkey);
        _defaultHotkeyBox.TextAlign = HorizontalAlignment.Center;
        _defaultHotkeyBox.KeyDown += (_, e) =>
        {
            e.SuppressKeyPress = true;
            if (e.KeyCode == Keys.Escape) { _defaultHotkeyBox.Text = ""; return; }
            string? combo = HotkeyText.FromKeyEvent(e);
            if (combo != null) _defaultHotkeyBox.Text = combo;
        };
        // PrintScreen은 KeyDown이 안 오는 경우가 있어 KeyUp에서도 받는다.
        _defaultHotkeyBox.KeyUp += (_, e) =>
        {
            if (e.KeyCode == Keys.PrintScreen)
                _defaultHotkeyBox.Text = "PrintScreen";
        };
        card3.Controls.Add(MakeField(_defaultHotkeyBox, 104, 94, 220));
        var defaultClear = MakeButton("해제", 332, 94, 70);
        defaultClear.Click += (_, _) => _defaultHotkeyBox.Text = "";
        card3.Controls.Add(defaultClear);
        card3.Controls.Add(MakeLabel("칸을 클릭하고 키 조합을 누르세요 (Esc = 해제)", 412, 94, innerW - 394, 34, 8.5f, false, PanelTheme.Muted));
        Controls.Add(card3);
        y += 140 + 14;

        // 카드 4: 방식별 단축키 (2열)
        var card4 = new CardPanel { Location = new Point(pad, y), Size = new Size(cardW, 140) };
        card4.Controls.Add(CardTitle("단축키", 70));
        card4.Controls.Add(MakeLabel("칸을 클릭하고 키 조합을 누르세요 (Esc = 해제)", 96, 12, innerW - 66, 24, 9f, false, PanelTheme.Muted));
        int idx = 0;
        foreach (var mode in CaptureModeInfo.All)
        {
            int cx = 18 + (idx % 2) * (innerW / 2 + 6);
            int cy = 46 + (idx / 2) * 44;
            card4.Controls.Add(MakeLabel(CaptureModeInfo.KoreanName(mode), cx, cy, 66, 34, 9.5f, false, PanelTheme.Muted));
            var box = new TextBox
            {
                ReadOnly = true,
                Text = HotkeyText.Normalize(_working.HotkeyFor(mode)),
                TextAlign = HorizontalAlignment.Center,
            };
            box.KeyDown += (_, e) =>
            {
                e.SuppressKeyPress = true;
                if (e.KeyCode == Keys.Escape) { box.Text = ""; return; }
                string? combo = HotkeyText.FromKeyEvent(e);
                if (combo != null) box.Text = combo;
            };
            _hotkeyBoxes[mode] = box;
            int fieldW = innerW / 2 - 66 - 64;
            card4.Controls.Add(MakeField(box, cx + 68, cy, fieldW));
            var clear = MakeButton("해제", cx + 68 + fieldW + 6, cy, 58);
            clear.Click += (_, _) => box.Text = "";
            card4.Controls.Add(clear);
            idx++;
        }
        Controls.Add(card4);
        y += 140 + 10;

        _statusLabel.ForeColor = Color.FromArgb(0xB9, 0x1C, 0x1C);
        _statusLabel.Location = new Point(pad + 2, y);
        _statusLabel.Size = new Size(cardW - 4, 20);
        _statusLabel.Font = new Font("Segoe UI", 9f);
        _statusLabel.BackColor = Color.Transparent;
        Controls.Add(_statusLabel);
        y += 24;

        // 하단 버튼: 왼쪽 보조, 오른쪽 취소/저장(주요)
        var openBtn = MakeButton("저장 폴더 열기", pad, y, 124, 38);
        openBtn.Click += (_, _) => OpenFolder(_folderBox.Text);
        var updateBtn = MakeButton("업데이트 확인", pad + 132, y, 118, 38);
        updateBtn.Click += async (_, _) => await Updater.CheckAsync(manual: true);
        var cancelBtn = MakeButton("취소", pad + cardW - 196, y, 92, 38);
        cancelBtn.Click += (_, _) => Close();
        var saveBtn = MakeButton("저장", pad + cardW - 96, y, 96, 38, primary: true);
        saveBtn.Click += (_, _) => Save();
        Controls.AddRange(new Control[] { openBtn, updateBtn, cancelBtn, saveBtn });

        AcceptButton = saveBtn;
        CancelButton = cancelBtn;
    }

    public void ShowHotkeyConflicts(List<string> conflicts)
    {
        if (conflicts.Count == 0) return;
        _statusLabel.Text = "등록 실패한 단축키: " + string.Join(", ", conflicts) +
                            " (다른 프로그램과 충돌)";
    }

    private void Save()
    {
        string folder = _folderBox.Text.Trim();
        if (folder.Length == 0)
        {
            MessageBox.Show(this, "저장 폴더를 지정하세요.", "EasyCapture 설정",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }
        var seen = new Dictionary<string, CaptureMode>(StringComparer.OrdinalIgnoreCase);
        foreach (var mode in CaptureModeInfo.All)
        {
            string hk = _hotkeyBoxes[mode].Text.Trim();
            if (hk.Length == 0) continue;
            if (seen.TryGetValue(hk, out var other))
            {
                MessageBox.Show(this,
                    $"단축키 {hk}가 {CaptureModeInfo.KoreanName(other)}와(과) " +
                    $"{CaptureModeInfo.KoreanName(mode)}에 중복 지정됐습니다.",
                    "EasyCapture 설정", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            seen[hk] = mode;
        }
        string defaultHk = _defaultHotkeyBox.Text.Trim();
        if (defaultHk.Length > 0 && seen.TryGetValue(defaultHk, out var dupMode))
        {
            MessageBox.Show(this,
                $"기본 단축키 {defaultHk}가 {CaptureModeInfo.KoreanName(dupMode)} 단축키와 중복됩니다.",
                "EasyCapture 설정", MessageBoxButtons.OK, MessageBoxIcon.Warning);
            return;
        }

        _working.SaveFolder = folder;
        _working.Format = _formatBox.SelectedItem?.ToString() ?? "PNG";
        _working.FileNamePattern = _patternBox.Text.Trim();
        _working.CopyToClipboard = _clipboardCheck.Checked;
        _working.ShowNotification = _notifyCheck.Checked;
        _working.StartWithWindows = _startupCheck.Checked;
        _working.AutoCheckUpdate = _autoUpdateCheck.Checked;
        foreach (var mode in CaptureModeInfo.All)
            _working.SetHotkey(mode, _hotkeyBoxes[mode].Text.Trim());
        foreach (var mode in CaptureModeInfo.All)
            if (_defaultModeRadios[mode].Checked)
                _working.DefaultMode = CaptureModeInfo.Key(mode);
        _working.DefaultHotkey = defaultHk;

        try
        {
            Directory.CreateDirectory(folder);
            StartupRegistration.Set(_startupCheck.Checked);
            SettingsStore.Save(_working);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this, $"설정 저장에 실패했습니다.\n{ex.Message}",
                "EasyCapture 설정", MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        _onSave(_working.Clone());
        Close();
    }

    internal static void OpenFolder(string folder)
    {
        try
        {
            Directory.CreateDirectory(folder);
            Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"")
            { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show($"폴더를 열 수 없습니다.\n{ex.Message}", "EasyCapture",
                MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }
}
