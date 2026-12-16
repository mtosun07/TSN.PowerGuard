using System;
using System.Collections.Generic;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>Specifies how a closed network connection was temporarily turned on.</summary>
    public enum WokenTargetKind
    {
        /// <summary>No kind is specified.</summary>
        None = 0,
        /// <summary>A Wi-Fi software radio was turned on.</summary>
        WifiRadio = 1,
        /// <summary>A disabled physical network adapter was enabled.</summary>
        AdapterEnable = 2
    }

    /// <summary>
    /// Records one adapter or Wi-Fi radio temporarily turned on by the watcher so it can be restored even after a crash or restart.
    /// </summary>
    public sealed class WokenAdapterRecord : IEquatable<WokenAdapterRecord>
    {
        /// <summary>Initializes a woken adapter record.</summary>
        /// <param name="adapterId">The adapter identifier or Wi-Fi interface GUID.</param>
        /// <param name="kind">How the adapter was turned on.</param>
        public WokenAdapterRecord(string adapterId, WokenTargetKind kind)
        {
            _adapterId = adapterId ?? string.Empty;
            _kind = kind;
        }



        private const string _adapterIdKey = "AdapterId";
        private const string _kindKey = "Kind";
        private const string _wifiRadioCode = "wifiRadio";
        private const string _adapterEnableCode = "adapterEnable";

        private readonly string _adapterId;
        private readonly WokenTargetKind _kind;

        /// <summary>Gets the adapter identifier or Wi-Fi interface GUID string.</summary>
        public string AdapterId => _adapterId;
        /// <summary>Gets how the adapter was turned on.</summary>
        public WokenTargetKind Kind => _kind;



        internal JsonValue ToJson() => JsonValue.FromObject(new[]
        {
            new KeyValuePair<string, JsonValue>(_adapterIdKey, JsonValue.FromString(_adapterId)),
            new KeyValuePair<string, JsonValue>(_kindKey, JsonValue.FromString(_kind == WokenTargetKind.WifiRadio ? _wifiRadioCode : _adapterEnableCode))
        });

        internal static WokenAdapterRecord FromJson(JsonValue json)
        {
            var id = json[_adapterIdKey]?.ToText();
            var kindText = json[_kindKey]?.ToText();
            var kind = string.Equals(kindText, _wifiRadioCode, StringComparison.OrdinalIgnoreCase) ? WokenTargetKind.WifiRadio : string.Equals(kindText, _adapterEnableCode, StringComparison.OrdinalIgnoreCase) ? WokenTargetKind.AdapterEnable : WokenTargetKind.None;
            return string.IsNullOrWhiteSpace(id) || kind == WokenTargetKind.None ? null : new WokenAdapterRecord(id, kind);
        }

        /// <inheritdoc/>
        public bool Equals(WokenAdapterRecord other) => other != null && string.Equals(_adapterId, other._adapterId, StringComparison.OrdinalIgnoreCase) && _kind == other._kind;
        /// <inheritdoc/>
        public override bool Equals(object obj) => Equals(obj as WokenAdapterRecord);
        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                return StringComparer.OrdinalIgnoreCase.GetHashCode(_adapterId) * 397 ^ (int)_kind;
            }
        }
    }
}