using System.Collections.Generic;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// Persists the original priorities of the adapters whose priority is changed temporarily, so that they can be restored if
    /// the service stops unexpectedly.
    /// </summary>
    public interface IMetricStateStore
    {
        /// <summary>Reads the persisted records.</summary>
        /// <param name="records">When the method returns <see langword="true"/>, the records; none if no priority is changed.</param>
        /// <returns><see langword="false"/> if the records could not be read now, so that they must not be replaced; otherwise <see langword="true"/>.</returns>
        bool TryLoadMetricOverrides(out IReadOnlyList<MetricOverrideRecord> records);
        /// <summary>Persists the records.</summary>
        /// <param name="records">The records of all adapters whose original priority is not restored yet.</param>
        /// <returns><see langword="true"/> if the records were written; otherwise <see langword="false"/>.</returns>
        bool TrySaveMetricOverrides(IReadOnlyList<MetricOverrideRecord> records);
    }
}