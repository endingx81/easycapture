using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using System.IO;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace EasyCapture;

internal sealed class WindowInfo
{
    public required IntPtr Hwnd { get; init; }
    public required string Title { get; init; }
    public required Rectangle Bounds { get; init; }
}

internal static class CaptureEngine
{
    public static Rectangle VirtualScreen => SystemInformation.VirtualScreen;

    public static Bitmap CaptureRectangle(Rectangle rect)
    {
        if (rect.Width <= 0 || rect.Height <= 0)
            throw new InvalidOperationException("캡처 영역이 비어 있습니다.");
        var bmp = new Bitmap(rect.Width, rect.Height, PixelFormat.Format32bppArgb);
        using var g = Graphics.FromImage(bmp);
        g.CopyFromScreen(rect.Location, Point.Empty, rect.Size, CopyPixelOperation.SourceCopy);
        return bmp;
    }

    public static Bitmap CaptureFullScreen() => CaptureRectangle(VirtualScreen);

    // 창 캡처: PrintWindow(PW_RENDERFULLCONTENT)로 가려진 창도 시도하고,
    // 실패하거나 검게 나오면 화면 영역 복사로 폴백한다.
    public static Bitmap CaptureWindow(IntPtr hwnd)
    {
        if (!Native.TryGetWindowBounds(hwnd, out Rectangle bounds))
            throw new InvalidOperationException("창 위치를 확인할 수 없습니다.");
        bounds.Intersect(VirtualScreen);
        if (bounds.Width <= 0 || bounds.Height <= 0)
            throw new InvalidOperationException("창이 화면 밖에 있습니다.");

        Bitmap? printed = TryPrintWindow(hwnd, bounds);
        if (printed != null) return printed;
        return CaptureRectangle(bounds);
    }

    private static Bitmap? TryPrintWindow(IntPtr hwnd, Rectangle extendedBounds)
    {
        try
        {
            if (!Native.GetWindowRect(hwnd, out Native.RECT wr)) return null;
            Rectangle windowRect = wr.ToRectangle();
            if (windowRect.Width <= 0 || windowRect.Height <= 0) return null;

            using var full = new Bitmap(windowRect.Width, windowRect.Height,
                PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(full))
            {
                IntPtr hdc = g.GetHdc();
                bool ok;
                try { ok = Native.PrintWindow(hwnd, hdc, Native.PW_RENDERFULLCONTENT); }
                finally { g.ReleaseHdc(hdc); }
                if (!ok) return null;
            }
            if (LooksBlank(full)) return null;

            // 그림자 영역을 잘라 extended frame bounds에 맞춘다.
            var crop = new Rectangle(
                extendedBounds.X - windowRect.X,
                extendedBounds.Y - windowRect.Y,
                extendedBounds.Width,
                extendedBounds.Height);
            crop.Intersect(new Rectangle(0, 0, full.Width, full.Height));
            if (crop.Width <= 0 || crop.Height <= 0) return null;
            return full.Clone(crop, PixelFormat.Format32bppArgb);
        }
        catch
        {
            return null;
        }
    }

    // PrintWindow가 실패하면 보통 전부 검거나 전부 투명하게 나온다.
    private static bool LooksBlank(Bitmap bmp)
    {
        int stepX = Math.Max(1, bmp.Width / 32);
        int stepY = Math.Max(1, bmp.Height / 32);
        int sampled = 0, blank = 0;
        for (int y = 0; y < bmp.Height; y += stepY)
        for (int x = 0; x < bmp.Width; x += stepX)
        {
            Color c = bmp.GetPixel(x, y);
            sampled++;
            if (c.A == 0 || (c.R == 0 && c.G == 0 && c.B == 0)) blank++;
        }
        return sampled > 0 && blank > sampled * 0.99;
    }

    // 특정창 선택용: 보이는 최상위 창 목록 (Z-order 순)
    public static List<WindowInfo> EnumerateWindows()
    {
        var result = new List<WindowInfo>();
        int ownPid = Environment.ProcessId;
        Native.EnumWindows((hwnd, _) =>
        {
            try
            {
                if (!Native.IsWindowVisible(hwnd) || Native.IsIconic(hwnd)) return true;
                if (Native.IsCloaked(hwnd)) return true;
                long exStyle = Native.GetWindowLongPtr(hwnd, Native.GWL_EXSTYLE).ToInt64();
                if ((exStyle & Native.WS_EX_TOOLWINDOW) != 0) return true;
                string cls = Native.WindowClass(hwnd);
                if (cls is "Progman" or "WorkerW" or "Shell_TrayWnd" or "Shell_SecondaryTrayWnd")
                    return true;
                Native.GetWindowThreadProcessId(hwnd, out uint pid);
                if (pid == (uint)ownPid) return true;
                if (!Native.TryGetWindowBounds(hwnd, out Rectangle bounds)) return true;
                bounds.Intersect(VirtualScreen);
                if (bounds.Width < 40 || bounds.Height < 40) return true;
                string title = Native.WindowTitle(hwnd);
                if (string.IsNullOrWhiteSpace(title))
                {
                    try { title = Process.GetProcessById((int)pid).ProcessName; }
                    catch { title = cls; }
                }
                result.Add(new WindowInfo { Hwnd = hwnd, Title = title, Bounds = bounds });
            }
            catch { }
            return true;
        }, IntPtr.Zero);
        return result;
    }

    public static string BuildFileName(AppSettings settings, CaptureMode mode, DateTime now)
    {
        string pattern = string.IsNullOrWhiteSpace(settings.FileNamePattern)
            ? "EasyCapture_{yyyyMMdd}_{HHmmss}_{mode}"
            : settings.FileNamePattern;
        string name = pattern.Replace("{mode}", CaptureModeInfo.FileToken(mode),
            StringComparison.OrdinalIgnoreCase);
        name = Regex.Replace(name, @"\{([^}]+)\}", m =>
        {
            try { return now.ToString(m.Groups[1].Value); }
            catch { return m.Value; }
        });
        foreach (char c in Path.GetInvalidFileNameChars())
            name = name.Replace(c, '_');
        name = name.Trim().TrimEnd('.');
        if (name.Length == 0) name = "EasyCapture_" + now.ToString("yyyyMMdd_HHmmss");
        return name;
    }

    // 저장하고 실제 파일 경로를 반환한다. 같은 이름이 있으면 _1, _2를 붙인다.
    public static string Save(Bitmap bmp, AppSettings settings, CaptureMode mode)
    {
        Directory.CreateDirectory(settings.SaveFolder);
        bool jpg = string.Equals(settings.Format, "JPG", StringComparison.OrdinalIgnoreCase);
        string ext = jpg ? ".jpg" : ".png";
        string baseName = BuildFileName(settings, mode, DateTime.Now);
        string path = Path.Combine(settings.SaveFolder, baseName + ext);
        for (int i = 1; File.Exists(path); i++)
            path = Path.Combine(settings.SaveFolder, $"{baseName}_{i}{ext}");

        if (jpg)
        {
            var encoder = GetJpegEncoder();
            using var parms = new EncoderParameters(1);
            parms.Param[0] = new EncoderParameter(Encoder.Quality, 90L);
            bmp.Save(path, encoder, parms);
        }
        else
        {
            bmp.Save(path, ImageFormat.Png);
        }
        return path;
    }

    private static ImageCodecInfo GetJpegEncoder()
    {
        foreach (var codec in ImageCodecInfo.GetImageEncoders())
            if (codec.FormatID == ImageFormat.Jpeg.Guid) return codec;
        throw new InvalidOperationException("JPEG 인코더를 찾을 수 없습니다.");
    }
}
