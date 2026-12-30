using System.Diagnostics;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace BleDebugger;

internal static class AppUpdate
{
    private const string Repo = "WuJaw/BleDebugger";
    private const string AssetName = "BleDebugger.exe";
    internal const string ReleasePage = "https://github.com/" + Repo + "/releases/latest";
    private static readonly HttpClient Client = new() { Timeout = TimeSpan.FromSeconds(15) };

    internal sealed record Release(Version Version, string Tag, string Notes, long Size, byte[] Digest, bool PageOnly = false);

    static AppUpdate()
    {
        Client.DefaultRequestHeaders.UserAgent.ParseAdd($"BleDebugger/{Program.AppVersion}");
    }

    internal static async Task<Release> CheckAsync()
    {
        using var response = await Client.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest");
        if ((int)response.StatusCode == 429 ||
            (int)response.StatusCode == 403 &&
            (response.Headers.RetryAfter != null ||
             response.Headers.TryGetValues("X-RateLimit-Remaining", out var remaining) && remaining.Contains("0") ||
             (await response.Content.ReadAsStringAsync()).Contains("rate limit", StringComparison.OrdinalIgnoreCase)))
        {
            using var page = await Client.GetAsync(ReleasePage, HttpCompletionOption.ResponseHeadersRead);
            var actual = page.RequestMessage?.RequestUri;
            var prefix = $"/{Repo}/releases/tag/";
            if (page.IsSuccessStatusCode && actual?.Scheme == Uri.UriSchemeHttps && actual.Host == "github.com"
                && actual.AbsolutePath.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                var pageTag = Uri.UnescapeDataString(actual.AbsolutePath[prefix.Length..]);
                if (Version.TryParse(pageTag.TrimStart('v', 'V'), out var pageVersion))
                    return new Release(pageVersion, pageTag, "", 0, null, PageOnly: true);
            }
            throw new InvalidOperationException("GitHub 更新查询暂时受限，请稍后重试或访问项目的 Releases 页面。");
        }
        response.EnsureSuccessStatusCode();
        using var doc = JsonDocument.Parse(await response.Content.ReadAsByteArrayAsync());
        var root = doc.RootElement;
        var tag = root.GetProperty("tag_name").GetString();
        if (tag == null || !Version.TryParse(tag.TrimStart('v', 'V'), out var version))
            throw new InvalidDataException("GitHub 发布版本号格式有误。");

        var notes = root.TryGetProperty("body", out var body) ? body.GetString() ?? "" : "";
        if (notes.Length > 1500) notes = notes[..1500] + "…";
        foreach (var asset in root.GetProperty("assets").EnumerateArray())
        {
            if (asset.GetProperty("name").GetString() != AssetName) continue;
            var size = asset.GetProperty("size").GetInt64();
            var digest = asset.TryGetProperty("digest", out var value) ? value.GetString() : null;
            byte[] checksum = null;
            if (digest?.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase) == true
                && digest.Length == 71)
            {
                try { checksum = Convert.FromHexString(digest[7..]); }
                catch (FormatException) { }
            }
            return new Release(version, tag, notes, size, checksum);
        }
        return new Release(version, tag, notes, 0, null);
    }

    internal static async Task<string> DownloadAsync(Release release)
    {
        if (release.Size <= 0 || release.Digest == null)
            throw new InvalidDataException("发布缺少 GUI 附件或 SHA-256 摘要。请从 GitHub Releases 查看附件。");

        var executable = Environment.ProcessPath;
        if (!string.Equals(Path.GetFileName(executable), AssetName, StringComparison.OrdinalIgnoreCase))
            throw new InvalidOperationException($"请使用 {AssetName} 执行原地更新。");

        var stage = Path.Combine(Path.GetDirectoryName(executable), $".ble-update-{Guid.NewGuid():N}.tmp");
        var url = $"https://github.com/{Repo}/releases/download/{Uri.EscapeDataString(release.Tag)}/{AssetName}";
        using var timeout = new CancellationTokenSource(TimeSpan.FromMinutes(5));
        try
        {
            using var response = await Client.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, timeout.Token)
                .ConfigureAwait(false);
            response.EnsureSuccessStatusCode();
            await using var source = await response.Content.ReadAsStreamAsync(timeout.Token).ConfigureAwait(false);
            await using var output = new FileStream(stage, FileMode.CreateNew, FileAccess.Write, FileShare.None,
                bufferSize: 65536, useAsync: true);
            using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            var buffer = new byte[65536];
            long total = 0;
            int count;
            while ((count = await source.ReadAsync(buffer.AsMemory(), timeout.Token).ConfigureAwait(false)) != 0)
            {
                total += count;
                if (total > release.Size) throw new InvalidDataException("下载大小超过发布附件记录。");
                hash.AppendData(buffer, 0, count);
                await output.WriteAsync(buffer.AsMemory(0, count), timeout.Token).ConfigureAwait(false);
            }
            if (total != release.Size || !CryptographicOperations.FixedTimeEquals(hash.GetHashAndReset(), release.Digest))
                throw new InvalidDataException("下载校验失败。");
            return stage;
        }
        catch
        {
            TryDelete(stage);
            throw;
        }
    }

    internal static void RestartWith(string stage)
    {
        string exe = Environment.ProcessPath;
        string backup = exe + $".{Guid.NewGuid():N}.bak";
        static string Quote(string path) => "'" + path.Replace("'", "''") + "'";
        var script = $$"""
            $ErrorActionPreference = 'Stop'
            $exe = {{Quote(exe)}}
            $stage = {{Quote(stage)}}
            $backup = {{Quote(backup)}}
            try {
                $oldProcess = Get-Process -Id {{Environment.ProcessId}} -ErrorAction SilentlyContinue
                if ($oldProcess -and !$oldProcess.WaitForExit(30000)) { throw 'BleDebugger did not exit' }
                [IO.File]::Replace($stage, $exe, $backup)
                try {
                    Start-Process -FilePath $exe -WorkingDirectory ([IO.Path]::GetDirectoryName($exe))
                } catch {
                    [IO.File]::Replace($backup, $exe, $null)
                    throw
                }
                Remove-Item -LiteralPath $backup -ErrorAction SilentlyContinue
            } catch {
                try { Add-Content -LiteralPath ($exe + '.update.log') -Value $_.Exception.Message } catch { }
                Remove-Item -LiteralPath $stage -ErrorAction SilentlyContinue
            }
            """;
        var encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(script));
        var shell = Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");
        using var helper = Process.Start(new ProcessStartInfo(shell, $"-NoProfile -NonInteractive -EncodedCommand {encoded}")
        {
            UseShellExecute = false,
            CreateNoWindow = true
        }) ?? throw new InvalidOperationException("无法启动更新程序。");
    }

    internal static void TryDelete(string path)
    {
        if (path == null) return;
        try { File.Delete(path); }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
