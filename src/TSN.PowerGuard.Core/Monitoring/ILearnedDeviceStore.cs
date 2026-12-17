using System.Collections.Generic;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// Keeps what the power watcher learned about the watched devices, separately from the settings the user saves.
    /// </summary>
    public interface ILearnedDeviceStore
    {
        /// <summary>Loads the learned identities.</summary>
        /// <returns>The identities, or an empty list when none can be read.</returns>
        IReadOnlyList<LearnedDevice> LoadLearnedDevices();
        /// <summary>Replaces the stored identities.</summary>
        /// <param name="devices">The identities to keep.</param>
        void SaveLearnedDevices(IReadOnlyList<LearnedDevice> devices);
    }
}