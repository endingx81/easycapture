using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EasyCapture;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        // 설치기(easyinstall)가 설치 막바지에 "--register"로, 제거기가
        // "--unregister"로 이 exe를 백그라운드 실행한다. 여기서 처리하지
        // 않으면 일반 실행으로 떨어져 설치 완료 전에 설정 창·트레이가
        // 먼저 뜬다. 창 없이 등록 상태만 맞추고 즉시 종료한다.
        // (단일 인스턴스 뮤텍스보다 먼저 처리해야 실행 중인 인스턴스에
        //  "설정 창 열기" 신호도 보내지 않는다.)
        if (args.Any(a => a.Equals("--register", StringComparison.OrdinalIgnoreCase)))
        {
            StartupRegistration.RefreshIfRegistered();
            return 0;
        }
        if (args.Any(a => a.Equals("--unregister", StringComparison.OrdinalIgnoreCase)))
        {
            try { StartupRegistration.Set(false); } catch { }
            return 0;
        }

        Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
        Application.EnableVisualStyles();
        Application.SetCompatibleTextRenderingDefault(false);

        if (args.Any(a => a.Equals("--selftest", StringComparison.OrdinalIgnoreCase)))
        {
            int idx = Array.FindIndex(args,
                a => a.Equals("--selftest", StringComparison.OrdinalIgnoreCase));
            return SelfTest.Run(args.Skip(idx).ToArray());
        }

        // 단발 캡처: --capture-full / --capture-window (스크립트·검증용)
        string? once = args.FirstOrDefault(a =>
            a.StartsWith("--capture-", StringComparison.OrdinalIgnoreCase));
        if (once != null)
            return CaptureOnce(once);

        bool trayOnly = args.Any(a => a.Equals("--tray", StringComparison.OrdinalIgnoreCase));

        using var mutex = new Mutex(initiallyOwned: true,
            @"Local\EasyCapture.SingleInstance", out bool isFirst);
        if (!isFirst)
        {
            // 이미 실행 중이면 그쪽 설정 창을 연다.
            try
            {
                using var signal = EventWaitHandle.OpenExisting(
                    @"Local\EasyCapture.ShowSettings");
                signal.Set();
            }
            catch { }
            return 0;
        }

        var settings = SettingsStore.Load();
        StartupRegistration.RefreshIfRegistered();
        // 설정 파일의 시작프로그램 값과 실제 레지스트리를 맞춘다.
        settings.StartWithWindows = StartupRegistration.IsRegistered();

        using var context = new TrayContext(settings, openSettingsOnStart: !trayOnly);
        Application.Run(context);
        return 0;
    }

    private static int CaptureOnce(string arg)
    {
        try
        {
            var settings = SettingsStore.Load();
            CaptureMode mode = arg.ToLowerInvariant() switch
            {
                "--capture-window" => CaptureMode.CurrentWindow,
                _ => CaptureMode.FullScreen,
            };
            using Bitmap bmp = mode == CaptureMode.CurrentWindow
                ? CaptureEngine.CaptureWindow(Native.GetForegroundWindow())
                : CaptureEngine.CaptureFullScreen();
            string path = CaptureEngine.Save(bmp, settings, mode);
            Console.WriteLine(path);
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.Message);
            return 1;
        }
    }
}

internal sealed class TrayContext : ApplicationContext
{
    private AppSettings _settings;
    private readonly NotifyIcon _tray;
    private readonly HotkeyWindow _hotkeyWindow;
    private readonly Dictionary<CaptureMode, ToolStripMenuItem> _captureItems = new();
    private readonly Dictionary<CaptureMode, ToolStripMenuItem> _defaultModeItems = new();
    private ToolStripMenuItem? _defaultCaptureItem;
    private ToolStripMenuItem? _clipboardItem;
    private ToolStripMenuItem? _startupItem;
    private ToolStripMenuItem? _autoUpdateItem;
    private IntPtr _keyboardHook;
    private Native.LowLevelKeyboardProc? _hookProc; // GC 방지용 참조 유지
    private SettingsForm? _settingsForm;
    private string? _lastSavedPath;
    private bool _capturing;
    private readonly EventWaitHandle _showSettingsSignal;
    private readonly Thread _signalThread;
    private volatile bool _exiting;

    public TrayContext(AppSettings settings, bool openSettingsOnStart)
    {
        _settings = settings;
        _hotkeyWindow = new HotkeyWindow(OnHotkey);

        _tray = new NotifyIcon
        {
            Icon = LoadAppIcon(),
            Text = "EasyCapture",
            Visible = true,
            ContextMenuStrip = BuildMenu(),
        };
        _tray.DoubleClick += (_, _) => OpenSettings();
        _tray.BalloonTipClicked += (_, _) =>
        {
            if (_lastSavedPath != null && File.Exists(_lastSavedPath))
            {
                try
                {
                    Process.Start(new ProcessStartInfo("explorer.exe",
                        $"/select,\"{_lastSavedPath}\"") { UseShellExecute = true });
                }
                catch { SettingsForm.OpenFolder(_settings.SaveFolder); }
            }
        };

        var conflicts = RegisterHotkeys();
        if (conflicts.Count > 0)
            ShowBalloon("단축키 충돌",
                "등록 실패: " + string.Join(", ", conflicts) +
                "\n설정에서 다른 조합으로 바꿔주세요.", ToolTipIcon.Warning);

        // 두 번째 실행이 보내는 "설정 창 열기" 신호 수신
        _showSettingsSignal = new EventWaitHandle(false, EventResetMode.AutoReset,
            @"Local\EasyCapture.ShowSettings");
        _signalThread = new Thread(() =>
        {
            while (!_exiting)
            {
                if (_showSettingsSignal.WaitOne(500))
                {
                    if (_exiting) break;
                    _hotkeyWindow.BeginInvoke(new Action(OpenSettings));
                }
            }
        }) { IsBackground = true, Name = "EasyCaptureSignal" };
        _signalThread.Start();

        if (openSettingsOnStart)
            _hotkeyWindow.BeginInvoke(new Action(OpenSettings));

        if (_settings.AutoCheckUpdate)
        {
            _ = Task.Run(async () =>
            {
                await Task.Delay(3000);
                if (!_exiting)
                    _hotkeyWindow.BeginInvoke(new Action(
                        async () => await Updater.CheckAsync(manual: false)));
            });
        }
    }

    private static Icon LoadAppIcon()
    {
        try
        {
            var icon = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
            if (icon != null) return icon;
        }
        catch { }
        return SystemIcons.Application;
    }

    private ContextMenuStrip BuildMenu()
    {
        var menu = new ContextMenuStrip
        {
            BackColor = Color.White,
            ForeColor = PanelTheme.Text,
            Font = new Font("Segoe UI", 9.5f),
            Renderer = new ToolStripProfessionalRenderer(new MenuColors()),
        };
        // 기본 캡처 (체크된 방식 + 기본 단축키)
        _defaultCaptureItem = new ToolStripMenuItem();
        _defaultCaptureItem.Click += (_, _) => CaptureWithDelay(_settings.GetDefaultMode());
        menu.Items.Add(_defaultCaptureItem);
        var defaultModeMenu = new ToolStripMenuItem("기본 캡처 방식");
        foreach (var mode in CaptureModeInfo.All)
        {
            var captured = mode;
            var item = new ToolStripMenuItem(CaptureModeInfo.KoreanName(mode))
            {
                CheckOnClick = false, // 체크 표시는 RefreshMenuText가 라디오처럼 관리
            };
            item.Click += (_, _) =>
            {
                _settings.DefaultMode = CaptureModeInfo.Key(captured);
                SaveSettingsQuietly();
                RefreshMenuText();
            };
            _defaultModeItems[mode] = item;
            defaultModeMenu.DropDownItems.Add(item);
        }
        menu.Items.Add(defaultModeMenu);
        menu.Items.Add(new ToolStripSeparator());
        foreach (var mode in CaptureModeInfo.All)
        {
            var item = new ToolStripMenuItem();
            var captured = mode;
            item.Click += (_, _) => CaptureWithDelay(captured);
            _captureItems[mode] = item;
            menu.Items.Add(item);
        }
        menu.Items.Add(new ToolStripSeparator());
        var openFolder = new ToolStripMenuItem("저장 폴더 열기");
        openFolder.Click += (_, _) => SettingsForm.OpenFolder(_settings.SaveFolder);
        menu.Items.Add(openFolder);
        var settingsItem = new ToolStripMenuItem("설정");
        settingsItem.Click += (_, _) => OpenSettings();
        menu.Items.Add(settingsItem);
        var updateItem = new ToolStripMenuItem("업데이트 확인");
        updateItem.Click += async (_, _) => await Updater.CheckAsync(manual: true);
        menu.Items.Add(updateItem);
        menu.Items.Add(new ToolStripSeparator());
        // 켜기/끄기 옵션은 체크 표시로 보여준다.
        _clipboardItem = new ToolStripMenuItem("캡처 후 클립보드 복사");
        _clipboardItem.Click += (_, _) =>
        {
            _settings.CopyToClipboard = !_settings.CopyToClipboard;
            SaveSettingsQuietly();
            RefreshMenuText();
        };
        menu.Items.Add(_clipboardItem);
        _startupItem = new ToolStripMenuItem("윈도우 시작 시 자동 실행");
        _startupItem.Click += (_, _) =>
        {
            bool next = !StartupRegistration.IsRegistered();
            try { StartupRegistration.Set(next); } catch { }
            _settings.StartWithWindows = StartupRegistration.IsRegistered();
            SaveSettingsQuietly();
            RefreshMenuText();
        };
        menu.Items.Add(_startupItem);
        _autoUpdateItem = new ToolStripMenuItem("업데이트 자동 확인");
        _autoUpdateItem.Click += (_, _) =>
        {
            _settings.AutoCheckUpdate = !_settings.AutoCheckUpdate;
            SaveSettingsQuietly();
            RefreshMenuText();
        };
        menu.Items.Add(_autoUpdateItem);
        menu.Items.Add(new ToolStripSeparator());
        var exitItem = new ToolStripMenuItem("종료");
        exitItem.Click += (_, _) => ExitApp();
        menu.Items.Add(exitItem);
        RefreshMenuText();
        return menu;
    }

    private void SaveSettingsQuietly()
    {
        try { SettingsStore.Save(_settings); } catch { }
    }

    private void RefreshMenuText()
    {
        var defaultMode = _settings.GetDefaultMode();
        string defaultHk = HotkeyText.Normalize(_settings.DefaultHotkey);
        if (_defaultCaptureItem != null)
            _defaultCaptureItem.Text = defaultHk.Length > 0
                ? $"기본 캡처: {CaptureModeInfo.KoreanName(defaultMode)}  ({defaultHk})"
                : $"기본 캡처: {CaptureModeInfo.KoreanName(defaultMode)}";
        foreach (var mode in CaptureModeInfo.All)
        {
            if (_defaultModeItems.TryGetValue(mode, out var dm))
                dm.Checked = mode == defaultMode;
            string hk = HotkeyText.Normalize(_settings.HotkeyFor(mode));
            _captureItems[mode].Text = hk.Length > 0
                ? $"{CaptureModeInfo.KoreanName(mode)} 캡처  ({hk})"
                : $"{CaptureModeInfo.KoreanName(mode)} 캡처";
        }
        if (_clipboardItem != null) _clipboardItem.Checked = _settings.CopyToClipboard;
        if (_startupItem != null) _startupItem.Checked = StartupRegistration.IsRegistered();
        if (_autoUpdateItem != null) _autoUpdateItem.Checked = _settings.AutoCheckUpdate;
    }

    private List<string> RegisterHotkeys()
    {
        var conflicts = new List<string>();
        foreach (var mode in CaptureModeInfo.All)
        {
            int id = 0xEC00 + (int)mode;
            Native.UnregisterHotKey(_hotkeyWindow.Handle, id);
            string text = _settings.HotkeyFor(mode);
            if (string.IsNullOrWhiteSpace(text)) continue;
            if (!HotkeyText.TryParse(text, out var spec)
                || !Native.RegisterHotKey(_hotkeyWindow.Handle, id,
                    spec.Modifiers | HotkeySpec.MOD_NOREPEAT, spec.VirtualKey))
            {
                conflicts.Add($"{CaptureModeInfo.KoreanName(mode)} {HotkeyText.Normalize(text)}");
            }
        }

        // 기본 캡처 단축키: PrintScreen 단독이면 저수준 후크로 가로채
        // Windows 캡처 도구보다 먼저 실행하고, 다른 조합이면 RegisterHotKey 사용.
        const int defaultId = 0xEC10;
        Native.UnregisterHotKey(_hotkeyWindow.Handle, defaultId);
        RemoveKeyboardHook();
        string defaultText = _settings.DefaultHotkey;
        if (!string.IsNullOrWhiteSpace(defaultText))
        {
            if (IsPlainPrintScreen(defaultText))
            {
                if (!InstallKeyboardHook())
                    conflicts.Add($"기본 캡처 {HotkeyText.Normalize(defaultText)}");
            }
            else if (!HotkeyText.TryParse(defaultText, out var spec)
                || !Native.RegisterHotKey(_hotkeyWindow.Handle, defaultId,
                    spec.Modifiers | HotkeySpec.MOD_NOREPEAT, spec.VirtualKey))
            {
                conflicts.Add($"기본 캡처 {HotkeyText.Normalize(defaultText)}");
            }
        }
        return conflicts;
    }

    private static bool IsPlainPrintScreen(string text) =>
        HotkeyText.TryParse(text, out var spec)
        && spec.Modifiers == 0
        && spec.VirtualKey == Native.VK_SNAPSHOT;

    private bool InstallKeyboardHook()
    {
        _hookProc = KeyboardHookProc;
        _keyboardHook = Native.SetWindowsHookEx(Native.WH_KEYBOARD_LL, _hookProc,
            Native.GetModuleHandle(null), 0);
        return _keyboardHook != IntPtr.Zero;
    }

    private void RemoveKeyboardHook()
    {
        if (_keyboardHook != IntPtr.Zero)
        {
            Native.UnhookWindowsHookEx(_keyboardHook);
            _keyboardHook = IntPtr.Zero;
        }
        _hookProc = null;
    }

    private IntPtr KeyboardHookProc(int nCode, IntPtr wParam, IntPtr lParam)
    {
        if (nCode >= 0
            && (wParam.ToInt32() == Native.WM_KEYDOWN
                || wParam.ToInt32() == Native.WM_SYSKEYDOWN))
        {
            var data = System.Runtime.InteropServices.Marshal
                .PtrToStructure<Native.KBDLLHOOKSTRUCT>(lParam);
            if (data.vkCode == Native.VK_SNAPSHOT
                && IsPlainPrintScreen(_settings.DefaultHotkey))
            {
                // 후크 안에서 캡처하면 안 되므로 UI 스레드로 넘기고 키는 삼킨다.
                _hotkeyWindow.BeginInvoke(new Action(
                    () => Capture(_settings.GetDefaultMode())));
                return (IntPtr)1;
            }
        }
        return Native.CallNextHookEx(_keyboardHook, nCode, wParam, lParam);
    }

    private void OnHotkey(int id)
    {
        if (id == 0xEC10)
        {
            Capture(_settings.GetDefaultMode());
            return;
        }
        int modeIndex = id - 0xEC00;
        if (modeIndex < 0 || modeIndex >= CaptureModeInfo.All.Length) return;
        Capture(CaptureModeInfo.All[modeIndex]);
    }

    // 트레이 메뉴에서 캡처하면 메뉴가 화면에 남지 않게 잠깐 기다린다.
    private void CaptureWithDelay(CaptureMode mode)
    {
        var timer = new System.Windows.Forms.Timer { Interval = 250 };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            timer.Dispose();
            Capture(mode);
        };
        timer.Start();
    }

    private void Capture(CaptureMode mode)
    {
        if (_capturing) return;
        _capturing = true;
        try
        {
            Bitmap? bmp = null;
            try
            {
                switch (mode)
                {
                    case CaptureMode.FullScreen:
                        bmp = CaptureEngine.CaptureFullScreen();
                        break;
                    case CaptureMode.CurrentWindow:
                    {
                        IntPtr fg = Native.GetForegroundWindow();
                        if (fg == IntPtr.Zero)
                            throw new InvalidOperationException("현재 창을 찾을 수 없습니다.");
                        bmp = CaptureEngine.CaptureWindow(fg);
                        break;
                    }
                    case CaptureMode.Region:
                    {
                        var bounds = CaptureEngine.VirtualScreen;
                        using var shot = CaptureEngine.CaptureRectangle(bounds);
                        using var overlay = new OverlayForm(mode, shot, bounds);
                        if (overlay.ShowDialog() != DialogResult.OK) return;
                        var rect = overlay.SelectedScreenRectangle;
                        bmp = shot.Clone(new Rectangle(
                            rect.X - bounds.X, rect.Y - bounds.Y,
                            rect.Width, rect.Height), shot.PixelFormat);
                        break;
                    }
                    case CaptureMode.PickWindow:
                    {
                        var windows = CaptureEngine.EnumerateWindows();
                        if (windows.Count == 0)
                        {
                            ShowBalloon("EasyCapture", "캡처할 창이 없습니다.",
                                ToolTipIcon.Warning);
                            return;
                        }
                        var bounds = CaptureEngine.VirtualScreen;
                        using var shot = CaptureEngine.CaptureRectangle(bounds);
                        using var overlay = new OverlayForm(mode, shot, bounds, windows);
                        if (overlay.ShowDialog() != DialogResult.OK
                            || overlay.PickedWindow == null) return;
                        bmp = CaptureEngine.CaptureWindow(overlay.PickedWindow.Hwnd);
                        break;
                    }
                }

                if (bmp == null) return;
                string path = CaptureEngine.Save(bmp, _settings, mode);
                _lastSavedPath = path;
                if (_settings.CopyToClipboard)
                {
                    try { Clipboard.SetImage(bmp); } catch { }
                }
                if (_settings.ShowNotification)
                    ShowBalloon("캡처 저장됨", Path.GetFileName(path), ToolTipIcon.Info);
            }
            finally
            {
                bmp?.Dispose();
            }
        }
        catch (Exception ex)
        {
            ShowBalloon("캡처 실패", ex.Message, ToolTipIcon.Error);
        }
        finally
        {
            _capturing = false;
        }
    }

    private void ShowBalloon(string title, string text, ToolTipIcon icon)
    {
        try { _tray.ShowBalloonTip(3000, title, text, icon); } catch { }
    }

    private void OpenSettings()
    {
        if (_settingsForm is { IsDisposed: false })
        {
            if (_settingsForm.WindowState == FormWindowState.Minimized)
                _settingsForm.WindowState = FormWindowState.Normal;
            _settingsForm.Activate();
            _settingsForm.BringToFront();
            return;
        }
        _settingsForm = new SettingsForm(_settings, OnSettingsSaved);
        _settingsForm.FormClosed += (_, _) => _settingsForm = null;
        _settingsForm.Show();
        _settingsForm.Activate();
    }

    private void OnSettingsSaved(AppSettings saved)
    {
        _settings = saved;
        RefreshMenuText();
        var conflicts = RegisterHotkeys();
        if (conflicts.Count > 0)
            ShowBalloon("단축키 충돌",
                "등록 실패: " + string.Join(", ", conflicts) +
                "\n설정에서 다른 조합으로 바꿔주세요.", ToolTipIcon.Warning);
        else
            ShowBalloon("EasyCapture", "설정이 저장됐습니다.", ToolTipIcon.Info);
    }

    private void ExitApp()
    {
        _exiting = true;
        _tray.Visible = false;
        ExitThread();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _exiting = true;
            RemoveKeyboardHook();
            _tray.Dispose();
            _hotkeyWindow.Dispose();
            _showSettingsSignal.Dispose();
        }
        base.Dispose(disposing);
    }

    // WM_HOTKEY 수신용 숨은 창 (표시하지 않지만 핸들은 만들어 둔다)
    private sealed class HotkeyWindow : Form
    {
        private readonly Action<int> _onHotkey;
        private const int WM_HOTKEY = 0x0312;

        public HotkeyWindow(Action<int> onHotkey)
        {
            _onHotkey = onHotkey;
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            Size = new Size(1, 1);
            _ = Handle; // 핸들 강제 생성 (BeginInvoke/WM_HOTKEY 수신용)
        }

        protected override void SetVisibleCore(bool value) =>
            base.SetVisibleCore(false);

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_HOTKEY)
                _onHotkey(m.WParam.ToInt32());
            base.WndProc(ref m);
        }
    }
}
