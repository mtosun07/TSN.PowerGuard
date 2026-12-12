using System;

namespace TSN.PowerGuard.Configuration
{
    /// <summary>Converts <see cref="ConnectionKind"/> values to and from the codes stored in the settings file.</summary>
    public static class ConnectionKindExtensions
    {
        private const string _automaticCode = "auto";
        private const string _wifiCode = "wifi";
        private const string _ethernetCode = "ethernet";



        /// <summary>Returns the code under which a connection kind is stored in the settings file.</summary>
        /// <param name="kind">The connection kind.</param>
        /// <returns><c>wifi</c>, <c>ethernet</c> or, for every other value, <c>auto</c>.</returns>
        public static string ToCode(this ConnectionKind kind) => kind == ConnectionKind.Wifi ? _wifiCode : kind == ConnectionKind.Ethernet ? _ethernetCode : _automaticCode;
        /// <summary>Returns the connection kind that a stored code stands for.</summary>
        /// <param name="code">The stored code. The comparison is ordinal and ignores case.</param>
        /// <returns>The connection kind; <see cref="ConnectionKind.Automatic"/> when <paramref name="code"/> is <see langword="null"/> or not a known code.</returns>
        public static ConnectionKind ParseConnectionKind(string code) => string.Equals(code, _wifiCode, StringComparison.OrdinalIgnoreCase) ? ConnectionKind.Wifi : string.Equals(code, _ethernetCode, StringComparison.OrdinalIgnoreCase) ? ConnectionKind.Ethernet : ConnectionKind.Automatic;
    }
}