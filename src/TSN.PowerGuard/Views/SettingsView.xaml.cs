using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Localization;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// The Settings tab: UPS runtime in minutes, timing presets with non-blocking warnings, general options and
    /// collapsible advanced parameters.
    /// </summary>
    internal sealed partial class SettingsView : UserControl, IEditorView, IDisposable
    {
        public SettingsView(AppSession session, Action openWizard)
        {
            InitializeComponent();
            _session = session;
            _openWizard = openWizard;
            _advancedEditors = new Dictionary<string, FrameworkElement>(StringComparer.Ordinal);
            InitializeGeneralControls();
            BuildAdvancedEditors();
            Show(session.Settings);
            _session.SettingsChanged += OnSettingsChanged;
            _session.SaveCompleted += OnSaveCompleted;
        }



        private const string _labelKey = "setting.{0}.label";
        private const string _helpKey = "setting.{0}.help";
        private const string _automaticLanguageKey = "lang.auto";
        private const string _updateCheckOptionKey = "setting.UpdateCheck.{0}";
        private const string _normalBrush = "NormalBrush";
        private const string _attentionBrush = "AttentionBrush";
        private const string _alarmBrush = "AlertBrush";
        private const string _helpStyle = "HelpText";
        private const string _invalidNumberKey = "settings.invalidNumber";
        private const string _upsRuntimeNameKey = "settings.upsRuntimeName";
        private const int _secondsPerMinute = 60;
        private const int _maximumMinutes = int.MaxValue / _secondsPerMinute;
        private const double _numberWidth = 90D;

        private static readonly HashSet<string> _primaryKeys = new HashSet<string>(StringComparer.Ordinal)
        {
            nameof(PowerGuardSettings.Language),
            nameof(PowerGuardSettings.UpdateCheck),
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
        private static readonly Thickness _editorMargin = new Thickness(18D, 0D, 0D, 0D);
        private static readonly Thickness _rowMargin = new Thickness(0D, 0D, 0D, 12D);

        private readonly AppSession _session;
        private readonly Action _openWizard;
        private readonly Dictionary<string, FrameworkElement> _advancedEditors;
        private Choice<string>[] _languages;
        private string _languageBeforeSave;
        private string _shownUpsMinutes;
        private int _shownUpsSeconds;
        private bool _updating;
        private bool _dirty;
        private bool _awaitingSave;
        private int _customOutageSeconds;
        private int _customWarningSeconds;
        private int _recommendedFullCheckSeconds;
        private string _shownValues = string.Empty;
        private string _sentValues = string.Empty;

        /// <inheritdoc/>
        public bool HasUnsavedChanges => !_awaitingSave && (_dirty || !string.Equals(_shownValues, GetEditorValues(), StringComparison.Ordinal));



        private void InitializeGeneralControls()
        {
            var translator = _session.Translator;
            _languages = new[] { new Choice<string>(PowerGuardSettings.AutomaticLanguage, translator[_automaticLanguageKey]) }.Concat(Translator.GetAvailableLanguages(AppPaths.LanguageDirectory).Select(x => new Choice<string>(x.Code, x.Name))).ToArray();
            _languageCombo.SelectedValuePath = nameof(Choice<string>.Key);
            _languageCombo.DisplayMemberPath = nameof(Choice<string>.Value);
            _updateCheckCombo.SelectedValuePath = nameof(Choice<UpdateCheck>.Key);
            _updateCheckCombo.DisplayMemberPath = nameof(Choice<UpdateCheck>.Value);
            _updateCheckCombo.ItemsSource = new[] { UpdateCheck.EveryStart, UpdateCheck.Weekly, UpdateCheck.Off }.Select(x => new Choice<UpdateCheck>(x, translator[string.Format(CultureInfo.InvariantCulture, _updateCheckOptionKey, x)])).ToArray();
        }
        private void BuildAdvancedEditors()
        {
            var translator = _session.Translator;
            foreach (var definition in SettingCatalog.All.Where(x => !_primaryKeys.Contains(x.Key)))
            {
                var label = translator[string.Format(CultureInfo.InvariantCulture, _labelKey, definition.Key)];
                var editor = definition.Kind == SettingKind.Toggle ? (FrameworkElement)new CheckBox() : new TextBox { Width = _numberWidth, MaxLength = 10 };
                editor.VerticalAlignment = VerticalAlignment.Top;
                editor.Margin = _editorMargin;
                AutomationProperties.SetName(editor, label);
                DockPanel.SetDock(editor, Dock.Right);
                var texts = new StackPanel();
                texts.Children.Add(new TextBlock { Text = label, TextWrapping = TextWrapping.Wrap });
                texts.Children.Add(new TextBlock { Text = translator[string.Format(CultureInfo.InvariantCulture, _helpKey, definition.Key)], Style = (Style)FindResource(_helpStyle) });
                var row = new DockPanel { Margin = _rowMargin };
                row.Children.Add(editor);
                row.Children.Add(texts);
                _advancedPanel.Children.Add(row);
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
                _shownUpsSeconds = settings.UpsRuntimeSeconds;
                _shownUpsMinutes = Math.Max(1, _shownUpsSeconds / _secondsPerMinute).ToString(CultureInfo.InvariantCulture);
                _upsMinutesBox.Text = _shownUpsMinutes;
                _fastPresetRadio.IsChecked = settings.TimingPreset == TimingPreset.Fast;
                _balancedPresetRadio.IsChecked = settings.TimingPreset == TimingPreset.Balanced;
                _cautiousPresetRadio.IsChecked = settings.TimingPreset == TimingPreset.Cautious;
                _customPresetRadio.IsChecked = settings.TimingPreset == TimingPreset.Custom;
                _outageSecondsBox.Text = settings.OutageSeconds.ToString(CultureInfo.InvariantCulture);
                _warningSecondsBox.Text = settings.WarningSeconds.ToString(CultureInfo.InvariantCulture);
                ShowLanguage(settings.Language);
                _updateCheckCombo.SelectedValue = settings.UpdateCheck;
                _beepCheck.IsChecked = settings.BeepEnabled;
                _testModeCheck.IsChecked = settings.TestMode;
                _probeAddressesBox.Text = string.Join(", ", settings.InternetProbeAddresses);
                foreach (var definition in SettingCatalog.All.Where(x => !_primaryKeys.Contains(x.Key)))
                    WriteEditor(_advancedEditors[definition.Key], definition, settings);
                _dirty = false;
                _shownValues = GetEditorValues();
                UpdateDynamicWarnings();
            }
            finally
            {
                _updating = false;
            }
        }
        /// <summary>Selects a language. A saved language whose file is missing stays in the list, so that saving another setting does not change it.</summary>
        private void ShowLanguage(string code)
        {
            var saved = _languages.FirstOrDefault(x => string.Equals(x.Key, code, StringComparison.OrdinalIgnoreCase));
            _languageCombo.ItemsSource = saved == null && !string.IsNullOrWhiteSpace(code) ? _languages.Concat(new[] { new Choice<string>(code, code) }).ToArray() : _languages;
            _languageCombo.SelectedValue = saved == null ? code : saved.Key;
        }
        private string GetEditorValues() => CollectSettings(new PowerGuardSettings()).ToJson().ToString();
        private PowerGuardSettings CollectSettings() => CollectSettings(PowerGuardSettings.FromJson(_session.Settings.ToJson()));
        private PowerGuardSettings CollectSettings(PowerGuardSettings settings)
        {
            settings.Language = (_languageCombo.SelectedValue as string) ?? PowerGuardSettings.AutomaticLanguage;
            if (_updateCheckCombo.SelectedValue is UpdateCheck updateCheck)
                settings.UpdateCheck = updateCheck;
            settings.BeepEnabled = _beepCheck.IsChecked == true;
            settings.TestMode = _testModeCheck.IsChecked == true;
            if (string.Equals(_upsMinutesBox.Text.Trim(), _shownUpsMinutes, StringComparison.Ordinal))
                settings.UpsRuntimeSeconds = _shownUpsSeconds;
            else if (int.TryParse(_upsMinutesBox.Text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var minutes) && minutes <= _maximumMinutes)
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
        private string DescribeInvalidNumber(string labelKey, string text, int minimum, int maximum) => int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var value) && value >= minimum && value <= maximum ? null : _session.Translator.Format(_invalidNumberKey, _session.Translator[labelKey], minimum, maximum);
        private string DescribeInvalidNumber(string key, string text)
        {
            var definition = SettingCatalog.All.First(x => string.Equals(x.Key, key, StringComparison.Ordinal));
            return DescribeInvalidNumber(string.Format(CultureInfo.InvariantCulture, _labelKey, key), text, definition.Minimum, definition.Maximum);
        }
        /// <summary>Lists the number boxes whose text is not a number in the allowed range. Their values would not be saved as they are shown.</summary>
        private string[] FindInvalidNumbers() => new[]
        {
            DescribeInvalidNumber(_upsRuntimeNameKey, _upsMinutesBox.Text, 1, SettingCatalog.All.First(x => string.Equals(x.Key, nameof(PowerGuardSettings.UpsRuntimeSeconds), StringComparison.Ordinal)).Maximum / _secondsPerMinute),
            DescribeInvalidNumber(nameof(PowerGuardSettings.OutageSeconds), _outageSecondsBox.Text),
            DescribeInvalidNumber(nameof(PowerGuardSettings.WarningSeconds), _warningSecondsBox.Text)
        }.Concat(SettingCatalog.All.Where(x => _advancedEditors.TryGetValue(x.Key, out var editor) && editor is TextBox).Select(x => DescribeInvalidNumber(x.Key, ((TextBox)_advancedEditors[x.Key]).Text))).Where(x => x != null).ToArray();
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
        private void OnOpenWizardClick(object sender, RoutedEventArgs e) => _openWizard();
        private void OnSaveClick(object sender, RoutedEventArgs e) => Save();
        private void OnReloadClick(object sender, RoutedEventArgs e) => Discard();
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
            if (!HasUnsavedChanges && !_awaitingSave)
                Show(_session.Settings);
        }
        private void OnSaveCompleted(object sender, SaveResultEventArgs e)
        {
            if (!ReferenceEquals(e.Requester, this))
                return;
            _awaitingSave = false;
            _save.IsEnabled = true;
            var translator = _session.Translator;
            var values = GetEditorValues();
            if (e.IsSaved)
            {
                if (!_dirty && (string.Equals(values, _sentValues, StringComparison.Ordinal) || string.Equals(values, _shownValues, StringComparison.Ordinal)))
                    Show(_session.Settings);
                var lines = new List<string> { "\u2713 " + translator["save.ok"] };
                foreach (var note in e.Notes)
                    lines.Add("\u25B2 " + translator.Format(note));
                if (!string.Equals(_languageBeforeSave, _session.Settings.Language, StringComparison.OrdinalIgnoreCase))
                    lines.Add(translator["save.languageChanged"]);
                ShowMessage(string.Join(Environment.NewLine, lines), e.Notes.Count > 0 ? _attentionBrush : _normalBrush);
            }
            else
            {
                _dirty |= string.Equals(values, _sentValues, StringComparison.Ordinal);
                ShowMessage("\u2716 " + string.Join(Environment.NewLine, e.Errors.Select(x => translator.Format(x))), _alarmBrush);
            }
        }
        private void ShowMessage(string text, string brushKey)
        {
            _message.Text = text;
            _message.Foreground = (Brush)FindResource(brushKey);
            _message.Visibility = Visibility.Visible;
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

        /// <inheritdoc/>
        public bool Save()
        {
            var invalid = FindInvalidNumbers();
            if (invalid.Length > 0)
            {
                ShowMessage("\u2716 " + string.Join(Environment.NewLine, invalid), _alarmBrush);
                return false;
            }
            _languageBeforeSave = _session.Settings.Language;
            _awaitingSave = true;
            _save.IsEnabled = false;
            _sentValues = GetEditorValues();
            _dirty = false;
            if (_session.Save(this, CollectSettings()))
                return true;
            _dirty = true;
            _awaitingSave = false;
            _save.IsEnabled = true;
            ShowMessage("\u2716 " + _session.DescribeUnsent(), _alarmBrush);
            return false;
        }
        /// <inheritdoc/>
        public void Discard()
        {
            Show(_session.Settings);
            _message.Visibility = Visibility.Collapsed;
        }
        /// <inheritdoc/>
        public void SetReadOnly(bool readOnly)
        {
            var visibility = readOnly ? Visibility.Collapsed : Visibility.Visible;
            _saveBar.Visibility = visibility;
            _wizardButton.Visibility = visibility;
            _content.IsEnabled = !readOnly;
            if (readOnly)
                _advancedExpander.IsExpanded = true;
        }
        public void Dispose()
        {
            _session.SettingsChanged -= OnSettingsChanged;
            _session.SaveCompleted -= OnSaveCompleted;
        }
    }
}