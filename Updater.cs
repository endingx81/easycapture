using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace EasyCapture;

// ai-open.kr/programs/versions.json 의 easycapture 항목으로 업데이트 확인.
// 수동 확인이 기본이고, 자동 확인을 켜도 설치 전에는 항상 물어본다.
internal static class Updater
{
    private const string VersionsUrl = "https://ai-open.kr/programs/versions.json";

    public static string CurrentVersion =>
        Assembly.GetExecutingAssembly().GetName().Version?.ToString(3) ?? "1.0.2";

    public static async Task CheckAsync(bool manual)
    {
        try
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
            string json = await http.GetStringAsync(VersionsUrl);
            using var doc = JsonDocument.Parse(json);
            var entry = doc.RootElement.GetProperty("programs").GetProperty("easycapture");
            string latest = entry.GetProperty("version").GetString() ?? "";
            if (!IsNewer(latest, CurrentVersion))
            {
                if (manual)
                    MessageBox.Show($"최신 버전입니다. (v{CurrentVersion})",
                        "EasyCapture 업데이트", MessageBoxButtons.OK, MessageBoxIcon.Information);
                return;
            }

            string url = entry.GetProperty("setup_url").GetString()!;
            string sha = entry.GetProperty("setup_sha256").GetString()!;
            if (MessageBox.Show(
                    $"새 버전 v{latest}이 있습니다. 지금 업데이트할까요?\n(현재 v{CurrentVersion})",
                    "EasyCapture 업데이트", MessageBoxButtons.YesNo,
                    MessageBoxIcon.Question) != DialogResult.Yes)
                return;

            byte[] data = await http.GetByteArrayAsync(url);
            string hash = Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();
            if (!string.Equals(hash, sha, StringComparison.OrdinalIgnoreCase))
            {
                MessageBox.Show("다운로드 파일 해시가 맞지 않아 업데이트를 중단했습니다.",
                    "EasyCapture 업데이트", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                return;
            }
            string setupPath = Path.Combine(Path.GetTempPath(),
                $"EasyCapture_v{latest}_Setup.exe");
            await File.WriteAllBytesAsync(setupPath, data);
            // easyinstall 설치기가 이 프로세스가 끝나길 기다렸다가 덮어쓴다.
            Process.Start(new ProcessStartInfo(setupPath,
                $"--update --wait-pid {Environment.ProcessId}")
            { UseShellExecute = true });
            Application.Exit();
        }
        catch (Exception ex)
        {
            if (manual)
                MessageBox.Show($"업데이트 확인에 실패했습니다.\n{ex.Message}",
                    "EasyCapture 업데이트", MessageBoxButtons.OK, MessageBoxIcon.Warning);
        }
    }

    private static bool IsNewer(string latest, string current)
    {
        static int[] Parts(string v) =>
            Array.ConvertAll(v.Split('.'), p => int.TryParse(p, out int n) ? n : 0);
        var a = Parts(latest);
        var b = Parts(current);
        for (int i = 0; i < Math.Max(a.Length, b.Length); i++)
        {
            int x = i < a.Length ? a[i] : 0;
            int y = i < b.Length ? b[i] : 0;
            if (x != y) return x > y;
        }
        return false;
    }
}
