namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// Shuts the computer down or hibernates it.
    /// </summary>
    public interface ISystemShutdown
    {
        /// <summary>Starts shutting the computer down.</summary>
        /// <param name="forceCloseApplications"><see langword="true"/> to close programs that block the shutdown, for example because of unsaved documents.</param>
        /// <param name="reason">When the method returns <see langword="false"/>, the reason; otherwise, <see langword="null"/>.</param>
        /// <returns><see langword="true"/> if the shutdown was started; otherwise, <see langword="false"/>.</returns>
        bool TryShutdown(bool forceCloseApplications, out string reason);
        /// <summary>Gets a value indicating whether the computer can hibernate: Windows supports it and the hibernation file is present.</summary>
        bool CanHibernate { get; }
        /// <summary>Starts hibernating the computer. Open programs and unsaved documents are kept and come back when the computer is started again.</summary>
        /// <param name="reason">When the method returns <see langword="false"/>, the reason; otherwise, <see langword="null"/>.</param>
        /// <returns><see langword="true"/> if hibernation was started; otherwise, <see langword="false"/>.</returns>
        bool TryHibernate(out string reason);
    }
}