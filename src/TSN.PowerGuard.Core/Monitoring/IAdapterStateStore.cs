using System.Collections.Generic;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// Persists the list of temporarily woken adapters across service restarts or unexpected power loss.
    /// </summary>
    public interface IAdapterStateStore
    {
        /// <summary>Loads any woken adapter records left from a previous run.</summary>
        /// <returns>The persisted records, or an empty list when none exist.</returns>
        IReadOnlyList<WokenAdapterRecord> LoadWokenAdapters();
        /// <summary>Persists the current set of woken adapters, or clears it when empty.</summary>
        /// <param name="adapters">The adapters currently kept open by the watcher.</param>
        void SaveWokenAdapters(IReadOnlyList<WokenAdapterRecord> adapters);
    }
}