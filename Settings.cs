using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Microsoft.Win32;

namespace EasyCapture;

internal enum CaptureMode
{
    FullScreen,
    CurrentWindow,
    PickWindow,
    Region,
}

internal static class CaptureModeInfo
{
    public static readonly CaptureMode[] All =
        { CaptureMode.FullScreen, CaptureMode.CurrentWindow, CaptureMode.PickWindow, CaptureMode.Region };

    public static string Key(CaptureMode mode) => mode switch
    {
        CaptureMode.FullScreen => "fullScreen",
        CaptureMode.CurrentWindow => "currentWindow",
        CaptureMode.PickWindow => "pickWindow",
        _ => "region",
    };

    public static string KoreanName(CaptureMode mode) => mode switch
    {
        CaptureMode.FullScreen => "전체화면",
        CaptureMode.CurrentWindow => "현재창",
        CaptureMode.PickWindow => "특정창",
        _ => "구역설정",
    };

    public static string FileToken(CaptureMode mode) => mode switch
    {
        CaptureMode.FullScreen => "full",
        CaptureMode.CurrentWindow => "window",
        CaptureMode.PickWindow => "pick",
        _ => "region",
    };

    public static string DefaultHotkey(CaptureMode mode) => mode switch
    {
        CaptureMode.FullScreen => "Ctrl+Alt+1",
        CaptureMode.CurrentWindow => "Ctrl+Alt+2",
        CaptureMode.PickWindow => "Ctrl+Alt+3",
        _ => "Ctrl+Alt+4",
    };
}

internal sealed class AppSettings
{
    public string SaveFolder { get; set; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "EasyCapture");
    public string Format { get; set; } = "PNG"; // PNG | JPG
    public string FileNamePattern { get; set; } = "EasyCapture_{yyyyMMdd}_{HHmmss}_{mode}";
    public bool CopyToClipboard { get; set; } = true;
    public bool ShowNotification { get; set; } = true;
    public bool StartWithWindows { get; set; }
    public bool AutoCheckUpdate { get; set; }
    public Dictionary<string, string> Hotkeys { get; set; } = new();
    // 기본 캡처: 체크(라디오) 버튼으로 고른 방식 + 기본 단축키(기본 PrintScreen)
    public string DefaultMode { get; set; } = CaptureModeInfo.Key(CaptureMode.FullScreen);
    public string DefaultHotkey { get; set; } = "PrintScreen";

    public CaptureMode GetDefaultMode()
    {
        foreach (var mode in CaptureModeInfo.All)
            if (string.Equals(CaptureModeInfo.Key(mode), DefaultMode,
                    StringComparison.OrdinalIgnoreCase))
                return mode;
        return CaptureMode.FullScreen;
    }

    public string HotkeyFor(CaptureMode mode)
    {
        string key = CaptureModeInfo.Key(mode);
        return Hotkeys.TryGetValue(key, out string? v) && v != null
            ? v
            : CaptureModeInfo.DefaultHotkey(mode);
    }

    public void SetHotkey(CaptureMode mode, string value) =>
        Hotkeys[CaptureModeInfo.Key(mode)] = value ?? "";

    public AppSettings Clone() => new()
    {
        SaveFolder = SaveFolder,
        Format = Format,
        FileNamePattern = FileNamePattern,
        CopyToClipboard = CopyToClipboard,
        ShowNotification = ShowNotification,
        StartWithWindows = StartWithWindows,
        AutoCheckUpdate = AutoCheckUpdate,
        Hotkeys = new Dictionary<string, string>(Hotkeys),
        DefaultMode = DefaultMode,
        DefaultHotkey = DefaultHotkey,
    };
}

internal static class SettingsStore
{
    public static string SettingsDir => Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "EasyCapture");
    public static string SettingsPath => Path.Combine(SettingsDir, "settings.json");

    private static readonly JsonSerializerOptions JsonOptions = new() { WriteIndented = true };

    public static AppSettings Load()
    {
        try
        {
            if (File.Exists(SettingsPath))
            {
                var loaded = JsonSerializer.Deserialize<AppSettings>(
                    File.ReadAllText(SettingsPath), JsonOptions);
                if (loaded != null)
                {
                    loaded.Hotkeys ??= new Dictionary<string, string>();
                    if (string.IsNullOrWhiteSpace(loaded.SaveFolder))
                        loaded.SaveFolder = new AppSettings().SaveFolder;
                    if (string.IsNullOrWhiteSpace(loaded.FileNamePattern))
                        loaded.FileNamePattern = new AppSettings().FileNamePattern;
                    if (!string.Equals(loaded.Format, "JPG", StringComparison.OrdinalIgnoreCase))
                        loaded.Format = "PNG";
                    return loaded;
                }
            }
        }
        catch
        {
            // 깨진 설정 파일이면 기본값으로 시작한다.
        }
        return new AppSettings();
    }

    public static void Save(AppSettings settings)
    {
        Directory.CreateDirectory(SettingsDir);
        string tmp = SettingsPath + ".tmp";
        File.WriteAllText(tmp, JsonSerializer.Serialize(settings, JsonOptions));
        File.Move(tmp, SettingsPath, overwrite: true);
    }
}

// 시작프로그램 등록: HKCU Run 키 (사용자 범위 설치와 일관, 관리자 권한 불필요)
internal static class StartupRegistration
{
    private const string RunKey = @"Software\Microsoft\Windows\CurrentVersion\Run";
    private const string ValueName = "EasyCapture";

    public static string CommandLine =>
        $"\"{Environment.ProcessPath}\" --tray";

    public static bool IsRegistered()
    {
        using var key = Registry.CurrentUser.OpenSubKey(RunKey);
        return key?.GetValue(ValueName) is string s && s.Length > 0;
    }

    public static void Set(bool enabled)
    {
        using var key = Registry.CurrentUser.CreateSubKey(RunKey);
        if (enabled)
            key.SetValue(ValueName, CommandLine);
        else
            key.DeleteValue(ValueName, throwOnMissingValue: false);
    }

    // 설치 경로가 바뀌었으면 등록된 명령을 현재 exe 경로로 갱신한다.
    public static void RefreshIfRegistered()
    {
        try
        {
            if (IsRegistered()) Set(true);
        }
        catch { }
    }
}
