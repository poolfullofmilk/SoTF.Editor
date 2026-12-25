using System.Diagnostics;
using System.Security.Cryptography;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using NLog;
using SoTF.Editor.Data.Helpers;
using SoTF.Editor.Data.ViewModels;

namespace SoTF.Editor.Services.Integration;

public static class Updater
{
    private const string ExecutableName = "SoTF.Editor_";
    private const string ExecutablePrefix = ExecutableName + "v";
    private const string AfterUpdateArgument = "--after-update";

    private static readonly Logger s_logger = LogManager.GetCurrentClassLogger();

    private static readonly HttpClient s_checkClient = new(
        new HttpClientHandler { AllowAutoRedirect = false }
    )
    {
        Timeout = TimeSpan.FromSeconds(10),
    };
    private static readonly HttpClient s_downloadClient = new()
    {
        Timeout = TimeSpan.FromMinutes(5),
    };
    private static readonly TimeSpan s_previousExitWait = TimeSpan.FromSeconds(15);
    private static readonly TimeSpan s_stallTimeout = TimeSpan.FromMinutes(1);

    public static async Task<ReleaseInfo?> CheckAsync()
    {
        try
        {
            using var response = await s_checkClient.GetAsync(
                AppInfo.LatestReleaseUrl,
                HttpCompletionOption.ResponseHeadersRead
            );
            var location = response.Headers.Location?.ToString() ?? string.Empty;
            var tag = location[(location.LastIndexOf('/') + 1)..];

            return Version.TryParse(tag.TrimStart('v', 'V'), out var latest)
                ? new ReleaseInfo(tag, latest)
                : null;
        }
        catch (Exception exception)
            when (exception is HttpRequestException or TaskCanceledException)
        {
            return null;
        }
    }

    public static async Task<List<string>> NotesAsync(string tag)
    {
        try
        {
            if (AppInfo.Commit is not { } commit)
            {
                var body = (await GetJsonAsync(AppInfo.ReleaseApiUrl + tag))["body"];
                return NotesOf(body?.ToString().Split('\n'));
            }

            var comparison = await GetJsonAsync($"{AppInfo.CompareApiUrl}{commit}...{tag}");

            return NotesOf(
                comparison["commits"]
                    ?.Reverse()
                    .Select(entry => entry["commit"]?["message"]?.ToString().Split('\n')[0])
            );
        }
        catch (Exception exception)
            when (exception is HttpRequestException or TaskCanceledException or JsonReaderException)
        {
            return [];
        }
    }

    private static List<string> NotesOf(IEnumerable<string?>? lines) =>
        [
            .. (lines ?? [])
                .OfType<string>()
                .Select(line => line.Trim().TrimStart('-', '*').Trim())
                .Where(line => line.Length > 0)
                .Distinct(),
        ];

    private static async Task<JObject> GetJsonAsync(string url)
    {
        using var request = new HttpRequestMessage(HttpMethod.Get, url);
        request.Headers.UserAgent.ParseAdd(AppInfo.DisplayName.Replace(' ', '.'));
        using var response = await s_checkClient.SendAsync(request);
        response.EnsureSuccessStatusCode();
        return JObject.Parse(await response.Content.ReadAsStringAsync());
    }

    private static string ExecutableOf(string tag) => $"{ExecutableName}{tag}.exe";

    public static bool CanInstall =>
        AppInfo.SandboxRoot == null
        && Path.GetFileName(Environment.ProcessPath)
            ?.StartsWith(ExecutablePrefix, StringComparison.OrdinalIgnoreCase) == true;

    public static Task<string> DownloadAsync(
        ReleaseInfo release,
        IProgress<(long Received, long Total)> progress
    )
    {
        return Task.Run(() => DownloadOnPoolAsync(release, progress));
    }

    private static async Task<string> DownloadOnPoolAsync(
        ReleaseInfo release,
        IProgress<(long Received, long Total)> progress
    )
    {
        var started = Stopwatch.StartNew();
        var targetPath = Path.Combine(
            Path.GetDirectoryName(Environment.ProcessPath)!,
            ExecutableOf(release.Tag)
        );
        var partialPath = $"{targetPath}.{Guid.NewGuid():N}.download";
        var expectedDigest = await ExpectedDigestAsync(release.Tag);

        using var stall = new CancellationTokenSource(s_stallTimeout);
        try
        {
            using var response = await s_downloadClient.GetAsync(
                $"{AppInfo.RepositoryUrl}/releases/download/{release.Tag}/{ExecutableOf(release.Tag)}",
                HttpCompletionOption.ResponseHeadersRead,
                stall.Token
            );
            response.EnsureSuccessStatusCode();
            await using (
                var file = new FileStream(
                    partialPath,
                    FileMode.CreateNew,
                    FileAccess.Write,
                    FileShare.None,
                    81920,
                    FileOptions.Asynchronous
                )
            )
            {
                var total = response.Content.Headers.ContentLength ?? 0;
                await using var download = await response.Content.ReadAsStreamAsync(stall.Token);
                var buffer = new byte[81920];
                long received = 0;
                int read;
                while ((read = await download.ReadAsync(buffer, stall.Token)) > 0)
                {
                    await file.WriteAsync(buffer.AsMemory(0, read), stall.Token);
                    stall.CancelAfter(s_stallTimeout);
                    received += read;
                    progress.Report((received, total));
                }
            }

            await using (var downloaded = File.OpenRead(partialPath))
            {
                var digest = Convert.ToHexStringLower(await SHA256.HashDataAsync(downloaded));
                if (digest != expectedDigest)
                {
                    throw new InvalidDataException($"Checksum Mismatch For {release.Tag}");
                }
            }

            File.Move(partialPath, targetPath, overwrite: true);
            s_logger.Info(
                $"Downloaded Update Tag={release.Tag}, Seconds={started.Elapsed.TotalSeconds:0.0}, Path={targetPath}"
            );
            return targetPath;
        }
        catch
        {
            File.Delete(partialPath);
            throw;
        }
    }

    private static async Task<string> ExpectedDigestAsync(string tag)
    {
        string? digest;
        try
        {
            digest = (await GetJsonAsync(AppInfo.ReleaseApiUrl + tag))["assets"]
                ?.FirstOrDefault(asset => asset["name"]?.ToString() == ExecutableOf(tag))
                ?["digest"]?.ToString();
        }
        catch (JsonReaderException exception)
        {
            throw new InvalidDataException($"Unreadable Release Details For {tag}", exception);
        }

        const string prefix = "sha256:";
        return digest?.StartsWith(prefix, StringComparison.Ordinal) == true
            ? digest[prefix.Length..].ToLowerInvariant()
            : throw new InvalidDataException($"Release {tag} Lists No Checksum");
    }

    public static void Launch(string executablePath)
    {
        s_logger.Info($"Started Update Path={executablePath}");
        Process.Start(
            new ProcessStartInfo(executablePath, $"{AfterUpdateArgument} {Environment.ProcessId}")
            {
                UseShellExecute = false,
            }
        );
    }

    public static void FinishPreviousVersion(string[] arguments)
    {
        var index = Array.IndexOf(arguments, AfterUpdateArgument);
        if (
            AppInfo.SandboxRoot != null
            || index < 0
            || index + 1 >= arguments.Length
            || !int.TryParse(arguments[index + 1], out var processId)
        )
        {
            return;
        }

        try
        {
            using var previous = Process.GetProcessById(processId);
            if (!previous.WaitForExit(s_previousExitWait))
            {
                s_logger.Warn($"Found Previous Version Still Running Process={processId}");
                return;
            }
        }
        catch (ArgumentException) { }

        var oldPaths = Directory
            .EnumerateFiles(
                Path.GetDirectoryName(Environment.ProcessPath)!,
                $"{ExecutablePrefix}*.exe"
            )
            .Where(path =>
                !string.Equals(path, Environment.ProcessPath, StringComparison.OrdinalIgnoreCase)
            );
        foreach (var oldPath in oldPaths)
        {
            try
            {
                File.Delete(oldPath);
            }
            catch (Exception exception)
                when (exception is IOException or UnauthorizedAccessException) { }
        }
    }
}
