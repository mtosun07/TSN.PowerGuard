using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Net.Sockets;
using System.Security;
using System.Security.Cryptography;
using System.Text;

namespace TSN.PowerGuard.Updates
{
    /// <summary>Why a check for updates or the installation of an update failed, as far as the user can act on it.</summary>
    public enum UpdateFailureKind
    {
        /// <summary>No failure.</summary>
        None = 0,
        /// <summary>The server could not be reached, did not answer in time or the connection was lost.</summary>
        Connection = 1,
        /// <summary>The server was reached but did not give what was asked for.</summary>
        Server = 2,
        /// <summary>The update file could not be received or written.</summary>
        File = 3,
        /// <summary>The user did not give the administrator approval that the setup needs.</summary>
        ApprovalDeclined = 4,
        /// <summary>Windows could not start the setup.</summary>
        SetupNotStarted = 5,
        /// <summary>The download took too long and was stopped.</summary>
        TimedOut = 6,
        /// <summary>Any other failure.</summary>
        Unknown = 7
    }

    /// <summary>
    /// Sorts the exceptions of the update check and installation. Their messages are not shown to the user: they are not
    /// translated and can hold paths with the name of the user.
    /// </summary>
    public static class UpdateFailure
    {
        private const int _errorCancelled = 1223;



        /// <summary>Tells whether an exception is a failure that the system or the network can cause, and is to be reported to the user. Any other exception is a programming error and is not caught.</summary>
        /// <param name="exception">The exception.</param>
        /// <returns><see langword="true"/> if the exception is to be reported.</returns>
        public static bool IsReportable(Exception exception) => exception is Win32Exception || exception is HttpRequestException || exception is WebException || exception is IOException || exception is UnauthorizedAccessException || exception is TimeoutException || exception is OperationCanceledException || exception is CryptographicException || exception is SecurityException;
        /// <summary>Gets the kind of the failure that an exception reports.</summary>
        /// <param name="exception">The exception.</param>
        /// <returns>The kind of the failure.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="exception"/> is <see langword="null"/>.</exception>
        public static UpdateFailureKind Classify(Exception exception)
        {
            if (exception == null)
                throw new ArgumentNullException(nameof(exception));
            if (exception is Win32Exception win32)
                return win32.NativeErrorCode == _errorCancelled ? UpdateFailureKind.ApprovalDeclined : UpdateFailureKind.SetupNotStarted;
            if (exception is HttpRequestException)
                return exception.InnerException is WebException || exception.InnerException is IOException || exception.InnerException is SocketException ? UpdateFailureKind.Connection : UpdateFailureKind.Server;
            if (exception is WebException || exception is OperationCanceledException)
                return UpdateFailureKind.Connection;
            if (exception is TimeoutException)
                return UpdateFailureKind.TimedOut;
            return exception is IOException || exception is UnauthorizedAccessException ? UpdateFailureKind.File : UpdateFailureKind.Unknown;
        }
        /// <summary>Describes a failure for a problem report with the types and error codes of the exception and its causes, without their messages.</summary>
        /// <param name="exception">The exception.</param>
        /// <returns>The description, such as <c>HttpRequestException (0x80131500) &gt; WebException (NameResolutionFailure)</c>.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="exception"/> is <see langword="null"/>.</exception>
        public static string Describe(Exception exception)
        {
            if (exception == null)
                throw new ArgumentNullException(nameof(exception));
            var builder = new StringBuilder();
            for (var current = exception; current != null; current = current.InnerException)
            {
                if (builder.Length != 0)
                    builder.Append(" > ");
                builder.Append(current.GetType().Name).Append(" (");
                if (current is Win32Exception win32)
                    builder.Append("Win32 ").Append(win32.NativeErrorCode.ToString(CultureInfo.InvariantCulture));
                else if (current is WebException web)
                    builder.Append(web.Status.ToString());
                else
                    builder.Append("0x").Append(current.HResult.ToString("X8", CultureInfo.InvariantCulture));
                builder.Append(')');
            }
            return builder.ToString();
        }
    }
}