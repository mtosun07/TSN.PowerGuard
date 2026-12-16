using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Ipc;
using TSN.PowerGuard.Localization;
using TSN.PowerGuard.Monitoring;
using TSN.PowerGuard.Updates;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// The Settings tab: UPS runtime in minutes, timing presets with non-blocking warnings, general options, manually
    /// triggered SHA-256 verified GitHub updates, and collapsible advanced parameters.
    /// </summary>
    internal sealed partial class SettingsView : UserControl, IDisposable
    {
        public SettingsView(AppSession session, Action openWizard)
        {
            InitializeComponent();
            _session = session;
            _openWizard = openWizard;
            _updates = new UpdateService();
            _advancedEditors = new Dictionary<string, FrameworkElement>(StringComparer.Ordinal);
            InitializeGeneralControls();
            BuildAdvancedEditors();
            Show(session.Settings);
            _session.SettingsChanged += OnSettingsChanged;
            _session.StatusChanged += OnStatusChanged;
            _session.SaveCompleted += OnSaveCompleted;
        }



        private const string _labelKey = "setting.{0}.label";
        private const string _helpKey = "setting.{0}.help";
        private const string _automaticLanguageKey = "lang.auto";
        private const string _normalBrush = "NormalBrush";
        private const string _attentionBrush = "AttentionBrush";
        private const string _alarmBrush = "AlertBrush";
        private const string _helpStyle = "HelpText";
        private const int _secondsPerMinute = 60;
        private const double _numberWidth = 90D;

        private static readonly HashSet<string> _primaryKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            nameof(PowerGuardSettings.Language),
            nameof(PowerGuardSettings.WizardCompleted),
            nameof(PowerGuardSettings.PowerWatcherEnabled),
            nameof(PowerGuardSettings.InternetWatcherEnabled),
            nameof(PowerGuardSettings.InternetSwitchEnabled),
            nameof(PowerGuardSettings.TestMode),
            nameof(PowerGuardSettings.OutageSeconds),
            nameof(PowerGuardSettings.WarningSeconds),
            nameof(PowerGuardSettings.CustomOutageSeconds),
            nameof(PowerGuardSettings.CustomWarningSeconds),
            nameof(PowerGuardSettings.UpsRuntimeSeconds),
            nameof(PowerGuardSettings.BeepEnabled)
        };
        private static readonly char[] _probeSeparators = { ',', ';', ' ' };
        private static readonly Thickness _labelMargin = new Thickness(0D, 6D, 18D, 6D);
        private static readonly Thickness _editorMargin = new Thickness(0D, 4D, 18D, 4D);
        private static readonly Thickness _helpMargin = new Thickness(0D, 6D, 0D, 6D);

        private readonly AppSession _session;
        private readonly Action _openWizard;
        private readonly UpdateService _updates;
        private readonly Dictionary<string, FrameworkElement> _advancedEditors;
        private CancellationTokenSource _updateCancellation;
        private ReleaseAssetInfo _pendingRelease;
        private string _languageBeforeSave;
        private bool _updating;
        private bool _dirty;
        private bool _awaitingSave;
        private int _customOutageSeconds;
        private int _customWarningSeconds;
        private int _recommendedFullCheckSeconds;



        private void InitializeGeneralControls()
        {
            var translator = _session.Translator;
            _languageCombo.SelectedValuePath = nameof(KeyValuePair<string, string>.Key);
            _languageCombo.DisplayMemberPath = nameof(KeyValuePair<string, string>.Value);
            _languageCombo.ItemsSource = new[] { new KeyValuePair<string, string>(PowerGuardSettings.AutomaticLanguage, translator[_automaticLanguageKey]) }.Concat(Translator.GetAvailableLanguages(AppPaths.LanguageDirectory).Select(x => new KeyValuePair<string, string>(x.Code, x.Name))).ToArray();
        }
        private void BuildAdvancedEditors()
        {
            var translator = _session.Translator;
            var definitions = SettingCatalog.All.Where(x => !_primaryKeys.Contains(x.Key)).ToArray();
            for (var row = 0; row < definitions.Length; row++)
            {
                _advancedGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var definition = definitions[row];
                var label = new TextBlock { Text = translator[string.Format(CultureInfo.InvariantCulture, _labelKey, definition.Key)], VerticalAlignment = VerticalAlignment.Center, Margin = _labelMargin };
                FrameworkElement editor = definition.Kind == SettingKind.Toggle ? (FrameworkElement)new CheckBox { VerticalAlignment = VerticalAlignment.Center } : new TextBox { Width = _numberWidth, HorizontalAlignment = HorizontalAlignment.Left, MaxLength = 10 };
                var help = new TextBlock { Text = translator[string.Format(CultureInfo.InvariantCulture, _helpKey, definition.Key)], Style = (Style)FindResource(_helpStyle), VerticalAlignment = VerticalAlignment.Center, Margin = _helpMargin };
                editor.Margin = _editorMargin;
                Grid.SetRow(label, row);
                Grid.SetRow(editor, row);
                Grid.SetRow(help, row);
                Grid.SetColumn(label, 0);
                Grid.SetColumn(editor, 1);
                Grid.SetColumn(help, 2);
                _advancedGrid.Children.Add(label);
                _advancedGrid.Children.Add(editor);
                _advancedGrid.Children.Add(help);
                _advancedEditors.Add(definition.Key, editor);
            }
        }
        private void Show(PowerGuardSettings settings)
        {
            _updating = true;
            try
            {
                _customOutageSeconds = settings.CustomOutageSeconds;
                _customWarningSeconds = settings.CustomWarningSeconds;
                _upsMinutesBox.Text = Math.Max(1, (int)Math.Round(settings.UpsRuntimeSeconds / (double)_secondsPerMinute)).ToString(CultureInfo.InvariantCulture);
                _fastPresetRadio.IsChecked = settings.TimingPreset == TimingPreset.Fast;
                _balancedPresetRadio.IsChecked = settings.TimingPreset == TimingPreset.Balanced;
                _cautiousPresetRadio.IsChecked = settings.TimingPreset == TimingPreset.Cautious;
                _customPresetRadio.IsChecked = settings.TimingPreset == TimingPreset.Custom;
                _outageSecondsBox.Text = settings.OutageSeconds.ToString(CultureInfo.InvariantCulture);
                _warningSecondsBox.Text = settings.WarningSeconds.ToString(CultureInfo.InvariantCulture);
                _languageCombo.SelectedValue = settings.Language;
                _beepCheck.IsChecked = settings.BeepEnabled;
                _testModeCheck.IsChecked = settings.TestMode;
                _probeAddressesBox.Text = string.Join(", ", settings.InternetProbeAddresses);
                foreach (var definition in SettingCatalog.All.Where(x => !_primaryKeys.Contains(x.Key)))
                    WriteEditor(_advancedEditors[definition.Key], definition, settings);
                _dirty = false;
                UpdateDynamicWarnings();
            }
            finally
            {
                _updating = false;
            }
        }
        private PowerGuardSettings CollectSettings()
        {
            var settings = PowerGuardSettings.FromJson(_session.Settings.ToJson());
            settings.Language = (_languageCombo.SelectedValue as string) ?? PowerGuardSettings.AutomaticLanguage;
            settings.BeepEnabled = _beepCheck.IsChecked == true;
            settings.TestMode = _testModeCheck.IsChecked == true;
            if (int.TryParse(_upsMinutesBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes))
                settings.UpsRuntimeSeconds = Math.Max(1, minutes) * _secondsPerMinute;
            foreach (var definition in SettingCatalog.All.Where(x => !_primaryKeys.Contains(x.Key)))
                ReadEditor(_advancedEditors[definition.Key], definition, settings);
            settings.CustomOutageSeconds = _customOutageSeconds;
            settings.CustomWarningSeconds = _customWarningSeconds;
            if (_fastPresetRadio.IsChecked == true)
                settings.TimingPreset = TimingPreset.Fast;
            else if (_balancedPresetRadio.IsChecked == true)
                settings.TimingPreset = TimingPreset.Balanced;
            else if (_cautiousPresetRadio.IsChecked == true)
                settings.TimingPreset = TimingPreset.Cautious;
            else
                settings.TimingPreset = TimingPreset.Custom;
            if (int.TryParse(_outageSecondsBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var outage))
                settings.OutageSeconds = outage;
            if (int.TryParse(_warningSecondsBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var warning))
                settings.WarningSeconds = warning;
            settings.InternetProbeAddresses = (_probeAddressesBox.Text ?? string.Empty).Split(_probeSeparators, StringSplitOptions.RemoveEmptyEntries);
            return settings;
        }
        private void UpdateDynamicWarnings()
        {
            var draft = CollectSettings();
            var fullCheck = SettingsValidator.GetFullCheckSeconds(draft);
            var translator = _session.Translator;
            _recommendedFullCheckSeconds = fullCheck;
            if (draft.PowerWatcherEnabled && draft.OutageSeconds < fullCheck)
            {
                _fullCheckText.Text = "\u25B2 " + translator.Format("save.fullCheckNotice", fullCheck, draft.OutageSeconds);
                _fixFullCheckButton.Content = translator.Format("settings.fixFullCheckBtn", fullCheck);
                _fullCheckBanner.Visibility = Visibility.Visible;
            }
            else
            {
                _fullCheckBanner.Visibility = Visibility.Collapsed;
            }
            var total = (draft.PowerWatcherEnabled ? Math.Max(draft.OutageSeconds, fullCheck) : draft.OutageSeconds) + draft.WarningSeconds + _secondsPerMinute;
            if (draft.PowerWatcherEnabled && total > draft.UpsRuntimeSeconds)
            {
                _upsWarningText.Text = "\u25B2 " + translator.Format("save.upsWarning", total, draft.UpsRuntimeSeconds);
                _upsWarningBanner.Visibility = Visibility.Visible;
            }
            else
            {
                _upsWarningBanner.Visibility = Visibility.Collapsed;
            }
            UpdateInstallButtonAvailability();
        }
        private void UpdateInstallButtonAvailability()
        {
            var status = _session.Status;
            var outageActive = status != null && (status.Alert != AlertKind.None || status.DownSince.HasValue);
            _installUpdateButton.IsEnabled = _pendingRelease != null && !outageActive;
            if (_pendingRelease != null && outageActive)
                ShowUpdateStatus("\u25B2 " + _session.Translator["settings.updateBlockedOutage"], _attentionBrush);
        }
        private void OnPresetRadioChecked(object sender, RoutedEventArgs e)
        {
            if (_updating)
                return;
            _updating = true;
            try
            {
                var preset = _fastPresetRadio.IsChecked == true ? TimingPreset.Fast : _balancedPresetRadio.IsChecked == true ? TimingPreset.Balanced : _cautiousPresetRadio.IsChecked == true ? TimingPreset.Cautious : TimingPreset.Custom;
                if (preset.TryGetTimings(out var outage, out var warning))
                {
                    _outageSecondsBox.Text = outage.ToString(CultureInfo.InvariantCulture);
                    _warningSecondsBox.Text = warning.ToString(CultureInfo.InvariantCulture);
                }
                else
                {
                    _outageSecondsBox.Text = _customOutageSeconds.ToString(CultureInfo.InvariantCulture);
                    _warningSecondsBox.Text = _customWarningSeconds.ToString(CultureInfo.InvariantCulture);
                }
                _dirty = true;
            }
            finally
            {
                _updating = false;
            }
            UpdateDynamicWarnings();
        }
        private void OnTimingNumberChanged(object sender, TextChangedEventArgs e)
        {
            if (_updating)
                return;
            _updating = true;
            try
            {
                if (int.TryParse(_outageSecondsBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var outage))
                    _customOutageSeconds = outage;
                if (int.TryParse(_warningSecondsBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var warning))
                    _customWarningSeconds = warning;
                _fastPresetRadio.IsChecked = false;
                _balancedPresetRadio.IsChecked = false;
                _cautiousPresetRadio.IsChecked = false;
                _customPresetRadio.IsChecked = true;
                _dirty = true;
            }
            finally
            {
                _updating = false;
            }
            UpdateDynamicWarnings();
        }
        private void OnUpsMinutesChanged(object sender, TextChangedEventArgs e)
        {
            if (_updating)
                return;
            _dirty = true;
            UpdateDynamicWarnings();
        }
        private void OnFixFullCheckClick(object sender, RoutedEventArgs e)
        {
            if (_recommendedFullCheckSeconds > 0)
                _outageSecondsBox.Text = _recommendedFullCheckSeconds.ToString(CultureInfo.InvariantCulture);
        }
        private async void OnCheckUpdatesClick(object sender, RoutedEventArgs e)
        {
            _updateCancellation?.Cancel();
            _updateCancellation?.Dispose();
            _updateCancellation = new CancellationTokenSource();
            var token = _updateCancellation.Token;
            var translator = _session.Translator;
            _checkUpdatesButton.IsEnabled = false;
            _installUpdateButton.Visibility = Visibility.Collapsed;
            _releasePageButton.Visibility = Visibility.Collapsed;
            _pendingRelease = null;
            ShowUpdateStatus(translator["settings.updateChecking"], _attentionBrush);
            try
            {
                var result = await _updates.CheckForUpdatesAsync(token).ConfigureAwait(true);
                if (!result.IsValid)
                {
                    ShowUpdateStatus("\u2716 " + translator.Format("settings.updateCheckFailed", "Invalid release metadata"), _alarmBrush);
                }
                else if (result.IsUpToDate)
                {
                    ShowUpdateStatus("\u2713 " + translator.Format("settings.updateUpToDate", ReleaseChecker.FormatVersion(UpdateService.CurrentVersion)), _normalBrush);
                }
                else
                {
                    _pendingRelease = result.Release;
                    var versionText = ReleaseChecker.FormatVersion(result.Release.Version);
                    _installUpdateButton.Content = translator.Format("settings.installUpdateBtn", versionText);
                    _installUpdateButton.Visibility = Visibility.Visible;
                    if (result.Release.ReleasePageUri != null)
                        _releasePageButton.Visibility = Visibility.Visible;
                    ShowUpdateStatus("\u25B2 " + translator.Format("settings.updateAvailable", versionText, result.Release.AssetName), _attentionBrush);
                    UpdateInstallButtonAvailability();
                }
            }
            catch (HttpRequestException ex)
            {
                ShowUpdateStatus("\u2716 " + translator.Format("settings.updateCheckFailed", ex.Message), _alarmBrush);
            }
            catch (TaskCanceledException)
            {
            }
            finally
            {
                _checkUpdatesButton.IsEnabled = true;
            }
        }
        private async void OnInstallUpdateClick(object sender, RoutedEventArgs e)
        {
            if (_pendingRelease == null)
                return;
            var status = _session.Status;
            if (status != null && (status.Alert != AlertKind.None || status.DownSince.HasValue))
            {
                ShowUpdateStatus("\u25B2 " + _session.Translator["settings.updateBlockedOutage"], _attentionBrush);
                return;
            }
            _updateCancellation?.Cancel();
            _updateCancellation?.Dispose();
            _updateCancellation = new CancellationTokenSource();
            var token = _updateCancellation.Token;
            var translator = _session.Translator;
            _checkUpdatesButton.IsEnabled = false;
            _installUpdateButton.IsEnabled = false;
            ShowUpdateStatus(translator.Format("settings.updateDownloading", _pendingRelease.AssetName), _attentionBrush);
            try
            {
                var verified = await UpdateService.DownloadVerifyAndLaunchAsync(_pendingRelease, token).ConfigureAwait(true);
                if (verified)
                    ShowUpdateStatus("\u2713 " + translator["settings.updateVerified"], _normalBrush);
                else
                    ShowUpdateStatus("\u2716 " + translator["settings.updateHashFailed"], _alarmBrush);
            }
            catch (HttpRequestException ex)
            {
                ShowUpdateStatus("\u2716 " + translator.Format("settings.updateCheckFailed", ex.Message), _alarmBrush);
            }
            catch (IOException ex)
            {
                ShowUpdateStatus("\u2716 " + translator.Format("settings.updateCheckFailed", ex.Message), _alarmBrush);
            }
            catch (Win32Exception ex)
            {
                ShowUpdateStatus("\u2716 " + translator.Format("settings.updateCheckFailed", ex.Message), _alarmBrush);
            }
            catch (TaskCanceledException)
            {
            }
            finally
            {
                _checkUpdatesButton.IsEnabled = true;
                UpdateInstallButtonAvailability();
            }
        }
        private void OnOpenReleasePageClick(object sender, RoutedEventArgs e)
        {
            if (_pendingRelease == null || _pendingRelease.ReleasePageUri == null)
                return;
            try
            {
                using (Process.Start(new ProcessStartInfo { FileName = _pendingRelease.ReleasePageUri.AbsoluteUri, UseShellExecute = true }))
                {
                }
            }
            catch (Win32Exception)
            {
            }
        }
        private void OnOpenWizardClick(object sender, RoutedEventArgs e) => _openWizard();
        private void OnSaveClick(object sender, RoutedEventArgs e)
        {
            var settings = CollectSettings();
            _languageBeforeSave = _session.Settings.Language;
            _awaitingSave = true;
            _save.IsEnabled = false;
            if (!_session.Send(IpcMessage.SaveSettings(settings)))
            {
                _awaitingSave = false;
                _save.IsEnabled = true;
                ShowMessage(_session.Translator["status.noService"], _alarmBrush);
            }
        }
        private void OnReloadClick(object sender, RoutedEventArgs e)
        {
            Show(_session.Settings);
            _message.Visibility = Visibility.Collapsed;
        }
        private void OnDefaultsClick(object sender, RoutedEventArgs e)
        {
            var current = CollectSettings();
            var defaults = new PowerGuardSettings
            {
                Language = current.Language,
                WizardCompleted = current.WizardCompleted,
                PowerWatcherEnabled = current.PowerWatcherEnabled,
                InternetWatcherEnabled = current.InternetWatcherEnabled,
                InternetSwitchEnabled = current.InternetSwitchEnabled,
                Devices = current.Devices,
                Networks = current.Networks
            };
            Show(defaults);
            _dirty = true;
            _message.Visibility = Visibility.Collapsed;
        }
        private void OnSettingsChanged(object sender, EventArgs e)
        {
            if (!_dirty && !_awaitingSave)
                Show(_session.Settings);
        }
        private void OnStatusChanged(object sender, EventArgs e) => UpdateInstallButtonAvailability();
        private void OnSaveCompleted(object sender, SaveResultEventArgs e)
        {
            if (!_awaitingSave)
                return;
            _awaitingSave = false;
            _save.IsEnabled = true;
            var translator = _session.Translator;
            if (e.IsSaved)
            {
                _dirty = false;
                var lines = new List<string> { "\u2713 " + translator["save.ok"] };
                foreach (var note in e.Notes)
                    lines.Add("\u25B2 " + translator.Format(note));
                if (!string.Equals(_languageBeforeSave, _session.Settings.Language, StringComparison.OrdinalIgnoreCase))
                    lines.Add(translator["save.languageChanged"]);
                ShowMessage(string.Join(Environment.NewLine, lines), e.Notes.Count > 0 ? _attentionBrush : _normalBrush);
            }
            else
            {
                ShowMessage("\u2716 " + string.Join(Environment.NewLine, e.Errors.Select(x => translator.Format(x))), _alarmBrush);
            }
        }
        private void ShowMessage(string text, string brushKey)
        {
            _message.Text = text;
            _message.Foreground = (Brush)FindResource(brushKey);
            _message.Visibility = Visibility.Visible;
        }
        private void ShowUpdateStatus(string text, string brushKey)
        {
            _updateStatusText.Text = text;
            _updateStatusText.Foreground = (Brush)FindResource(brushKey);
            _updateStatusText.Visibility = Visibility.Visible;
        }

        private static void WriteEditor(FrameworkElement editor, SettingDefinition definition, PowerGuardSettings settings)
        {
            if (editor is CheckBox check)
                check.IsChecked = settings.GetToggle(definition);
            else if (editor is TextBox box)
                box.Text = settings.GetNumber(definition).ToString(CultureInfo.InvariantCulture);
        }
        private static void ReadEditor(FrameworkElement editor, SettingDefinition definition, PowerGuardSettings settings)
        {
            if (editor is CheckBox check)
                settings.SetToggle(definition, check.IsChecked == true);
            else if (editor is TextBox box && int.TryParse(box.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value))
                settings.SetNumber(definition, value);
        }

        public void Detach() => Dispose();
        public void Dispose()
        {
            _session.SettingsChanged -= OnSettingsChanged;
            _session.StatusChanged -= OnStatusChanged;
            _session.SaveCompleted -= OnSaveCompleted;
            _updateCancellation?.Cancel();
            _updateCancellation?.Dispose();
            _updates.Dispose();
        }
    }
}