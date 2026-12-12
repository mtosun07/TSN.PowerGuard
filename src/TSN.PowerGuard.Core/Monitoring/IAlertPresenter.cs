namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// Makes sure that a warning of the watcher can be seen by the signed-in users.
    /// </summary>
    /// <remarks>
    /// The warning itself is part of the published <see cref="MonitorStatus"/>; the presenter only has to make sure
    /// that something is there to show it.
    /// </remarks>
    public interface IAlertPresenter
    {
        /// <summary>Makes sure that the warning is shown.</summary>
        /// <param name="reason">When the method returns <see langword="false"/>, the reason; otherwise, <see langword="null"/>.</param>
        /// <returns><see langword="true"/> if the warning is or will be shown to a user; otherwise, <see langword="false"/>.</returns>
        bool TryPresent(out string reason);
    }
}