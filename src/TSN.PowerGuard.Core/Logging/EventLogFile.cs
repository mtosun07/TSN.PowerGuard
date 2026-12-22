using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using TSN.PowerGuard.Localization;

namespace TSN.PowerGuard.Logging
{
    /// <summary>
    /// The event log file. When the file grows beyond its size limit it is kept as the old log file, replacing the
    /// previous one, and a new file is started.
    /// </summary>
    /// <remarks>
    /// Writing never throws because of the file system, so that a full disk or a locked file cannot stop the watcher.
    /// An event that cannot be written is kept in memory and written with the next event or by <see cref="Flush"/>.
    /// When too many events wait, the oldest are dropped and their number is recorded.
    /// </remarks>
    public sealed class EventLogFile : IEventLog
    {
        /// <summary>Initializes an event log file.</summary>
        /// <param name="path">The path of the log file. Its folder is created when it does not exist.</param>
        /// <param name="oldPath">The path under which the log file is kept when it exceeds the size limit.</param>
        /// <param name="clock">Returns the current local time.</param>
        /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
        public EventLogFile(string path, string oldPath, Func<DateTime> clock)
        {
            _path = path ?? throw new ArgumentNullException(nameof(path));
            _oldPath = oldPath ?? throw new ArgumentNullException(nameof(oldPath));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _maxKilobytes = _defaultMaxKilobytes;
            _unwritten = new Queue<string>();
        }



        private const int _defaultMaxKilobytes = 1024;
        private const int _bytesPerKilobyte = 1024;
        private const int _maximumUnwritten = 256;
        private const int _unbuffered = 1;
        private const string _lineBreak = "\r\n";

        private static readonly UTF8Encoding _encoding = new UTF8Encoding(true);

        private readonly object _gate = new object();
        private readonly string _path;
        private readonly string _oldPath;
        private readonly Func<DateTime> _clock;
        private readonly Queue<string> _unwritten;
        private int _dropped;
        private volatile Translator _translator;
        private volatile int _maxKilobytes;

        /// <summary>Gets or sets the translator that supplies the descriptions. With <see langword="null"/> the event identifier is written as the description.</summary>
        public Translator Translator
        {
            get => _translator;
            set => _translator = value;
        }
        /// <summary>Gets or sets the size, in kilobytes, above which the log file is rotated.</summary>
        public int MaxKilobytes
        {
            get => _maxKilobytes;
            set => _maxKilobytes = value;
        }



        private void Rotate()
        {
            var file = new FileInfo(_path);
            if (!file.Exists)
                Directory.CreateDirectory(file.DirectoryName);
            else if (file.Length > (long)_maxKilobytes * _bytesPerKilobyte)
            {
                try
                {
                    if (File.Exists(_oldPath))
                        File.Replace(_path, _oldPath, null);
                    else
                        File.Move(_path, _oldPath);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                }
            }
        }
        private void Append(string text)
        {
            using (var stream = new FileStream(_path, FileMode.Append, FileAccess.Write, FileShare.Read, _unbuffered))
            {
                var length = stream.Length;
                var bytes = _encoding.GetBytes(length == 0L ? (char)0xFEFF + text : text);
                try
                {
                    stream.Write(bytes, 0, bytes.Length);
                }
                catch (IOException)
                {
                    stream.SetLength(length);
                    throw;
                }
            }
        }
        private string Format(string eventId, params object[] values) => LogEntry.Format(_clock(), eventId, values, _translator) + _lineBreak;
        private void WriteUnwritten()
        {
            if (_unwritten.Count == 0)
                return;
            try
            {
                Rotate();
                Append((_dropped > 0 ? Format(EventIds.EventsLost, _dropped) : string.Empty) + string.Concat(_unwritten));
                _unwritten.Clear();
                _dropped = 0;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
        }

        /// <inheritdoc/>
        /// <exception cref="ArgumentNullException"><paramref name="eventId"/> is <see langword="null"/>.</exception>
        public void Write(string eventId, params object[] values)
        {
            var line = Format(eventId, values ?? Array.Empty<object>());
            lock (_gate)
            {
                _unwritten.Enqueue(line);
                WriteUnwritten();
                if (_unwritten.Count <= _maximumUnwritten)
                    return;
                _unwritten.Dequeue();
                _dropped++;
            }
        }
        /// <summary>Tries again to write the events that could not be written. It does nothing when no event waits.</summary>
        public void Flush()
        {
            lock (_gate)
                WriteUnwritten();
        }

        /// <summary>Reads the entries of a log file while it may still be written to.</summary>
        /// <param name="path">The path of the log file.</param>
        /// <returns>The entries in file order, without empty lines. The list is empty when the file does not exist or cannot be read.</returns>
        /// <exception cref="ArgumentNullException"><paramref name="path"/> is <see langword="null"/>.</exception>
        public static IReadOnlyList<LogEntry> Read(string path)
        {
            if (path == null)
                throw new ArgumentNullException(nameof(path));
            var entries = new List<LogEntry>();
            try
            {
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (var reader = new StreamReader(stream, Encoding.UTF8))
                    for (var line = reader.ReadLine(); line != null; line = reader.ReadLine())
                        if (line.Length > 0)
                            entries.Add(LogEntry.Parse(line));
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
            }
            return entries;
        }
    }
}