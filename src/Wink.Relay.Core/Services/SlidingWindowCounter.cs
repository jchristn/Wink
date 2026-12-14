namespace Wink.Relay.Core.Services
{
    using System;
    using System.Collections.Concurrent;
    using System.Collections.Generic;

    /// <summary>
    /// Counts events per key over a sliding window, in memory. Thread safety: safe for concurrent use; a check and the add
    /// that follows it are atomic per key.
    /// </summary>
    public class SlidingWindowCounter
    {
        #region Public-Members

        /// <summary>
        /// Length of the window.
        /// </summary>
        public TimeSpan Window { get; }

        /// <summary>
        /// Keys tracked.
        /// </summary>
        public int Count
        {
            get
            {
                return _Events.Count;
            }
        }

        #endregion

        #region Private-Members

        private readonly ConcurrentDictionary<string, LinkedList<DateTime>> _Events = new ConcurrentDictionary<string, LinkedList<DateTime>>(StringComparer.Ordinal);

        #endregion

        #region Constructors-and-Factories

        /// <summary>
        /// Instantiate.
        /// </summary>
        /// <param name="window">Window length. Minimum one second.</param>
        /// <exception cref="ArgumentOutOfRangeException">Thrown when the window is shorter than a second.</exception>
        public SlidingWindowCounter(TimeSpan window)
        {
            if (window < TimeSpan.FromSeconds(1)) throw new ArgumentOutOfRangeException(nameof(window));
            Window = window;
        }

        #endregion

        #region Public-Methods

        /// <summary>
        /// Events for a key inside the window.
        /// </summary>
        /// <param name="key">Key.</param>
        /// <param name="nowUtc">Current time.</param>
        /// <returns>Count.</returns>
        public int CountFor(string key, DateTime nowUtc)
        {
            LinkedList<DateTime>? events;
            if (!_Events.TryGetValue(key, out events)) return 0;
            lock (events)
            {
                Trim(events, nowUtc);
                return events.Count;
            }
        }

        /// <summary>
        /// Add events when the key stays within a limit.
        /// </summary>
        /// <param name="key">Key.</param>
        /// <param name="count">Events to add. Minimum 1.</param>
        /// <param name="limit">Most events allowed in the window.</param>
        /// <param name="nowUtc">Current time.</param>
        /// <param name="retryAfterSeconds">When refused, seconds until enough events leave the window; otherwise 0.</param>
        /// <returns>True when the events were added.</returns>
        public bool TryAdd(string key, int count, int limit, DateTime nowUtc, out int retryAfterSeconds)
        {
            retryAfterSeconds = 0;
            count = Math.Max(1, count);
            LinkedList<DateTime> events = _Events.GetOrAdd(key, k => new LinkedList<DateTime>());
            lock (events)
            {
                Trim(events, nowUtc);
                if (events.Count + count > limit)
                {
                    // The oldest events that must leave before this request fits.
                    int mustLeave = Math.Min(events.Count, events.Count + count - limit);
                    LinkedListNode<DateTime>? node = events.First;
                    for (int i = 1; i < mustLeave && node != null; i++) node = node.Next;
                    DateTime leaves = node == null ? nowUtc.Add(Window) : node.Value.Add(Window);
                    retryAfterSeconds = Math.Max(1, (int)Math.Ceiling((leaves - nowUtc).TotalSeconds));
                    return false;
                }

                for (int i = 0; i < count; i++) events.AddLast(nowUtc);
                return true;
            }
        }

        /// <summary>
        /// Add events without a limit, for seeding from stored records.
        /// </summary>
        /// <param name="key">Key.</param>
        /// <param name="whenUtc">Time of the event.</param>
        public void Add(string key, DateTime whenUtc)
        {
            LinkedList<DateTime> events = _Events.GetOrAdd(key, k => new LinkedList<DateTime>());
            lock (events)
            {
                LinkedListNode<DateTime>? node = events.Last;
                while (node != null && node.Value > whenUtc) node = node.Previous;
                if (node == null) events.AddFirst(whenUtc);
                else events.AddAfter(node, whenUtc);
            }
        }

        /// <summary>
        /// Take back the newest events of a key, when the work they counted did not happen.
        /// </summary>
        /// <param name="key">Key.</param>
        /// <param name="count">Events to remove.</param>
        public void Release(string key, int count)
        {
            LinkedList<DateTime>? events;
            if (count < 1 || !_Events.TryGetValue(key, out events)) return;
            lock (events)
            {
                for (int i = 0; i < count && events.Count > 0; i++) events.RemoveLast();
            }
        }

        /// <summary>
        /// Forget keys with no events inside the window.
        /// </summary>
        /// <param name="nowUtc">Current time.</param>
        public void Sweep(DateTime nowUtc)
        {
            foreach (KeyValuePair<string, LinkedList<DateTime>> kvp in _Events)
            {
                lock (kvp.Value)
                {
                    Trim(kvp.Value, nowUtc);
                    if (kvp.Value.Count < 1) _Events.TryRemove(kvp.Key, out _);
                }
            }
        }

        /// <summary>
        /// Forget everything.
        /// </summary>
        public void Clear()
        {
            _Events.Clear();
        }

        #endregion

        #region Private-Methods

        private void Trim(LinkedList<DateTime> events, DateTime nowUtc)
        {
            DateTime cutoff = nowUtc - Window;
            while (events.First != null && events.First.Value <= cutoff) events.RemoveFirst();
        }

        #endregion
    }
}
