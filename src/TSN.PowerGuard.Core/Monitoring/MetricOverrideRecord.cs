using System;
using System.Collections.Generic;
using TSN.PowerGuard.Json;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// Remembers the previous IPv4 interface metric settings of a wired adapter whose priority was temporarily raised
    /// so they can be restored on failure or startup.
    /// </summary>
    public sealed class MetricOverrideRecord : IEquatable<MetricOverrideRecord>
    {
        /// <summary>Initializes a metric override record.</summary>
        /// <param name="adapterId">The adapter identifier.</param>
        /// <param name="interfaceIndex">The IPv4 interface index.</param>
        /// <param name="originalAutomaticMetric"><see langword="true"/> if automatic metric was enabled originally.</param>
        /// <param name="originalMetric">The original metric value.</param>
        /// <exception cref="ArgumentNullException"><paramref name="adapterId"/> is <see langword="null"/>.</exception>
        public MetricOverrideRecord(string adapterId, int interfaceIndex, bool originalAutomaticMetric, int originalMetric)
        {
            _adapterId = adapterId ?? throw new ArgumentNullException(nameof(adapterId));
            _interfaceIndex = interfaceIndex;
            _originalAutomaticMetric = originalAutomaticMetric;
            _originalMetric = originalMetric;
        }



        private const string _adapterIdKey = "AdapterId";
        private const string _interfaceIndexKey = "InterfaceIndex";
        private const string _originalAutoKey = "OriginalAutomaticMetric";
        private const string _originalMetricKey = "OriginalMetric";

        private readonly string _adapterId;
        private readonly int _interfaceIndex;
        private readonly bool _originalAutomaticMetric;
        private readonly int _originalMetric;

        /// <summary>Gets the adapter identifier.</summary>
        public string AdapterId => _adapterId;
        /// <summary>Gets the IPv4 interface index.</summary>
        public int InterfaceIndex => _interfaceIndex;
        /// <summary>Gets a value indicating whether automatic metric was enabled before the temporary override.</summary>
        public bool OriginalAutomaticMetric => _originalAutomaticMetric;
        /// <summary>Gets the interface metric before the temporary override.</summary>
        public int OriginalMetric => _originalMetric;



        internal JsonValue ToJson() => JsonValue.FromObject(new[]
        {
            new KeyValuePair<string, JsonValue>(_adapterIdKey, JsonValue.FromString(_adapterId)),
            new KeyValuePair<string, JsonValue>(_interfaceIndexKey, JsonValue.FromNumber(_interfaceIndex)),
            new KeyValuePair<string, JsonValue>(_originalAutoKey, JsonValue.FromBoolean(_originalAutomaticMetric)),
            new KeyValuePair<string, JsonValue>(_originalMetricKey, JsonValue.FromNumber(_originalMetric))
        });
        /// <inheritdoc/>
        public bool Equals(MetricOverrideRecord other) => other != null && string.Equals(_adapterId, other._adapterId, StringComparison.OrdinalIgnoreCase) && _interfaceIndex == other._interfaceIndex && _originalAutomaticMetric == other._originalAutomaticMetric && _originalMetric == other._originalMetric;
        /// <inheritdoc/>
        public override bool Equals(object obj) => obj is MetricOverrideRecord other && Equals(other);
        /// <inheritdoc/>
        public override int GetHashCode()
        {
            unchecked
            {
                var hash = StringComparer.OrdinalIgnoreCase.GetHashCode(_adapterId);
                hash = (hash * 397) ^ _interfaceIndex;
                hash = (hash * 397) ^ _originalAutomaticMetric.GetHashCode();
                return (hash * 397) ^ _originalMetric;
            }
        }

        internal static MetricOverrideRecord FromJson(JsonValue json)
        {
            if (json == null || !json.IsObject)
                return null;
            var adapterId = json[_adapterIdKey]?.ToText();
            if (string.IsNullOrWhiteSpace(adapterId))
                return null;
            var index = json[_interfaceIndexKey] != null && json[_interfaceIndexKey].TryGetInt32(out var parsedIndex) ? parsedIndex : 0;
            var autoMetric = json[_originalAutoKey] != null && json[_originalAutoKey].TryGetBoolean(out var parsedAuto) && parsedAuto;
            var metric = json[_originalMetricKey] != null && json[_originalMetricKey].TryGetInt32(out var parsedMetric) ? parsedMetric : 0;
            return new MetricOverrideRecord(adapterId.Trim(), index, autoMetric, metric);
        }
        /// <summary>Determines whether two records represent the same adapter metric state.</summary>
        public static bool operator ==(MetricOverrideRecord left, MetricOverrideRecord right) => Equals(left, right);
        /// <summary>Determines whether two records represent different adapter metric states.</summary>
        public static bool operator !=(MetricOverrideRecord left, MetricOverrideRecord right) => !Equals(left, right);
    }
}