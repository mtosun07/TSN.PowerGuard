using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Navigation;
using Microsoft.Win32;
using TSN.PowerGuard.Monitoring;
using TSN.PowerGuard.Updates;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// The About tab: the versions of the application and the service, the developer, the source code, the license,
    /// the terms of use, the privacy statement, manually triggered SHA-256 verified GitHub updates, and the details
    /// to copy into a problem report.
    /// </summary>
    internal sealed partial class AboutView : UserControl, IDisposable
    {
        public AboutView(AppSession session)
        {
            InitializeComponent();
            _session = session;
            _updates = new UpdateService();
            var assembly = typeof(AboutView).Assembly;
            _appVersionText.Text = ReleaseChecker.FormatVersion(UpdateService.CurrentVersion);
            _developerRun.Text = assembly.GetCustomAttribute<AssemblyCompanyAttribute>()?.Company ?? string.Empty;
            _licenseText.Text = "MIT · " + (assembly.GetCustomAttribute<AssemblyCopyrightAttribute>()?.Copyright ?? string.Empty);
            ShowServiceVersion();
            _session.SettingsChanged += OnSessionChanged;
            _session.StatusChanged += OnSessionChanged;
        }



        private const string _repositoryAddress = "https://github.com/mtosun07/TSN.PowerGuard";
        private const string _normalBrush = "NormalBrush";
        private const string _attentionBrush = "AttentionBrush";
        private const string _alarmBrush = "AlertBrush";
        private const string _turkishCode = "tr";

        private readonly AppSession _session;
        private readonly UpdateService _updates;
        private CancellationTokenSource _updateCancellation;
        private ReleaseAssetInfo _pendingRelease;
        private VerifiedSetup _verifiedSetup;
        private string _lastUpdateFailure;
        /// <summary>Set from the start of a download until it fails or the setup has ended, also when the window is closed and opened again meanwhile. A second setup must not start beside the first.</summary>
        private static bool _installing;



        private void ShowServiceVersion()
        {
            var serviceVersion = _session.ServiceVersion;
            _serviceVersionText.Text = serviceVersion.Length == 0 ? _session.Translator["about.serviceUnknown"] : serviceVersion;
            _serviceMismatchText.Visibility = serviceVersion.Length != 0 && !string.Equals(serviceVersion, _appVersionText.Text, StringComparison.Ordinal) ? Visibility.Visible : Visibility.Collapsed;
        }
        private bool IsOutageActive()
        {
            var status = _session.Status;
            return status != null && (status.Alert != AlertKind.None || status.DownSince.HasValue);
        }
        private void UpdateInstallButtonAvailability()
        {
            var outageActive = IsOutageActive();
            _installUpdateButton.IsEnabled = !_installing && _pendingRelease != null && !outageActive && _updateTermsAccepted.IsChecked == true;
            if (!_installing && _pendingRelease != null && outageActive)
                ShowUpdateStatus("▲ " + _session.Translator["settings.updateBlockedOutage"], _attentionBrush);
        }
        private void ShowUpdateStatus(string text, string brushKey)
        {
            _updateStatusText.Text = text;
            _updateStatusText.Foreground = (Brush)FindResource(brushKey);
            _updateStatusText.Visibility = Visibility.Visible;
        }
        private void ShowUpdateFailure(Exception exception)
        {
            _lastUpdateFailure = UpdateFailure.Describe(exception);
            var translator = _session.Translator;
            var key = "settings.updateError.other";
            switch (UpdateFailure.Classify(exception))
            {
                case UpdateFailureKind.Connection:
                    key = "settings.updateError.connection";
                    break;
                case UpdateFailureKind.Server:
                    key = "settings.updateError.server";
                    break;
                case UpdateFailureKind.File:
                    key = "settings.updateError.file";
                    break;
                case UpdateFailureKind.ApprovalDeclined:
                    key = "settings.updateError.declined";
                    break;
                case UpdateFailureKind.SetupNotStarted:
                    key = "settings.updateError.notStarted";
                    break;
                case UpdateFailureKind.TimedOut:
                    key = "settings.updateTimedOut";
                    break;
            }
            ShowUpdateStatus("✖ " + translator[key], _alarmBrush);
        }
        private void ShowCopyStatus(string text, string brushKey)
        {
            _copyStatusText.Text = text;
            _copyStatusText.Foreground = (Brush)FindResource(brushKey);
            _copyStatusText.Visibility = Visibility.Visible;
        }
        private string BuildDetails()
        {
            var builder = new StringBuilder();
            builder.AppendLine("TSN PowerGuard " + _appVersionText.Text);
            builder.AppendLine("Service: " + (_session.ServiceVersion.Length == 0 ? "unknown" : _session.ServiceVersion));
            builder.AppendLine("Windows: " + GetWindowsVersion() + (Environment.Is64BitOperatingSystem ? ", 64-bit" : ", 32-bit"));
            builder.AppendLine(".NET Framework release: " + GetRegistryValue(@"SOFTWARE\Microsoft\NET Framework Setup\NDP\v4\Full", "Release"));
            builder.Append("Language: " + _session.Translator.LanguageCode);
            if (_lastUpdateFailure != null)
                builder.AppendLine().Append("Last update error: " + _lastUpdateFailure);
            return builder.ToString();
        }
        private void OnLinkNavigate(object sender, RequestNavigateEventArgs e)
        {
            Open(e.Uri.AbsoluteUri);
            e.Handled = true;
        }
        private bool IsTurkish() => _session.Translator.LanguageCode.StartsWith(_turkishCode, StringComparison.OrdinalIgnoreCase);
        private void OnTermsClick(object sender, RoutedEventArgs e)
        {
            var isTurkish = IsTurkish();
            OpenInstalledOrOnline(isTurkish ? "TERMS.tr.txt" : "TERMS.txt", isTurkish ? "TERMS.tr.md" : "TERMS.md");
        }
        private void OnUpdateTermsChanged(object sender, RoutedEventArgs e) => UpdateInstallButtonAvailability();
        private void OnLicenseClick(object sender, RoutedEventArgs e) => OpenInstalledOrOnline("LICENSE.txt", "LICENSE");
        private void OnIssuesClick(object sender, RoutedEventArgs e) => Open(_repositoryAddress + "/issues");
        private void OnDonateClick(object sender, RoutedEventArgs e) => Open("https://github.com/sponsors/mtosun07");
        private void OnOpenDataFolderClick(object sender, RoutedEventArgs e)
        {
            try
            {
                using (Process.Start("explorer.exe", "\"" + AppPaths.DataDirectory + "\""))
                {
                }
            }
            catch (Win32Exception)
            {
            }
        }
        private void OnCopyInfoClick(object sender, RoutedEventArgs e)
        {
            try
            {
                Clipboard.SetText(BuildDetails());
                ShowCopyStatus("✓ " + _session.Translator["about.copied"], _normalBrush);
            }
            catch (ExternalException)
            {
                ShowCopyStatus("✖ " + _session.Translator["about.copyFailed"], _alarmBrush);
            }
        }
        private void OnCheckUpdatesClick(object sender, RoutedEventArgs e) => CheckForUpdates();
        /// <summary>Looks for a new version, as the button of the update card does.</summary>
        public async void CheckForUpdates()
        {
            if (_installing || !_checkUpdatesButton.IsEnabled || !_session.CanChange)
                return;
            _updateCancellation?.Cancel();
            _updateCancellation?.Dispose();
            _updateCancellation = new CancellationTokenSource();
            var token = _updateCancellation.Token;
            var translator = _session.Translator;
            _checkUpdatesButton.IsEnabled = false;
            _updateTermsPanel.Visibility = Visibility.Collapsed;
            _updateTermsAccepted.IsChecked = false;
            _releasePageButton.Visibility = Visibility.Collapsed;
            _pendingRelease = null;
            ShowUpdateStatus(translator["settings.updateChecking"], _attentionBrush);
            try
            {
                var result = await _updates.CheckForUpdatesAsync(token).ConfigureAwait(true);
                if (!result.IsValid)
                {
                    ShowUpdateStatus("✖ " + translator["settings.updateInvalid"], _alarmBrush);
                }
                else if (result.IsUpToDate)
                {
                    ShowUpdateStatus("✓ " + translator.Format("settings.updateUpToDate", ReleaseChecker.FormatVersion(UpdateService.CurrentVersion)), _normalBrush);
                }
                else
                {
                    _pendingRelease = result.Release;
                    var versionText = ReleaseChecker.FormatVersion(result.Release.Version);
                    _installUpdateButton.Content = translator.Format("settings.installUpdateBtn", versionText);
                    _updateTermsLink.NavigateUri = ReleaseChecker.GetVersionTermsUri(result.Release.Version, IsTurkish());
                    _updateTermsLinkText.Text = translator.Format("settings.updateTermsLink", versionText);
                    _updateTermsAccepted.Content = translator.Format("settings.updateTermsAccept", versionText);
                    _updateTermsPanel.Visibility = Visibility.Visible;
                    if (result.Release.ReleasePageUri != null)
                        _releasePageButton.Visibility = Visibility.Visible;
                    ShowUpdateStatus("▲ " + translator.Format("settings.updateAvailable", versionText, result.Release.AssetName), _attentionBrush);
                    UpdateInstallButtonAvailability();
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception ex) when (UpdateFailure.IsReportable(ex))
            {
                ShowUpdateFailure(ex);
            }
            finally
            {
                _checkUpdatesButton.IsEnabled = true;
            }
        }
        private async void OnInstallUpdateClick(object sender, RoutedEventArgs e)
        {
            if (_installing || _pendingRelease == null || _updateTermsAccepted.IsChecked != true || !_session.CanChange)
                return;
            if (IsOutageActive())
            {
                ShowUpdateStatus("▲ " + _session.Translator["settings.updateBlockedOutage"], _attentionBrush);
                return;
            }
            _updateCancellation?.Cancel();
            _updateCancellation?.Dispose();
            _updateCancellation = new CancellationTokenSource();
            var token = _updateCancellation.Token;
            var translator = _session.Translator;
            _installing = true;
            _checkUpdatesButton.IsEnabled = false;
            _installUpdateButton.IsEnabled = false;
            ShowUpdateStatus(translator.Format("settings.updateDownloading", _pendingRelease.AssetName), _attentionBrush);
            try
            {
                _verifiedSetup?.Dispose();
                _verifiedSetup = null;
                var setup = await UpdateService.DownloadAndVerifyAsync(_pendingRelease, token).ConfigureAwait(true);
                if (setup == null)
                    ShowUpdateStatus("✖ " + translator["settings.updateHashFailed"], _alarmBrush);
                else if (token.IsCancellationRequested || !_session.CanChange || IsOutageActive())
                {
                    setup.Dispose();
                    token.ThrowIfCancellationRequested();
                    ShowUpdateStatus("▲ " + translator["settings.updateBlockedOutage"], _attentionBrush);
                }
                else
                {
                    _verifiedSetup = setup;
                    var setupEnd = setup.Launch();
                    ShowUpdateStatus("✓ " + translator["settings.updateVerified"], _normalBrush);
                    await setupEnd.ConfigureAwait(true);
                }
            }
            catch (OperationCanceledException) when (token.IsCancellationRequested)
            {
            }
            catch (Exception ex) when (UpdateFailure.IsReportable(ex))
            {
                ShowUpdateFailure(ex);
            }
            finally
            {
                _installing = false;
                _checkUpdatesButton.IsEnabled = true;
                UpdateInstallButtonAvailability();
            }
        }
        private void OnOpenReleasePageClick(object sender, RoutedEventArgs e)
        {
            if (_pendingRelease != null && _pendingRelease.ReleasePageUri != null)
                Open(_pendingRelease.ReleasePageUri.AbsoluteUri);
        }
        private void OnSessionChanged(object sender, EventArgs e)
        {
            ShowServiceVersion();
            UpdateInstallButtonAvailability();
        }

        private static void OpenInstalledOrOnline(string installedFile, string repositoryFile)
        {
            var path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, installedFile);
            Open(File.Exists(path) ? path : _repositoryAddress + "/blob/main/" + repositoryFile);
        }
        private static void Open(string target)
        {
            try
            {
                using (Process.Start(new ProcessStartInfo { FileName = target, UseShellExecute = true }))
                {
                }
            }
            catch (Win32Exception)
            {
            }
        }
        private static string GetWindowsVersion()
        {
            var version = Environment.OSVersion.Version;
            const string currentVersionKey = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion";
            var revision = GetRegistryValue(currentVersionKey, "UBR");
            var release = GetRegistryValue(currentVersionKey, "DisplayVersion");
            if (release.Length == 0)
                release = GetRegistryValue(currentVersionKey, "ReleaseId");
            var text = string.Format(CultureInfo.InvariantCulture, "{0}.{1}.{2}", version.Major, version.Minor, version.Build);
            if (revision.Length != 0)
                text += "." + revision;
            if (release.Length != 0)
                text += " (" + release + ")";
            if (Environment.OSVersion.ServicePack.Length != 0)
                text += " " + Environment.OSVersion.ServicePack;
            return text;
        }
        private static string GetRegistryValue(string keyPath, string valueName)
        {
            using (var key = Registry.LocalMachine.OpenSubKey(keyPath))
                return Convert.ToString(key?.GetValue(valueName), CultureInfo.InvariantCulture) ?? string.Empty;
        }

        /// <summary>
        /// Hides what only an administrator can use: the update check, because the setup needs administrator rights,
        /// and the button that opens the data folder.
        /// </summary>
        /// <param name="readOnly"><see langword="true"/> for a user who is not an administrator.</param>
        public void SetReadOnly(bool readOnly)
        {
            var visibility = readOnly ? Visibility.Collapsed : Visibility.Visible;
            _updatesCard.Visibility = visibility;
            _openDataFolderButton.Visibility = visibility;
            if (readOnly)
                _updateCancellation?.Cancel();
        }
        public void Dispose()
        {
            _session.SettingsChanged -= OnSessionChanged;
            _session.StatusChanged -= OnSessionChanged;
            _updateCancellation?.Cancel();
            _updateCancellation?.Dispose();
            _verifiedSetup?.Dispose();
            _updates.Dispose();
        }
    }
}