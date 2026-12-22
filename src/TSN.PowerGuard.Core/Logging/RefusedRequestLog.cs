using System;
using System.Collections.Generic;
using System.Linq;

namespace TSN.PowerGuard.Logging
{
    /// <summary>
    /// Records refused requests without letting them fill the event log: the first request of a Windows session is
    /// recorded at once, the following ones as one count per minute.
    /// </summary>
    public sealed class RefusedRequestLog
    {
        /// <summary>Initializes the record of refused requests.</summary>
        /// <param name="log">The event log.</param>
        /// <param name="clock">Returns a time that never goes back, such as the time since the computer started.</param>
        /// <exception cref="ArgumentNullException">An argument is <see langword="null"/>.</exception>
        public RefusedRequestLog(IEventLog log, Func<TimeSpan> clock)
        {
            _log = log ?? throw new ArgumentNullException(nameof(log));
            _clock = clock ?? throw new ArgumentNullException(nameof(clock));
            _sessions = new Dictionary<int, Session>();
        }



        private static readonly TimeSpan _interval = TimeSpan.FromMinutes(1);

        private readonly IEventLog _log;
        private readonly Func<TimeSpan> _clock;
        private readonly Dictionary<int, Session> _sessions;



        /// <summary>Records a refused request.</summary>
        /// <param name="request">The type of the request.</param>
        /// <param name="sessionId">The Windows session of the application.</param>
        public void Write(string request, int sessionId)
        {
            lock (_sessions)
                if (_sessions.TryGetValue(sessionId, out var session))
                    session.Count++;
                else
                {
                    _sessions.Add(sessionId, new Session(_clock()));
                    _log.Write(EventIds.RequestRefused, request, sessionId);
                }
        }
        /// <summary>Records the counts whose minute is over. It is to be called regularly.</summary>
        public void Flush()
        {
            lock (_sessions)
            {
                if (_sessions.Count == 0)
                    return;
                var now = _clock();
                foreach (var session in _sessions.Where(x => now - x.Value.Since >= _interval).ToArray())
                {
                    _sessions.Remove(session.Key);
                    if (session.Value.Count == 0)
                        continue;
                    _log.Write(EventIds.RequestsRefused, session.Value.Count, session.Key);
                    _sessions.Add(session.Key, new Session(now));
                }
            }
        }



        private sealed class Session
        {
            public Session(TimeSpan since) => Since = since;



            public TimeSpan Since { get; }
            public int Count { get; set; }
        }
    }
}