namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// Contacts every address of a local network in the background, so that the hosts present there appear among the
    /// neighbors that <see cref="INetworkAdapters.GetLanNeighbors"/> returns.
    /// </summary>
    public interface ILanSweeper
    {
        /// <summary>Starts a sweep unless one is still running. The method returns immediately.</summary>
        /// <param name="adapterId">The adapter whose local network is swept.</param>
        /// <returns><see langword="true"/> if a sweep was started; otherwise <see langword="false"/>.</returns>
        bool TryStart(string adapterId);
    }
}