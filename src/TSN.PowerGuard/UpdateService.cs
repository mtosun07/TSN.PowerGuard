using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using TSN.PowerGuard.Updates;

namespace TSN.PowerGuard
{
    /// <summary>
    /// GitHub Releases checker and launcher of verified installers, running in the user's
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
        private static readonly Version _firstVersionWithTls12 = new Version(6, 2);

        private const string _frameworkProtocolsSwitch = "Switch.System.Net.DontEnableSystemDefaultTlsVersions";
        private const string _userAgentProduct = "TSN.PowerGuard";
        private const string _acceptHeader = "application/vnd.github+json";
        private const string _downloadFolderName = "TSN.PowerGuard.Update";
        private const int _maximumSignatureBytes = 16 * 1024;

        private readonly HttpClient _client;

        public static Version CurrentVersion => NormalizeVersion(typeof(UpdateService).Assembly.GetName().Version);



        private static Version NormalizeVersion(Version version) => version == null ? new Version(2, 0, 0) : new Version(Math.Max(0, version.Major), Math.Max(0, version.Minor), Math.Max(0, version.Build));
        private static void DeleteFolderQuietly(string path)
        {
            try
            {
                if (Directory.Exists(path))
                    Directory.Delete(path, true);
            }
            catch (IOException)
            {
            }
            catch (UnauthorizedAccessException)
            {
            }
        }

        /// <summary>Lets the .NET Framework choose the TLS versions on Windows 7, which supports TLS 1.2 but does not offer it by default; GitHub accepts nothing older. Later versions of Windows choose themselves. It must be called before the first connection is made.</summary>
        public static void PrepareConnections()
        {
            if (Environment.OSVersion.Version < _firstVersionWithTls12)
                AppContext.SetSwitch(_frameworkProtocolsSwitch, true);
        }
        public async Task<UpdateCheckResult> CheckForUpdatesAsync(CancellationToken cancellationToken)
        {
            var json = Encoding.UTF8.GetString(await _client.GetByteArrayAsync(_latestReleaseEndpoint).ConfigureAwait(false));
            cancellationToken.ThrowIfCancellationRequested();
            if (!ReleaseChecker.TryParseLatestRelease(json, CurrentVersion, out var update, out var isUpToDate))
                return UpdateCheckResult.InvalidMetadata();
            return isUpToDate ? UpdateCheckResult.UpToDate() : UpdateCheckResult.Available(update);
        }
        public void Dispose() => _client.Dispose();

        /// <summary>Verifies the signature file of a release, downloads the setup file into a new folder and compares it with the signed SHA-256 digest.</summary>
        /// <returns>The verified setup file, locked against changes until it is disposed; <see langword="null"/> if the signature is not valid or the digest does not match.</returns>
        /// <exception cref="TimeoutException">The download did not finish in time.</exception>
        public static async Task<VerifiedSetup> DownloadAndVerifyAsync(ReleaseAssetInfo release, CancellationToken cancellationToken)
        {
            if (release == null)
                throw new ArgumentNullException(nameof(release));
            var root = Path.Combine(Path.GetTempPath(), _downloadFolderName);
            DeleteFolderQuietly(root);
            var folder = Path.Combine(root, Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            var targetPath = Path.Combine(folder, Path.GetFileName(release.AssetName));
            string sha256;
            using (var deadline = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken))
            using (var downloadClient = new HttpClient { Timeout = Timeout.InfiniteTimeSpan, MaxResponseContentBufferSize = _maximumSignatureBytes })
            {
                deadline.CancelAfter(_downloadTimeout);
                var version = ReleaseChecker.FormatVersion(CurrentVersion);
                downloadClient.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue(_userAgentProduct, version));
                try
                {
                    using (var response = await downloadClient.GetAsync(release.SignatureUri, deadline.Token).ConfigureAwait(false))
                    {
                        response.EnsureSuccessStatusCode();
                        if (!ReleaseSignature.TryVerify(Encoding.UTF8.GetString(await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false)), release.Version, release.AssetName, out sha256))
                            return null;
                    }
                    using (var response = await downloadClient.GetAsync(release.DownloadUri, HttpCompletionOption.ResponseHeadersRead, deadline.Token).ConfigureAwait(false))
                    using (deadline.Token.Register(response.Dispose))
                    {
                        response.EnsureSuccessStatusCode();
                        using (var source = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using (var target = File.Create(targetPath))
                            await source.CopyToAsync(target, 81920, deadline.Token).ConfigureAwait(false);
                    }
                }
                catch (Exception ex) when (deadline.IsCancellationRequested && (ex is OperationCanceledException || ex is ObjectDisposedException || ex is IOException || ex is HttpRequestException || ex is WebException))
                {
                    cancellationToken.ThrowIfCancellationRequested();
                    throw new TimeoutException(null, ex);
                }
            }
            var content = new FileStream(targetPath, FileMode.Open, FileAccess.Read, FileShare.Read);
            if (ReleaseChecker.VerifySha256(content, sha256))
                return new VerifiedSetup(content);
            content.Dispose();
            DeleteFolderQuietly(folder);
            return null;
        }
    }

    /// <summary>
    /// A setup file that was verified with the signature of the developer. The file is kept open for reading, so that no other program can
    /// change or replace it between the verification and the start of the setup. It is started from the path that Windows reports for the
    /// open file, because a folder on the path it was opened with could be a link that is changed meanwhile; the folders on the reported path
    /// cannot be renamed while the file is open.
    /// </summary>
    internal sealed class VerifiedSetup : IDisposable
    {
        public VerifiedSetup(FileStream content)
        {
            _content = content;
        }



        private const string _silentInstallArguments = "/SP- /SILENT /REOPEN";
        private const string _devicePrefix = @"\\?\";
        private const string _deviceNetworkPrefix = @"\\?\UNC\";
        private const string _networkPrefix = @"\\";
        private const int _maximumPathLength = 32768;

        private readonly FileStream _content;



        private string GetFinalPath()
        {
            var buffer = new char[_maximumPathLength];
            var length = NativeMethods.GetFinalPathNameByHandle(_content.SafeFileHandle, buffer, _maximumPathLength, 0);
            if (length == 0 || length >= _maximumPathLength)
                throw new Win32Exception();
            var path = new string(buffer, 0, (int)length);
            return path.StartsWith(_deviceNetworkPrefix, StringComparison.OrdinalIgnoreCase) ? _networkPrefix + path.Substring(_deviceNetworkPrefix.Length) : path.StartsWith(_devicePrefix, StringComparison.Ordinal) ? path.Substring(_devicePrefix.Length) : path;
        }

        /// <summary>Starts the setup. It closes the application when it replaces the files.</summary>
        /// <returns>A task that ends when the setup has ended, or at once if Windows does not let this program wait for it.</returns>
        public Task Launch()
        {
            var process = Process.Start(new ProcessStartInfo { FileName = GetFinalPath(), Arguments = _silentInstallArguments, UseShellExecute = true });
            return process == null ? Task.CompletedTask : Task.Run(() =>
            {
                using (process)
                    try
                    {
                        process.WaitForExit();
                    }
                    catch (Win32Exception)
                    {
                    }
            });
        }
        public void Dispose() => _content.Dispose();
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