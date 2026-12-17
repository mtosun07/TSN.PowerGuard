using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using TSN.PowerGuard.Monitoring;

namespace TSN.PowerGuard.Service
{
    /// <summary>
    /// Shuts the computer down or hibernates it with the shutdown tool of Windows, which is present on every supported
    /// version and works whether or not a user is signed in.
    /// </summary>
    internal sealed class SystemShutdown : ISystemShutdown
    {
        public SystemShutdown(Func<string> comment) => _comment = comment;



        private const string _tool = "shutdown.exe";
        private const string _arguments = "/s /t 0 /c \"{0}\"";
        private const string _forceArgument = " /f";
        private const string _hibernateArguments = "/h";
        private const int _capabilitiesSize = 128;
        private const int _systemS4Offset = 6;
        private const int _hiberFilePresentOffset = 8;
        private const string _exitCodeReason = "exit code {0}";
        private const int _maximumCommentLength = 500;
        private const int _waitMilliseconds = 10000;

        private readonly Func<string> _comment;



        public bool CanHibernate
        {
            get
            {
                var capabilities = new byte[_capabilitiesSize];
                return NativeMethods.GetPwrCapabilities(capabilities) && capabilities[_systemS4Offset] != 0 && capabilities[_hiberFilePresentOffset] != 0;
            }
        }



        private static bool TryRun(string arguments, out string reason)
        {
            try
            {
                using (var process = Process.Start(new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, _tool), arguments) { UseShellExecute = false, CreateNoWindow = true }))
                {
                    reason = process.WaitForExit(_waitMilliseconds) && process.ExitCode != 0 ? string.Format(CultureInfo.InvariantCulture, _exitCodeReason, process.ExitCode) : null;
                    return reason == null;
                }
            }
            catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException || ex is IOException)
            {
                reason = ex.Message;
                return false;
            }
        }

        public bool TryShutdown(bool forceCloseApplications, out string reason)
        {
            var comment = (_comment() ?? string.Empty).Replace('"', '\'');
            var arguments = string.Format(CultureInfo.InvariantCulture, _arguments, comment.Length > _maximumCommentLength ? comment.Substring(0, _maximumCommentLength) : comment) + (forceCloseApplications ? _forceArgument : string.Empty);
            return TryRun(arguments, out reason);
        }
        /// <remarks>Whether the tool returns before the computer sleeps or only after it wakes up, an exit code other than zero within the wait means that hibernation was refused.</remarks>
        public bool TryHibernate(out string reason) => TryRun(_hibernateArguments, out reason);
    }
}