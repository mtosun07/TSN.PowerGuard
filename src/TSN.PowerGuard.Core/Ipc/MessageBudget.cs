using System;

namespace TSN.PowerGuard.Ipc
{
    /// <summary>
    /// The number of messages that may still be received: each message takes one, and the budget fills up again over
    /// time to its limit. It is not safe for use by several threads at once.
    /// </summary>
    internal sealed class MessageBudget
    {
        public MessageBudget(int limit, int perSecond, TimeSpan now)
        {
            _limit = limit;
            _perSecond = perSecond;
            _available = limit;
            _updated = now;
        }



        private readonly int _limit;
        private readonly int _perSecond;
        private double _available;
        private TimeSpan _updated;



        private void Fill(TimeSpan now)
        {
            _available = Math.Min(_limit, _available + (now - _updated).TotalSeconds * _perSecond);
            _updated = now;
        }

        public bool IsFull(TimeSpan now)
        {
            Fill(now);
            return _available >= _limit;
        }
        public bool TryTake(TimeSpan now)
        {
            Fill(now);
            if (_available < 1D)
                return false;
            _available--;
            return true;
        }
    }
}