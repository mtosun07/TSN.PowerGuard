using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using TSN.PowerGuard.Configuration;
using TSN.PowerGuard.Monitoring;
using TSN.PowerGuard.Net;

namespace TSN.PowerGuard.Views
{
    /// <summary>
    /// The My Networks tab: configures priority-ordered Wi-Fi profiles and wired connections for the internet watcher.
    /// </summary>
    internal sealed partial class NetworksView : UserControl, IEditorView
    {
        public NetworksView(AppSession session)
        {
            InitializeComponent();
            _session = session;
            _rows = new ObservableCollection<NetworkRow>();
            _grid.ItemsSource = _rows;
            LoadFromSettings(session.Settings);
            _session.StatusChanged += OnStatusChanged;
            _session.SettingsChanged += OnSettingsChanged;
            _session.SaveCompleted += OnSaveCompleted;
        }



        private const string _normalBrush = "NormalBrush";
        private const string _alarmBrush = "AlertBrush";
        private const string _attentionBrush = "AttentionBrush";

        private readonly AppSession _session;
        private readonly ObservableCollection<NetworkRow> _rows;
        private bool _updating;
        private bool _dirty;
        private int _changes;
        private int _sentChanges;
        private bool _awaitingSave;

        /// <inheritdoc/>
        public bool HasUnsavedChanges => _dirty && !_awaitingSave;



        private void RefreshAvailable()
        {
            var translator = _session.Translator;
            var options = new List<AvailableNetwork>();
            foreach (var profile in WlanClient.GetProfiles())
                options.Add(new AvailableNetwork(translator["networks.kindWifi"] + ": " + profile, profile, NetworkTargetKind.Wifi, profile, string.Empty));
            foreach (var adapter in new NetworkAdapters().GetPhysicalAdapters().Where(x => x.Kind == PhysicalAdapterKind.Ethernet))
                options.Add(new AvailableNetwork(translator["networks.kindEthernet"] + ": " + adapter.Name, adapter.Name, NetworkTargetKind.Ethernet, string.Empty, adapter.AdapterId));
            options.RemoveAll(x => _rows.Any(y => y.IsSameTarget(x.Kind, x.WifiProfile, x.AdapterId)));
            _availableCombo.ItemsSource = options;
            _availableCombo.SelectedIndex = options.Count > 0 ? 0 : -1;
            _addButton.IsEnabled = options.Count > 0;
        }
        private void LoadFromSettings(PowerGuardSettings settings)
        {
            _updating = true;
            try
            {
                _notifyOnlyRadio.IsChecked = !settings.InternetSwitchEnabled;
                _switchRadio.IsChecked = settings.InternetSwitchEnabled;
                _rows.Clear();
                foreach (var network in settings.Networks)
                    _rows.Add(CreateRow(network));
                RenumberRows();
                RefreshRowStates();
                RefreshAvailable();
                _dirty = false;
            }
            finally
            {
                _updating = false;
            }
        }
        private NetworkRow CreateRow(MonitoredNetwork network)
        {
            var translator = _session.Translator;
            var kindLabel = translator[network.Kind == NetworkTargetKind.Ethernet ? "networks.kindEthernet" : "networks.kindWifi"];
            var target = network.Kind == NetworkTargetKind.Ethernet ? ResolveAdapterName(network.AdapterId) : network.WifiProfile;
            var row = new NetworkRow(network.Id, network.Name, network.Kind, kindLabel, network.WifiProfile, network.AdapterId, target, network.Enabled);
            row.PropertyChanged += OnRowEdited;
            return row;
        }
        private static string ResolveAdapterName(string adapterId)
        {
            var nic = new NetworkAdapters().GetPhysicalAdapters().FirstOrDefault(x => string.Equals(x.AdapterId, adapterId, StringComparison.OrdinalIgnoreCase));
            return nic != null ? nic.Name : adapterId;
        }
        private void RenumberRows()
        {
            for (var i = 0; i < _rows.Count; i++)
                _rows[i].Order = i + 1;
        }
        private void RefreshRowStates()
        {
            var status = _session.Status;
            var translator = _session.Translator;
            var activeId = status != null ? status.ActiveNetworkId : string.Empty;
            var onBackup = status != null && status.OnBackupNetwork;
            foreach (var row in _rows)
            {
                if (activeId.Length > 0 && string.Equals(row.Id, activeId, StringComparison.Ordinal))
                    row.LiveState = onBackup ? "\u25B2 " + translator["networks.stateBackup"] : "\u25CF " + translator["networks.stateActive"];
                else
                    row.LiveState = string.Empty;
            }
        }
        private void MarkChanged()
        {
            _dirty = true;
            _changes++;
        }
        private void OnRowEdited(object sender, PropertyChangedEventArgs e)
        {
            if (!_updating && !string.Equals(e.PropertyName, nameof(NetworkRow.Order), StringComparison.Ordinal) && !string.Equals(e.PropertyName, nameof(NetworkRow.LiveState), StringComparison.Ordinal))
                MarkChanged();
        }
        private void OnBehaviorChanged(object sender, RoutedEventArgs e)
        {
            if (!_updating)
                MarkChanged();
        }
        private void OnRefreshClick(object sender, RoutedEventArgs e) => RefreshAvailable();
        private void OnAddSelectedClick(object sender, RoutedEventArgs e)
        {
            if (!(_availableCombo.SelectedItem is AvailableNetwork choice))
                return;
            var row = CreateRow(new MonitoredNetwork(null, choice.Name, choice.Kind, choice.WifiProfile, choice.AdapterId, true));
            _rows.Add(row);
            RenumberRows();
            RefreshAvailable();
            _grid.SelectedItem = row;
            MarkChanged();
        }
        private void OnMoveUpClick(object sender, RoutedEventArgs e) => MoveSelected(-1);
        private void OnMoveDownClick(object sender, RoutedEventArgs e) => MoveSelected(1);
        private void MoveSelected(int offset)
        {
            var index = _grid.SelectedIndex;
            var target = index + offset;
            if (index < 0 || target < 0 || target >= _rows.Count)
                return;
            var item = _rows[index];
            _rows.Move(index, target);
            RenumberRows();
            _grid.SelectedItem = item;
            MarkChanged();
        }
        private void OnRemoveClick(object sender, RoutedEventArgs e)
        {
            if (!(_grid.SelectedItem is NetworkRow row))
                return;
            row.PropertyChanged -= OnRowEdited;
            _rows.Remove(row);
            RenumberRows();
            RefreshAvailable();
            MarkChanged();
        }
        private async void OnTestInternetClick(object sender, RoutedEventArgs e)
        {
            var probes = _session.Settings.InternetProbeAddresses.ToArray();
            var timeout = _session.Settings.PingTimeoutMs;
            _testButton.IsEnabled = false;
            try
            {
                var result = await Task.Run(() =>
                {
                    var sw = Stopwatch.StartNew();
                    var replies = new Pinger().Ping(probes, timeout, 1);
                    sw.Stop();
                    for (var i = 0; i < replies.Count; i++)
                        if (replies[i])
                            return Tuple.Create(true, (int)sw.ElapsedMilliseconds, probes[i]);
                    return Tuple.Create(false, 0, string.Empty);
                }).ConfigureAwait(true);
                if (result.Item1)
                {
                    _probeResult.Text = "\u2713 " + _session.Translator.Format("networks.internetOk", result.Item2, result.Item3);
                    _probeResult.Foreground = (Brush)FindResource(_normalBrush);
                }
                else
                {
                    _probeResult.Text = "\u2716 " + _session.Translator["networks.internetFail"];
                    _probeResult.Foreground = (Brush)FindResource(_alarmBrush);
                }
            }
            finally
            {
                _testButton.IsEnabled = true;
            }
        }
        private void OnGridMouseWheel(object sender, MouseWheelEventArgs e)
        {
            e.Handled = true;
            _page.ScrollToVerticalOffset(_page.VerticalOffset - e.Delta);
        }
        private void OnSaveClick(object sender, RoutedEventArgs e) => Save();
        private void OnReloadClick(object sender, RoutedEventArgs e) => Discard();
        private void OnStatusChanged(object sender, EventArgs e) => RefreshRowStates();
        private void OnSettingsChanged(object sender, EventArgs e)
        {
            if (!_dirty && !_awaitingSave)
                LoadFromSettings(_session.Settings);
        }
        private void OnSaveCompleted(object sender, SaveResultEventArgs e)
        {
            if (!ReferenceEquals(e.Requester, this))
                return;
            _awaitingSave = false;
            _saveButton.IsEnabled = true;
            var translator = _session.Translator;
            if (e.IsSaved)
            {
                _dirty &= _changes != _sentChanges;
                if (!_dirty)
                    LoadFromSettings(_session.Settings);
                var lines = new[] { "\u2713 " + translator["networks.saveSuccess"] }.Concat(e.Notes.Select(x => "\u25B2 " + translator.Format(x)));
                ShowSaveMessage(string.Join(Environment.NewLine, lines), e.Notes.Count > 0 ? _attentionBrush : _normalBrush);
            }
            else
            {
                ShowSaveMessage("\u2716 " + string.Join(Environment.NewLine, e.Errors.Select(x => translator.Format(x))), _alarmBrush);
            }
        }
        private void ShowSaveMessage(string text, string brushKey)
        {
            _saveMessage.Text = text;
            _saveMessage.Foreground = (Brush)FindResource(brushKey);
            _saveMessage.Visibility = Visibility.Visible;
        }
        private void OnRowMouseDown(object sender, MouseButtonEventArgs e)
        {
            if (sender is DataGridRow row && !row.IsSelected)
                row.IsSelected = true;
        }

        /// <inheritdoc/>
        public bool Save()
        {
            var copy = PowerGuardSettings.FromJson(_session.Settings.ToJson());
            copy.InternetSwitchEnabled = _switchRadio.IsChecked == true;
            copy.Networks = _rows.Select(x => x.ToModel()).ToArray();
            _awaitingSave = true;
            _sentChanges = _changes;
            _saveButton.IsEnabled = false;
            if (_session.Save(this, copy))
                return true;
            _awaitingSave = false;
            _saveButton.IsEnabled = true;
            ShowSaveMessage("\u2716 " + _session.DescribeUnsent(), _alarmBrush);
            return false;
        }
        /// <inheritdoc/>
        public void Discard()
        {
            LoadFromSettings(_session.Settings);
            _saveMessage.Visibility = Visibility.Collapsed;
        }
        /// <inheritdoc/>
        public void SetReadOnly(bool readOnly)
        {
            _saveBar.Visibility = readOnly ? Visibility.Collapsed : Visibility.Visible;
            _pageContent.IsEnabled = !readOnly;
        }
        public void Detach()
        {
            _session.StatusChanged -= OnStatusChanged;
            _session.SettingsChanged -= OnSettingsChanged;
            _session.SaveCompleted -= OnSaveCompleted;
            foreach (var row in _rows)
                row.PropertyChanged -= OnRowEdited;
        }



        private sealed class AvailableNetwork
        {
            public AvailableNetwork(string label, string name, NetworkTargetKind kind, string wifiProfile, string adapterId)
            {
                Label = label;
                Name = name;
                Kind = kind;
                WifiProfile = wifiProfile;
                AdapterId = adapterId;
            }



            public string Label { get; }
            public string Name { get; }
            public NetworkTargetKind Kind { get; }
            public string WifiProfile { get; }
            public string AdapterId { get; }



            public override string ToString() => Label;
        }

        private sealed class NetworkRow : INotifyPropertyChanged
        {
            public NetworkRow(string id, string name, NetworkTargetKind kind, string kindLabel, string wifiProfile, string adapterId, string target, bool enabled)
            {
                _id = id;
                _name = name;
                _kind = kind;
                KindLabel = kindLabel;
                _wifiProfile = wifiProfile;
                _adapterId = adapterId;
                Target = target;
                _enabled = enabled;
            }



            private readonly string _id;
            private readonly NetworkTargetKind _kind;
            private readonly string _wifiProfile;
            private readonly string _adapterId;
            private int _order;
            private string _name;
            private bool _enabled;
            private string _liveState = string.Empty;

            public event PropertyChangedEventHandler PropertyChanged;

            public string Id => _id;
            public int Order
            {
                get => _order;
                set
                {
                    _order = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Order)));
                }
            }
            public bool Enabled
            {
                get => _enabled;
                set
                {
                    _enabled = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Enabled)));
                }
            }
            public string Name
            {
                get => _name;
                set
                {
                    _name = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
                }
            }
            public string KindLabel { get; }
            public string Target { get; }
            public string LiveState
            {
                get => _liveState;
                set
                {
                    _liveState = value;
                    PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(LiveState)));
                }
            }



            public bool IsSameTarget(NetworkTargetKind kind, string wifiProfile, string adapterId) => _kind == kind && string.Equals(kind == NetworkTargetKind.Wifi ? _wifiProfile : _adapterId, kind == NetworkTargetKind.Wifi ? wifiProfile : adapterId, StringComparison.OrdinalIgnoreCase);
            public MonitoredNetwork ToModel() => new MonitoredNetwork(_id, _name, _kind, _wifiProfile, _adapterId, _enabled);
        }
    }
}