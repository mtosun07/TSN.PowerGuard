using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Ipc;
using TSN.PowerGuard.Localization;
using TSN.PowerGuard.Net;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// The settings tab: every setting with a short explanation, the connection points and the witnesses.
    /// </summary>
    /// <remarks>
    /// Nothing is written here. Saving sends the values to the service, which validates them, writes the settings
    /// file and answers with the result; the errors and the remarks of that answer are shown under the tables.
    /// </remarks>
    internal sealed partial class SettingsView : UserControl
    {
        public SettingsView(AppSession session)
        {
            InitializeComponent();
            _session = session;
            var translator = session.Translator;
            _editors = new Dictionary<string, FrameworkElement>(StringComparer.Ordinal);
            _profiles = new ObservableCollection<string>();
            _uplinkRows = new ObservableCollection<EndpointRow>();
            _witnessRows = new ObservableCollection<EndpointRow>();
            Resources[_connectionsResource] = new[] { new KeyValuePair<ConnectionKind, string>(ConnectionKind.Automatic, translator[_connectionAutomaticKey]), new KeyValuePair<ConnectionKind, string>(ConnectionKind.Wifi, translator[_connectionWifiKey]), new KeyValuePair<ConnectionKind, string>(ConnectionKind.Ethernet, translator[_connectionEthernetKey]) };
            Resources[_profilesResource] = _profiles;
            _uplinks.ItemsSource = _uplinkRows;
            _witnesses.ItemsSource = _witnessRows;
            _uplinks.PreviewMouseWheel += OnGridMouseWheel;
            _witnesses.PreviewMouseWheel += OnGridMouseWheel;
            BuildEditors(translator);
            Show(session.Settings);
            _session.SaveCompleted += OnSaveCompleted;
        }



        private const string _connectionsResource = "Connections";
        private const string _profilesResource = "Profiles";
        private const string _labelKey = "setting.{0}.label";
        private const string _helpKey = "setting.{0}.help";
        private const string _automaticLanguageKey = "lang.auto";
        private const string _connectionAutomaticKey = "uplink.connection.auto";
        private const string _connectionWifiKey = "uplink.connection.wifi";
        private const string _connectionEthernetKey = "uplink.connection.ethernet";
        private const string _uplinkNameKey = "uplink.defaultName";
        private const string _witnessNameKey = "witness.defaultName";
        private const string _pingOkKey = "ping.ok";
        private const string _pingFailKey = "ping.fail";
        private const string _pingInvalidKey = "ping.invalid";
        private const string _saveOkKey = "save.ok";
        private const string _saveFailedKey = "save.failed";
        private const string _languageChangedKey = "save.languageChanged";
        private const string _noServiceKey = "status.noService";
        private const string _errorBrush = "AlertBrush";
        private const string _successBrush = "NormalBrush";
        private const string _helpStyle = "HelpText";
        private const double _numberWidth = 90D;
        private const double _languageWidth = 220D;

        private static readonly Thickness _labelMargin = new Thickness(0D, 6D, 20D, 6D);
        private static readonly Thickness _editorMargin = new Thickness(0D, 4D, 20D, 4D);
        private static readonly Thickness _helpMargin = new Thickness(0D, 6D, 0D, 6D);
        private static readonly Thickness _togglePadding = new Thickness(0D, 4D, 0D, 4D);

        private readonly AppSession _session;
        private readonly Dictionary<string, FrameworkElement> _editors;
        private readonly ObservableCollection<string> _profiles;
        private readonly ObservableCollection<EndpointRow> _uplinkRows;
        private readonly ObservableCollection<EndpointRow> _witnessRows;
        private string _languageBeforeSave;



        private static FrameworkElement CreateEditor(SettingDefinition definition, Translator translator)
        {
            switch (definition.Kind)
            {
                case SettingKind.Toggle:
                    return new CheckBox { Padding = _togglePadding };
                case SettingKind.Language:
                    return new ComboBox { Width = _languageWidth, SelectedValuePath = nameof(KeyValuePair<string, string>.Key), DisplayMemberPath = nameof(KeyValuePair<string, string>.Value), ItemsSource = new[] { new KeyValuePair<string, string>(PowerGuardSettings.AutomaticLanguage, translator[_automaticLanguageKey]) }.Concat(Translator.GetAvailableLanguages(AppPaths.LanguageDirectory).Select(x => new KeyValuePair<string, string>(x.Code, x.Name))).ToArray() };
                default:
                    return new TextBox { Width = _numberWidth, MaxLength = 9, HorizontalAlignment = HorizontalAlignment.Left };
            }
        }
        private void BuildEditors(Translator translator)
        {
            foreach (var definition in SettingCatalog.All)
            {
                var row = _editorGrid.RowDefinitions.Count;
                var label = new TextBlock { Text = translator[string.Format(CultureInfo.InvariantCulture, _labelKey, definition.Key)], Margin = _labelMargin, VerticalAlignment = VerticalAlignment.Top, FontWeight = FontWeights.SemiBold };
                var editor = CreateEditor(definition, translator);
                var help = new TextBlock { Text = translator[string.Format(CultureInfo.InvariantCulture, _helpKey, definition.Key)], Margin = _helpMargin, Style = (Style)FindResource(_helpStyle) };
                editor.Margin = _editorMargin;
                editor.HorizontalAlignment = HorizontalAlignment.Left;
                editor.VerticalAlignment = VerticalAlignment.Top;
                _editorGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                foreach (var element in new FrameworkElement[] { label, editor, help })
                {
                    Grid.SetRow(element, row);
                    Grid.SetColumn(element, _editorGrid.Children.Count % 3);
                    _editorGrid.Children.Add(element);
                }
                _editors.Add(definition.Key, editor);
            }
        }
        private void Show(PowerGuardSettings settings)
        {
            foreach (var definition in SettingCatalog.All)
                switch (_editors[definition.Key])
                {
                    case CheckBox toggle:
                        toggle.IsChecked = settings.GetToggle(definition);
                        break;
                    case ComboBox language:
                        language.SelectedValue = language.Items.Cast<KeyValuePair<string, string>>().Select(x => x.Key).FirstOrDefault(x => string.Equals(x, settings.Language, StringComparison.OrdinalIgnoreCase)) ?? PowerGuardSettings.AutomaticLanguage;
                        break;
                    case TextBox number:
                        number.Text = settings.GetNumber(definition).ToString(CultureInfo.CurrentCulture);
                        break;
                }
            _uplinkRows.Clear();
            foreach (var uplink in settings.Uplinks)
                _uplinkRows.Add(new EndpointRow(uplink.Enabled, uplink.Name, uplink.Address, uplink.Connection, uplink.WifiProfile));
            _witnessRows.Clear();
            foreach (var witness in settings.Witnesses)
                _witnessRows.Add(new EndpointRow(witness.Enabled, witness.Name, witness.Address, ConnectionKind.Automatic, null));
            RefreshProfiles();
        }
        private PowerGuardSettings Collect()
        {
            var settings = PowerGuardSettings.FromJson(_session.Settings.ToJson());
            foreach (var definition in SettingCatalog.All)
                switch (_editors[definition.Key])
                {
                    case CheckBox toggle:
                        settings.SetToggle(definition, toggle.IsChecked == true);
                        break;
                    case ComboBox language:
                        settings.Language = language.SelectedValue as string ?? PowerGuardSettings.AutomaticLanguage;
                        break;
                    case TextBox number when int.TryParse(number.Text, NumberStyles.Integer, CultureInfo.CurrentCulture, out var value):
                        settings.SetNumber(definition, definition.Clamp(value));
                        break;
                }
            settings.Uplinks = _uplinkRows.Select(x => new Uplink(x.Name, (x.Address ?? string.Empty).Trim(), x.Connection, x.WifiProfile, x.Enabled)).ToArray();
            settings.Witnesses = _witnessRows.Select(x => new Witness(x.Name, (x.Address ?? string.Empty).Trim(), x.Enabled)).ToArray();
            return settings;
        }
        private void RefreshProfiles()
        {
            var saved = WlanClient.GetProfiles();
            var wanted = new[] { string.Empty }.Concat(saved).Concat(_uplinkRows.Select(x => x.WifiProfile)).Distinct(StringComparer.Ordinal).ToArray();
            foreach (var profile in _profiles.Except(wanted, StringComparer.Ordinal).ToArray())
                _profiles.Remove(profile);
            foreach (var profile in wanted.Except(_profiles, StringComparer.Ordinal).ToArray())
                _profiles.Add(profile);
            _noProfiles.Visibility = saved.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        private void ShowMessage(string text, string brush)
        {
            _message.Text = text;
            _message.Foreground = (Brush)FindResource(brush);
            _message.Visibility = text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        }
        private async Task PingAsync(EndpointRow row)
        {
            var translator = _session.Translator;
            var address = (row.Address ?? string.Empty).Trim();
            if (!SettingsValidator.IsValidAddress(address))
            {
                row.LastCheck = translator[_pingInvalidKey];
                return;
            }
            var succeeded = false;
            var milliseconds = 0L;
            try
            {
                using (var ping = new Ping())
                {
                    var reply = await ping.SendPingAsync(IPAddress.Parse(address), _session.Settings.PingTimeoutMs).ConfigureAwait(true);
                    succeeded = reply.Status == IPStatus.Success;
                    milliseconds = reply.RoundtripTime;
                }
            }
            catch (Exception ex) when (ex is PingException || ex is InvalidOperationException)
            {
            }
            var time = StatusFormatter.FormatTimeOfDay(DateTime.Now);
            row.LastCheck = succeeded ? translator.Format(_pingOkKey, milliseconds, time) : translator.Format(_pingFailKey, time);
        }
        private void OnSaveCompleted(object sender, SaveResultEventArgs e)
        {
            var translator = _session.Translator;
            _save.IsEnabled = true;
            if (!e.IsSaved)
            {
                ShowMessage(string.Join(Environment.NewLine, e.Errors.Select(translator.Format)), _errorBrush);
                return;
            }
            var languageChanged = _languageBeforeSave != null && !string.Equals(_languageBeforeSave, _session.Settings.Language, StringComparison.OrdinalIgnoreCase);
            ShowMessage(string.Join(Environment.NewLine, new[] { translator[_saveOkKey] }.Concat(e.Notes.Select(translator.Format)).Concat(languageChanged ? new[] { translator[_languageChangedKey] } : Array.Empty<string>())), _successBrush);
            Show(_session.Settings);
        }
        private void OnSaveClick(object sender, RoutedEventArgs e)
        {
            _languageBeforeSave = _session.Settings.Language;
            if (_session.Send(IpcMessage.SaveSettings(Collect())))
                _save.IsEnabled = false;
            else
                ShowMessage(_session.Translator.Format(_saveFailedKey, _session.Translator[_noServiceKey]), _errorBrush);
        }
        private void OnReloadClick(object sender, RoutedEventArgs e)
        {
            Show(_session.Settings);
            ShowMessage(string.Empty, _successBrush);
        }
        private void OnDefaultsClick(object sender, RoutedEventArgs e)
        {
            var settings = Collect();
            settings.ResetToDefaults();
            Show(settings);
        }
        private void OnAddUplinkClick(object sender, RoutedEventArgs e) => _uplinkRows.Add(new EndpointRow(true, _session.Translator.Format(_uplinkNameKey, _uplinkRows.Count + 1), string.Empty, ConnectionKind.Automatic, null));
        private void OnAddWitnessClick(object sender, RoutedEventArgs e) => _witnessRows.Add(new EndpointRow(true, _session.Translator.Format(_witnessNameKey, _witnessRows.Count + 1), string.Empty, ConnectionKind.Automatic, null));
        private void OnRemoveUplinkClick(object sender, RoutedEventArgs e) => _uplinkRows.Remove(_uplinks.SelectedItem as EndpointRow);
        private void OnRemoveWitnessClick(object sender, RoutedEventArgs e) => _witnessRows.Remove(_witnesses.SelectedItem as EndpointRow);
        private void OnMoveUpClick(object sender, RoutedEventArgs e) => Move(-1);
        private void OnMoveDownClick(object sender, RoutedEventArgs e) => Move(1);
        private void Move(int offset)
        {
            var index = _uplinks.SelectedIndex;
            if (index < 0 || index + offset < 0 || index + offset >= _uplinkRows.Count)
                return;
            _uplinkRows.Move(index, index + offset);
            _uplinks.SelectedIndex = index + offset;
        }
        private async void OnPingUplinkClick(object sender, RoutedEventArgs e)
        {
            if (_uplinks.SelectedItem is EndpointRow row)
                await PingAsync(row).ConfigureAwait(true);
        }
        private async void OnPingWitnessClick(object sender, RoutedEventArgs e)
        {
            if (_witnesses.SelectedItem is EndpointRow row)
                await PingAsync(row).ConfigureAwait(true);
        }
        private void OnRefreshProfilesClick(object sender, RoutedEventArgs e) => RefreshProfiles();
        private void OnRowMouseDown(object sender, MouseButtonEventArgs e) => ((DataGridRow)sender).IsSelected = true;
        private void OnGridMouseWheel(object sender, MouseWheelEventArgs e)
        {
            e.Handled = true;
            _scroll.RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = MouseWheelEvent, Source = sender });
        }

        public void Detach() => _session.SaveCompleted -= OnSaveCompleted;
    }
}