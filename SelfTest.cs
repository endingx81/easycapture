using System;
using System.Drawing;
using System.IO;
using System.Windows.Forms;
using Microsoft.Win32;

namespace EasyCapture;

// --selftest [출력폴더]: 화면/설정/단축키/시작프로그램 등록 경로를 무인 검증한다.
// 결과는 콘솔과 <출력폴더>\selftest.log 에 남기고, 핵심 항목 실패 시 종료코드 1.
internal static class SelfTest
{
    public static int Run(string[] args)
    {
        string outDir = args.Length > 1 && !args[1].StartsWith("--")
            ? args[1]
            : Path.Combine(Path.GetTempPath(), "EasyCaptureSelfTest");
        Directory.CreateDirectory(outDir);
        string logPath = Path.Combine(outDir, "selftest.log");
        int failures = 0;

        void Log(string line)
        {
            Console.WriteLine(line);
            File.AppendAllText(logPath, line + Environment.NewLine);
        }
        void Check(string name, bool ok, string detail = "")
        {
            Log($"{(ok ? "PASS" : "FAIL")} {name}{(detail.Length > 0 ? " - " + detail : "")}");
            if (!ok) failures++;
        }

        File.WriteAllText(logPath, "");
        Log($"EasyCapture selftest v{Updater.CurrentVersion} out={outDir}");

        // 1) 설정 저장/로드 왕복 (실제 설정 파일은 건드리지 않고 직렬화만 검증)
        try
        {
            var s = new AppSettings { SaveFolder = outDir, Format = "JPG" };
            s.SetHotkey(CaptureMode.Region, "Ctrl+Shift+F9");
            s.DefaultMode = CaptureModeInfo.Key(CaptureMode.Region);
            string json = System.Text.Json.JsonSerializer.Serialize(s);
            var back = System.Text.Json.JsonSerializer.Deserialize<AppSettings>(json)!;
            Check("settings-roundtrip",
                back.SaveFolder == outDir && back.Format == "JPG"
                && back.HotkeyFor(CaptureMode.Region) == "Ctrl+Shift+F9"
                && back.HotkeyFor(CaptureMode.FullScreen) == "Ctrl+Alt+1"
                && back.GetDefaultMode() == CaptureMode.Region
                && back.DefaultHotkey == "PrintScreen"
                && !new AppSettings().ShowNotification);
        }
        catch (Exception ex) { Check("settings-roundtrip", false, ex.Message); }

        // 2) 단축키 파싱
        Check("hotkey-parse",
            HotkeyText.TryParse("Ctrl+Alt+1", out var spec)
            && spec.VirtualKey == (uint)Keys.D1
            && HotkeyText.Normalize("alt+ctrl+1") == "Ctrl+Alt+1"
            && HotkeyText.TryParse("PrintScreen", out var psSpec)
            && psSpec.VirtualKey == Native.VK_SNAPSHOT && psSpec.Modifiers == 0
            && !HotkeyText.TryParse("F9", out _));

        // 3) 전체화면 캡처 + PNG 유효성
        try
        {
            var settings = new AppSettings { SaveFolder = outDir, Format = "PNG" };
            using var bmp = CaptureEngine.CaptureFullScreen();
            string path = CaptureEngine.Save(bmp, settings, CaptureMode.FullScreen);
            byte[] head = File.ReadAllBytes(path);
            bool pngSig = head.Length > 8
                && head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47;
            Check("capture-fullscreen", pngSig && bmp.Width > 0 && bmp.Height > 0,
                $"{bmp.Width}x{bmp.Height} {path} {head.Length} bytes");
        }
        catch (Exception ex) { Check("capture-fullscreen", false, ex.Message); }

        // 4) 현재창 캡처 (대화형 세션이 아니면 포그라운드 창이 없을 수 있어 SKIP 허용)
        try
        {
            IntPtr fg = Native.GetForegroundWindow();
            if (fg == IntPtr.Zero)
            {
                Log("SKIP capture-current-window - no foreground window (non-interactive session)");
            }
            else
            {
                using var bmp = CaptureEngine.CaptureWindow(fg);
                string path = Path.Combine(outDir, "selftest-window.png");
                bmp.Save(path, System.Drawing.Imaging.ImageFormat.Png);
                Check("capture-current-window", bmp.Width > 0 && File.Exists(path),
                    $"{bmp.Width}x{bmp.Height} {Native.WindowTitle(fg)}");
            }
        }
        catch (Exception ex) { Check("capture-current-window", false, ex.Message); }

        // 5) 창 목록 열거 (특정창 선택 경로)
        try
        {
            var windows = CaptureEngine.EnumerateWindows();
            Log($"INFO enumerate-windows count={windows.Count}");
            foreach (var w in windows.GetRange(0, Math.Min(5, windows.Count)))
                Log($"INFO window {w.Bounds.Width}x{w.Bounds.Height} {w.Title}");
            Check("enumerate-windows", true);
        }
        catch (Exception ex) { Check("enumerate-windows", false, ex.Message); }

        // 6) 전역 단축키 등록 가능 여부 (임시 조합 등록 후 해제)
        try
        {
            using var form = new Form { ShowInTaskbar = false };
            _ = form.Handle;
            bool ok = Native.RegisterHotKey(form.Handle, 0xE001,
                HotkeySpec.MOD_CONTROL | HotkeySpec.MOD_ALT | HotkeySpec.MOD_NOREPEAT,
                (uint)Keys.F12);
            if (ok) Native.UnregisterHotKey(form.Handle, 0xE001);
            // 다른 프로그램이 이미 쓰고 있으면 실패할 수 있어 정보로만 남긴다.
            Log($"INFO hotkey-register Ctrl+Alt+F12 {(ok ? "ok" : "conflict")}");
            Check("hotkey-register-path", true);
        }
        catch (Exception ex) { Check("hotkey-register-path", false, ex.Message); }

        // 7) 시작프로그램 Run 키 쓰기/삭제 경로 (테스트 이름 사용, 실제 등록은 안 건드림)
        try
        {
            const string testName = "EasyCaptureSelfTest";
            using (var key = Registry.CurrentUser.CreateSubKey(
                       @"Software\Microsoft\Windows\CurrentVersion\Run"))
            {
                key.SetValue(testName, StartupRegistration.CommandLine);
                bool written = key.GetValue(testName) is string;
                key.DeleteValue(testName, throwOnMissingValue: false);
                Check("startup-registry", written && key.GetValue(testName) == null,
                    $"registered={StartupRegistration.IsRegistered()}");
            }
        }
        catch (Exception ex) { Check("startup-registry", false, ex.Message); }

        Log(failures == 0 ? "SELFTEST OK" : $"SELFTEST FAILED failures={failures}");
        return failures == 0 ? 0 : 1;
    }
}
