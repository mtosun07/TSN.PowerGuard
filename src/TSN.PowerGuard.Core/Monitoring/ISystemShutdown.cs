namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// Shuts the computer down.
    /// </summary>
    public interface ISystemShutdown
    {
        /// <summary>Starts shutting the computer down.</summary>
        /// <param name="forceCloseApplications"><see langword="true"/> to close programs that block the shutdown, for example because of unsaved documents.</param>
        /// <param name="reason">When the method returns <see langword="false"/>, the reason; otherwise, <see langword="null"/>.</param>
        /// <returns><see langword="true"/> if the shutdown was started; otherwise, <see langword="false"/>.</returns>
        bool TryShutdown(bool forceCloseApplications, out string reason);
    }
}