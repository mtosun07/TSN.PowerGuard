using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading;
using System.Threading.Tasks;
using TSN.PowerGuard.Updates;

namespace TSN.PowerGuard
{
    /// <summary>
    /// GitHub Releases checker and SHA-256-verified installer launcher running in the user's
    /// desktop session. It is used by the About tab and by <see cref="UpdateNotifier"/>; it never downloads anything
    /// unless the user asks for the installation.
    /// </summary>
    internal sealed class UpdateService : IDisposable
    {
        public UpdateService()
        {
            _client = new HttpClient { Timeout = _requestTimeout };
            var version = ReleaseChecker.FormatVersion(CurrentVersion);
            _client.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(_userAgentProduct, version));
            _client.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue(_acceptHeader));
        }



        private static readonly Uri _latestReleaseEndpoint = new Uri("https://api.github.com/repos/mtosun07/TSN.PowerGuard/releases/latest");
        private static readonly TimeSpan _requestTimeout = TimeSpan.FromSeconds(15);
        private static readonly TimeSpan _downloadTimeout = TimeSpan.FromMinutes(3);

        private const string _userAgentProduct = "TSN.PowerGuard";
        private const string _acceptHeader = "application/vnd.github+json";
        private const string _downloadFolderName = "TSN.PowerGuard.Update";
        private const string _silentInstallArguments = "/SP- /SILENT /REOPEN";

        private readonly HttpClient _client;

        public static Version CurrentVersion => NormalizeVersion(typeof(UpdateService).Assembly.GetName().Version);



        private static Version NormalizeVersion(Version version) => version == null ? new Version(2, 0, 0) : new Version(Math.Max(0, version.Major), Math.Max(0, version.Minor), Math.Max(0, version.Build));
        private static void DeleteQuietly(string path)
        {
            try
            {
                if (File.Exists(path))
                    File.Delete(path);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        public async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken)
        {
            var json = await _client.GetStringAsync(_latestReleaseEndpoint).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            if (!ReleaseChecker.TryParseLatestRelease(json, CurrentVersion, out var update, out var isUpToDate))
                return UpdateCheckResult.InvalidMetadata();
            return isUpToDate ? UpdateCheckResult.UpToDate() : UpdateCheckResult.Available(update);
        }
        public void Dispose() => _client.Dispose();

        public static async Task<bool> DownloadVerifyAndLaunchAsync(ReleaseAssetInfo release, CancellationToken cancellationToken)
        {
            if (release == null)
                throw new ArgumentNullException(nameof(release));
            var folder = Path.Combine(Path.GetTempPath(), _downloadFolderName);
            Directory.CreateDirectory(folder);
            var targetPath = Path.Combine(folder, Path.GetFileName(release.AssetName));
            DeleteQuietly(targetPath);
            using (var downloadClient = new HttpClient { Timeout = _downloadTimeout })
            {
                var version = ReleaseChecker.FormatVersion(CurrentVersion);
                downloadClient.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(_userAgentProduct, version));
                using (var response = await downloadClient.GetAsync(release.DownloadUri, HttpCompletionOption.ResponseHeadersRead, cancellationToken).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    using (var source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                    using (var target = File.Create(targetPath))
                        await source.CopyToAsync(target, 81920, cancellationToken).ConfigureAwait(false);
                }
            }
            if (!ReleaseChecker.VerifyFileSha256(targetPath, release.ExpectedSha256))
            {
                DeleteQuietly(targetPath);
                return false;
            }
            using (Process.Start(new ProcessStartInfo { FileName = targetPath, Arguments = _silentInstallArguments, UseShellExecute = true }))
            {
            }
            return true;
        }
    }

    internal sealed class UpdateCheckResult
    {
        private UpdateCheckResult(bool isValid, bool isUpToDate, ReleaseAssetInfo release)
        {
            IsValid = isValid;
            IsUpToDate = isUpToDate;
            Release = release;
        }



        public bool IsValid { get; }
        public bool IsUpToDate { get; }
        public ReleaseAssetInfo Release { get; }



        public static UpdateCheckResult UpToDate() => new UpdateCheckResult(true, true, null);
        public static UpdateCheckResult Available(ReleaseAssetInfo release) => new UpdateCheckResult(true, false, release);
        public static UpdateCheckResult InvalidMetadata() => new UpdateCheckResult(false, false, null);
    }
}