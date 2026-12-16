namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// Persists any active temporary interface metric override so it can be restored if the service stops unexpectedly.
    /// </summary>
    public interface IMetricStateStore
    {
        /// <summary>Reads the currently persisted temporary metric override, if any.</summary>
        /// <returns>The persisted override record, or <see langword="null"/>.</returns>
        MetricOverrideRecord LoadMetricOverride();
        /// <summary>Persists or clears the temporary metric override record.</summary>
        /// <param name="record">The override record to save, or <see langword="null"/> to clear it.</param>
        void SaveMetricOverride(MetricOverrideRecord record);
    }
}