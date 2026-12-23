using System;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// Converts <see cref="MonitorState"/> values to and from the codes used in language files and messages.
    /// </summary>
    public static class MonitorStateExtensions
    {
        private static readonly string[] _codes = { "none", "disabled", "notConfigured", "localNetworkOff", "arming", "normal", "onBackup", "witnessOnly", "allDown", "switching", "switched", "warning", "shuttingDown", "paused", "manual", "finalWarning", "checking", "unknownNetwork", "notTestable" };



        /// <summary>Returns the code of a state.</summary>
        /// <param name="state">The state.</param>
        /// <returns>The code; the code of <see cref="MonitorState.None"/> for an undefined value.</returns>
        public static string ToCode(this MonitorState state) => _codes[(int)state > 0 && (int)state < _codes.Length ? (int)state : 0];
        /// <summary>Returns the state that has the given code.</summary>
        /// <param name="code">The code. The comparison is ordinal.</param>
        /// <returns>The state, or <see cref="MonitorState.None"/> for <see langword="null"/> or an unknown code.</returns>
        public static MonitorState ParseMonitorState(string code) => (MonitorState)Math.Max(0, Array.IndexOf(_codes, code));
    }
}