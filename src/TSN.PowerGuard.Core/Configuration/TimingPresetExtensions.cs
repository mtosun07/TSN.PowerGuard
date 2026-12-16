using System;

namespace TSN.PowerGuard.Configuration
{
    /// <summary>Converts <see cref="TimingPreset"/> values to and from codes and timing pairs.</summary>
    public static class TimingPresetExtensions
    {
        private const int _fastOutageSeconds = 45;
        private const int _fastWarningSeconds = 30;
        private const int _balancedOutageSeconds = 90;
        private const int _balancedWarningSeconds = 60;
        private const int _cautiousOutageSeconds = 150;
        private const int _cautiousWarningSeconds = 60;
        private const string _fastCode = "fast";
        private const string _balancedCode = "balanced";
        private const string _cautiousCode = "cautious";
        private const string _customCode = "custom";
        private const string _noneCode = "none";



        /// <summary>Returns the code of a preset.</summary>
        /// <param name="preset">The preset.</param>
        /// <returns>The code stored in settings files.</returns>
        public static string ToCode(this TimingPreset preset)
        {
            switch (preset)
            {
                case TimingPreset.Fast:
                    return _fastCode;
                case TimingPreset.Balanced:
                    return _balancedCode;
                case TimingPreset.Cautious:
                    return _cautiousCode;
                case TimingPreset.Custom:
                    return _customCode;
                default:
                    return _noneCode;
            }
        }
        /// <summary>Parses a preset code.</summary>
        /// <param name="code">The code. The comparison is ordinal ignoring case.</param>
        /// <returns>The matching preset, or <see cref="TimingPreset.None"/> when unknown.</returns>
        public static TimingPreset ParseTimingPreset(string code)
        {
            if (string.Equals(code, _fastCode, StringComparison.OrdinalIgnoreCase))
                return TimingPreset.Fast;
            if (string.Equals(code, _balancedCode, StringComparison.OrdinalIgnoreCase))
                return TimingPreset.Balanced;
            if (string.Equals(code, _cautiousCode, StringComparison.OrdinalIgnoreCase))
                return TimingPreset.Cautious;
            if (string.Equals(code, _customCode, StringComparison.OrdinalIgnoreCase))
                return TimingPreset.Custom;
            return TimingPreset.None;
        }
        /// <summary>Gets the outage threshold and warning duration defined by a built-in preset.</summary>
        /// <param name="preset">The preset.</param>
        /// <param name="outageSeconds">When the method returns <see langword="true"/>, the outage threshold in seconds.</param>
        /// <param name="warningSeconds">When the method returns <see langword="true"/>, the warning duration in seconds.</param>
        /// <returns><see langword="true"/> for <see cref="TimingPreset.Fast"/>, <see cref="TimingPreset.Balanced"/> and <see cref="TimingPreset.Cautious"/>; otherwise <see langword="false"/>.</returns>
        public static bool TryGetTimings(this TimingPreset preset, out int outageSeconds, out int warningSeconds)
        {
            switch (preset)
            {
                case TimingPreset.Fast:
                    outageSeconds = _fastOutageSeconds;
                    warningSeconds = _fastWarningSeconds;
                    return true;
                case TimingPreset.Balanced:
                    outageSeconds = _balancedOutageSeconds;
                    warningSeconds = _balancedWarningSeconds;
                    return true;
                case TimingPreset.Cautious:
                    outageSeconds = _cautiousOutageSeconds;
                    warningSeconds = _cautiousWarningSeconds;
                    return true;
                default:
                    outageSeconds = 0;
                    warningSeconds = 0;
                    return false;
            }
        }
        /// <summary>Finds the preset matching a pair of timings.</summary>
        /// <param name="outageSeconds">The outage threshold in seconds.</param>
        /// <param name="warningSeconds">The warning duration in seconds.</param>
        /// <returns>The matching built-in preset, or <see cref="TimingPreset.Custom"/>.</returns>
        public static TimingPreset FromTimings(int outageSeconds, int warningSeconds)
        {
            if (outageSeconds == _fastOutageSeconds && warningSeconds == _fastWarningSeconds)
                return TimingPreset.Fast;
            if (outageSeconds == _balancedOutageSeconds && warningSeconds == _balancedWarningSeconds)
                return TimingPreset.Balanced;
            if (outageSeconds == _cautiousOutageSeconds && warningSeconds == _cautiousWarningSeconds)
                return TimingPreset.Cautious;
            return TimingPreset.Custom;
        }
    }
}