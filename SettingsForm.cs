using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Windows.Forms;

namespace EasyCapture;

// tailremote 패널 스타일: 밝은 배경, 둥근 카드, 파란 주요 버튼 (2027-01-01 사용자 지시)
internal static class PanelTheme
{
    public static readonly Color Bg = Color.White;
    public static readonly Color Card = Color.White;
    public static readonly Color Border = Color.FromArgb(0xDD, 0xE1, 0xE8);
    public static readonly Color Text = Color.FromArgb(0x18, 0x1B, 0x21);
    public static readonly Color Muted = Color.FromArgb(0x70, 0x76, 0x81);
    public static readonly Color Accent = Color.FromArgb(0x34, 0x7C, 0xF3);
    public static readonly Color AccentFrom = Color.FromArgb(0x2D, 0x75, 0xF0);
    public static readonly Color AccentTo = Color.FromArgb(0x3A, 0x82, 0xF6);
    public static readonly Color Tint = Color.FromArgb(0xEC, 0xF3, 0xFF);
    public const int Radius = 14;

    public static GraphicsPath Rounded(RectangleF r, float radius)
    {
        float d = radius * 2;
        var p = new GraphicsPath();
        p.AddArc(r.X, r.Y, d, d, 180, 90);
        p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
        p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
        p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
        p.CloseFigure();
        return p;
    }
}

internal sealed class CardPanel : Panel
{
    public CardPanel()
    {
        BackColor = PanelTheme.Bg;
        DoubleBuffered = true;
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.HighQuality;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
        e.Graphics.CompositingQuality = CompositingQuality.HighQuality;
        var rect = new RectangleF(1.5f, 1.5f, Width - 3.5f, Height - 5f);
        using (var shadowPath = PanelTheme.Rounded(new RectangleF(rect.X, rect.Y + 2, rect.Width, rect.Height), PanelTheme.Radius))
        using (var shadow = new SolidBrush(Color.FromArgb(18, 24, 27, 33)))
            e.Graphics.FillPath(shadow, shadowPath);
        using (var path = PanelTheme.Rounded(rect, PanelTheme.Radius))
        using (var fill = new SolidBrush(PanelTheme.Card))
        using (var pen = new Pen(PanelTheme.Border))
        {
            e.Graphics.FillPath(fill, path);
            e.Graphics.DrawPath(pen, path);
        }
        base.OnPaint(e);
    }
}

internal sealed class RoundedButton : Button
{
    public bool Primary { get; set; }
    private bool _hover;
    public RoundedButton()
    {
        FlatStyle = FlatStyle.Flat;
        FlatAppearance.BorderSize = 0;
        BackColor = PanelTheme.Bg;
        Cursor = Cursors.Hand;
        DoubleBuffered = true;
    }
    protected override void OnMouseEnter(EventArgs e) { _hover = true; Invalidate(); base.OnMouseEnter(e); }
    protected override void OnMouseLeave(EventArgs e) { _hover = false; Invalidate(); base.OnMouseLeave(e); }
    protected override void OnPaint(PaintEventArgs pevent)
    {
        var g = pevent.Graphics;
        g.SmoothingMode = SmoothingMode.HighQuality;
        g.PixelOffsetMode = PixelOffsetMode.Half;
        g.CompositingQuality = CompositingQuality.HighQuality;
        g.Clear(Color.White);
        var rect = new RectangleF(1.5f, 1.5f, Width - 3f, Height - 3f);
        using var path = PanelTheme.Rounded(rect, 10);
        if (Primary)
        {
            using var brush = new LinearGradientBrush(rect,
                _hover ? PanelTheme.AccentTo : PanelTheme.AccentFrom,
                _hover ? PanelTheme.AccentFrom : PanelTheme.AccentTo, 0f);
            g.FillPath(brush, path);
        }
        else
        {
            using var fill = new SolidBrush(_hover ? PanelTheme.Tint : Color.White);
            using var pen = new Pen(PanelTheme.Border);
            g.FillPath(fill, path);
            g.DrawPath(pen, path);
        }
        TextRenderer.DrawText(g, Text, Font, Rectangle.Round(rect),
            Primary ? Color.White : PanelTheme.Text,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        if (Focused)
            ControlPaint.DrawFocusRectangle(g, Rectangle.Inflate(Rectangle.Round(rect), -4, -4));
    }
}

// 둥근 테두리 입력 칸 (안에 BorderStyle=None 컨트롤을 넣는다)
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
        Resize += (_, _) => inner.Width = Math.Max(10, Width - 20);
        Click += (_, _) => inner.Focus();
    }
    protected override void OnPaint(PaintEventArgs e)
    {
        e.Graphics.SmoothingMode = SmoothingMode.HighQuality;
        e.Graphics.PixelOffsetMode = PixelOffsetMode.Half;
        e.Graphics.CompositingQuality = CompositingQuality.HighQuality;
        e.Graphics.Clear(Color.White);
        var rect = new RectangleF(0.5f, 0.5f, Width - 1f, Height - 1f);
        using var path = PanelTheme.Rounded(rect, 9);
        using var fill = new SolidBrush(Color.White);
        bool focused = ContainsFocus;
        using var pen = new Pen(focused ? PanelTheme.Accent : PanelTheme.Border, focused ? 1.6f : 1f);
        e.Graphics.FillPath(fill, path);
        e.Graphics.DrawPath(pen, path);
        base.OnPaint(e);
    }
    protected override void OnGotFocus(EventArgs e) { Invalidate(); base.OnGotFocus(e); }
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
    private readonly ComboBox _formatBox = new();
    private readonly TextBox _patternBox = new();
    private readonly CheckBox _clipboardCheck = new();
    private readonly CheckBox _notifyCheck = new();
    private readonly CheckBox _startupCheck = new();
    private readonly CheckBox _autoUpdateCheck = new();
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
        => MakeLabel(text, 18, 12, w, 24, 10.5f, true);

    private static RoundedButton MakeButton(string text, int x, int y, int w, int h = 34, bool primary = false)
    {
        return new RoundedButton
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
        _formatBox.Location = new Point(8, 6);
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
        void StyleCheck(CheckBox cb, string text, bool value, int cx, int cy, int cw)
        {
            cb.Text = text;
            cb.Checked = value;
            cb.Location = new Point(cx, cy);
            cb.Size = new Size(cw, 30);
            cb.Font = new Font("Segoe UI", 9.5f);
            cb.ForeColor = PanelTheme.Text;
            cb.BackColor = Color.Transparent;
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
            radio.FlatAppearance.CheckedBackColor = PanelTheme.Tint;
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

        _statusLabel.ForeColor = Color.FromArgb(183, 28, 28);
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
