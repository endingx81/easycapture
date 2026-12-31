using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Windows.Forms;

namespace EasyCapture;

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
        Font = new Font("Malgun Gothic", 9.5f);
        ClientSize = new Size(520, 660);
        try { Icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath); } catch { }

        var layout = new TableLayoutPanel
        {
            Dock = DockStyle.Fill,
            ColumnCount = 3,
            Padding = new Padding(14),
            AutoSize = false,
        };
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 130));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        layout.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 92));
        Controls.Add(layout);

        int row = 0;
        void AddRow(string label, Control control, Control? side = null, int height = 34)
        {
            layout.RowStyles.Add(new RowStyle(SizeType.Absolute, height));
            var lbl = new Label
            {
                Text = label,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
            };
            control.Dock = DockStyle.Fill;
            control.Margin = new Padding(0, 4, 6, 4);
            layout.Controls.Add(lbl, 0, row);
            layout.Controls.Add(control, 1, row);
            if (side != null)
            {
                side.Dock = DockStyle.Fill;
                side.Margin = new Padding(0, 4, 0, 4);
                layout.Controls.Add(side, 2, row);
            }
            else if (label.Length == 0)
            {
                // 체크박스처럼 라벨 없는 행은 오른쪽 칸까지 넓게 쓴다.
                layout.SetColumnSpan(control, 2);
            }
            row++;
        }

        // 저장 폴더
        _folderBox.Text = _working.SaveFolder;
        var browse = new Button { Text = "찾아보기" };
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
        AddRow("저장 폴더", _folderBox, browse);

        _formatBox.DropDownStyle = ComboBoxStyle.DropDownList;
        _formatBox.Items.AddRange(new object[] { "PNG", "JPG" });
        _formatBox.SelectedItem =
            string.Equals(_working.Format, "JPG", StringComparison.OrdinalIgnoreCase)
                ? "JPG" : "PNG";
        AddRow("이미지 형식", _formatBox);

        _patternBox.Text = _working.FileNamePattern;
        AddRow("파일명 패턴", _patternBox, null, 30);
        var hint = new Label
        {
            Text = "예: EasyCapture_{yyyyMMdd}_{HHmmss}_{mode}  ({mode}=full/window/pick/region)",
            ForeColor = Color.DimGray,
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.TopLeft,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 22));
        layout.Controls.Add(hint, 1, row);
        layout.SetColumnSpan(hint, 2);
        row++;

        _clipboardCheck.Text = "캡처 후 클립보드에도 복사";
        _clipboardCheck.Checked = _working.CopyToClipboard;
        AddRow("", _clipboardCheck, null, 28);

        _notifyCheck.Text = "캡처 후 알림 표시 (클릭하면 폴더 열기)";
        _notifyCheck.Checked = _working.ShowNotification;
        AddRow("", _notifyCheck, null, 28);

        _startupCheck.Text = "윈도우 시작 시 자동 실행 (시작프로그램 등록)";
        _startupCheck.Checked = StartupRegistration.IsRegistered();
        AddRow("", _startupCheck, null, 28);

        _autoUpdateCheck.Text = "시작할 때 업데이트 자동 확인";
        _autoUpdateCheck.Checked = _working.AutoCheckUpdate;
        AddRow("", _autoUpdateCheck, null, 28);

        // 기본 캡처: 체크버튼(라디오)으로 방식 선택 + 기본 단축키(PrintScreen)
        var defaultTitle = new Label
        {
            Text = "기본 캡처 (기본 단축키를 누르면 체크된 방식으로 캡처)",
            Font = new Font(Font, FontStyle.Bold),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.Controls.Add(defaultTitle, 0, row);
        layout.SetColumnSpan(defaultTitle, 3);
        row++;

        var radioPanel = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            WrapContents = false,
            Margin = new Padding(0, 2, 0, 2),
        };
        foreach (var mode in CaptureModeInfo.All)
        {
            var radio = new RadioButton
            {
                Text = CaptureModeInfo.KoreanName(mode),
                Checked = mode == _working.GetDefaultMode(),
                AutoSize = true,
                Margin = new Padding(0, 4, 14, 0),
            };
            _defaultModeRadios[mode] = radio;
            radioPanel.Controls.Add(radio);
        }
        AddRow("기본 방식", radioPanel, null, 32);

        _defaultHotkeyBox.ReadOnly = true;
        _defaultHotkeyBox.Text = HotkeyText.Normalize(_working.DefaultHotkey);
        _defaultHotkeyBox.BackColor = Color.White;
        _defaultHotkeyBox.TextAlign = HorizontalAlignment.Center;
        void CaptureDefaultKey(KeyEventArgs e)
        {
            e.SuppressKeyPress = true;
            if (e.KeyCode == Keys.Escape)
            {
                _defaultHotkeyBox.Text = "";
                return;
            }
            string? combo = HotkeyText.FromKeyEvent(e);
            if (combo != null) _defaultHotkeyBox.Text = combo;
        }
        _defaultHotkeyBox.KeyDown += (_, e) => CaptureDefaultKey(e);
        // PrintScreen은 KeyDown이 안 오는 경우가 있어 KeyUp에서도 받는다.
        _defaultHotkeyBox.KeyUp += (_, e) =>
        {
            if (e.KeyCode == Keys.PrintScreen)
                _defaultHotkeyBox.Text = "PrintScreen";
        };
        var defaultClear = new Button { Text = "해제" };
        defaultClear.Click += (_, _) => _defaultHotkeyBox.Text = "";
        AddRow("기본 단축키", _defaultHotkeyBox, defaultClear, 32);

        var hotkeyTitle = new Label
        {
            Text = "단축키 (칸을 클릭하고 키 조합을 누르세요. Esc를 누르면 해제)",
            Font = new Font(Font, FontStyle.Bold),
            Dock = DockStyle.Fill,
            TextAlign = ContentAlignment.BottomLeft,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.Controls.Add(hotkeyTitle, 0, row);
        layout.SetColumnSpan(hotkeyTitle, 3);
        row++;

        foreach (var mode in CaptureModeInfo.All)
        {
            var box = new TextBox
            {
                ReadOnly = true,
                Text = HotkeyText.Normalize(_working.HotkeyFor(mode)),
                BackColor = Color.White,
                TextAlign = HorizontalAlignment.Center,
            };
            box.KeyDown += (_, e) =>
            {
                e.SuppressKeyPress = true;
                if (e.KeyCode == Keys.Escape)
                {
                    box.Text = "";
                    return;
                }
                string? combo = HotkeyText.FromKeyEvent(e);
                if (combo != null) box.Text = combo;
            };
            _hotkeyBoxes[mode] = box;
            var clear = new Button { Text = "해제" };
            clear.Click += (_, _) => box.Text = "";
            AddRow(CaptureModeInfo.KoreanName(mode), box, clear, 32);
        }

        _statusLabel.ForeColor = Color.FromArgb(183, 28, 28);
        _statusLabel.Dock = DockStyle.Fill;
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 24));
        layout.Controls.Add(_statusLabel, 0, row);
        layout.SetColumnSpan(_statusLabel, 3);
        row++;

        var buttons = new FlowLayoutPanel
        {
            Dock = DockStyle.Fill,
            FlowDirection = FlowDirection.RightToLeft,
            WrapContents = false,
        };
        var saveBtn = new Button { Text = "저장", Width = 84, Height = 34 };
        saveBtn.Click += (_, _) => Save();
        var cancelBtn = new Button { Text = "취소", Width = 84, Height = 34 };
        cancelBtn.Click += (_, _) => Close();
        var updateBtn = new Button { Text = "업데이트 확인", Width = 110, Height = 34 };
        updateBtn.Click += async (_, _) => await Updater.CheckAsync(manual: true);
        var openBtn = new Button { Text = "저장 폴더 열기", Width = 116, Height = 34 };
        openBtn.Click += (_, _) => OpenFolder(_folderBox.Text);
        buttons.Controls.AddRange(new Control[] { saveBtn, cancelBtn, updateBtn, openBtn });
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 44));
        layout.Controls.Add(buttons, 0, row);
        layout.SetColumnSpan(buttons, 3);
        row++;

        var footer = new Label
        {
            Text = "트레이 아이콘 우클릭 메뉴에서도 캡처·설정·업데이트 확인을 할 수 있습니다. " +
                   "다운로드: ai-open.kr/programs",
            ForeColor = Color.DimGray,
            Dock = DockStyle.Fill,
        };
        layout.RowStyles.Add(new RowStyle(SizeType.Absolute, 30));
        layout.Controls.Add(footer, 0, row);
        layout.SetColumnSpan(footer, 3);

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
