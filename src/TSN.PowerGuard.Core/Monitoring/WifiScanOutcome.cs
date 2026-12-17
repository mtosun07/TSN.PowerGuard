using System;
using System.Collections.Generic;

namespace TSN.PowerGuard.Monitoring
{
    /// <summary>Specifies the outcome of starting a Wi-Fi scan.</summary>
    public enum WifiScanOutcome
    {
        /// <summary>No outcome is specified.</summary>
        None = 0,
        /// <summary>The scan request was accepted on at least one adapter.</summary>
        Started = 1,
        /// <summary>No Wi-Fi adapter with its radio turned on is available.</summary>
        NoUsableAdapter = 2,
        /// <summary>The operating system denied Wi-Fi scan access (for example Windows location permission is off).</summary>
        AccessDenied = 3,
        /// <summary>The scan was put off because a connection is being established. It says nothing about which networks are visible.</summary>
        Deferred = 4
    }

    /// <summary>The result of reading visible Wi-Fi networks.</summary>
    public sealed class WifiBssResult
    {
        /// <summary>Initializes a visible Wi-Fi network query result.</summary>
        /// <param name="entries">The visible BSS entries.</param>
        /// <param name="accessDenied"><see langword="true"/> if access was denied by the operating system.</param>
        public WifiBssResult(IReadOnlyList<WifiBssEntry> entries, bool accessDenied)
        {
            _entries = entries ?? Array.Empty<WifiBssEntry>();
            _accessDenied = accessDenied;
        }



        private readonly IReadOnlyList<WifiBssEntry> _entries;
        private readonly bool _accessDenied;

        /// <summary>Gets the visible BSS entries across all active Wi-Fi adapters.</summary>
        public IReadOnlyList<WifiBssEntry> Entries => _entries;
        /// <summary>Gets a value indicating whether reading visible networks was denied by the operating system.</summary>
        public bool AccessDenied => _accessDenied;
    }
}