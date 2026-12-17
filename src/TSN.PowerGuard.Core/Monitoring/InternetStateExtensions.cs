using System;
using System.Collections.Generic;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>
    /// Converts <see cref="InternetState"/> values to and from the text codes used in JSON messages and language keys.
    /// </summary>
    public static class InternetStateExtensions
    {
        private const string _noneCode = "none";

        private static readonly Dictionary<InternetState, string> _toCode = new Dictionary<InternetState, string>
        {
            [InternetState.None] = _noneCode,
            [InternetState.Disabled] = "disabled",
            [InternetState.Paused] = "paused",
            [InternetState.Online] = "online",
            [InternetState.BackupOnline] = "backupOnline",
            [InternetState.Switching] = "switching",
            [InternetState.Offline] = "offline",
            [InternetState.LocalNetworkOff] = "localNetworkOff",
            [InternetState.Checking] = "checking"
        };
        private static readonly Dictionary<string, InternetState> _fromCode = CreateReverseMap();



        private static Dictionary<string, InternetState> CreateReverseMap()
        {
            var map = new Dictionary<string, InternetState>(StringComparer.Ordinal);
            foreach (var pair in _toCode)
                map[pair.Value] = pair.Key;
            return map;
        }

        /// <summary>Returns the text code of an internet watcher state.</summary>
        /// <param name="state">The state.</param>
        /// <returns>The code used in messages and language keys.</returns>
        public static string ToCode(this InternetState state) => _toCode.TryGetValue(state, out var code) ? code : _noneCode;
        /// <summary>Parses a text code into an <see cref="InternetState"/>.</summary>
        /// <param name="code">The text code.</param>
        /// <returns>The matching state, or <see cref="InternetState.None"/> when the code is unknown.</returns>
        public static InternetState ParseInternetState(string code) => code != null && _fromCode.TryGetValue(code, out var state) ? state : InternetState.None;
    }
}