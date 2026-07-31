using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Reflection;

namespace CashEngine.Core
{
    /// <summary>Controls whether published events are dispatched immediately or queued for a later flush.</summary>
    public enum EventDispatchMode
    {
        /// <summary>Dispatches events during the publish call.</summary>
        Immediate,

        /// <summary>Queues events until <see cref="EventBus.Flush"/> is called.</summary>
        Queued
    }

    /// <summary>Controls how normal event publication handles subscriber exceptions.</summary>
    public enum EventExceptionPolicy
    {
        /// <summary>Stops dispatch and rethrows the first subscriber exception.</summary>
        Propagate,

        /// <summary>Invokes remaining subscribers, then throws an aggregate exception.</summary>
        Continue,

        /// <summary>Invokes remaining subscribers and records exceptions without throwing them.</summary>
        Suppress
    }

    /// <summary>Provides diagnostic information about an event dispatch.</summary>
    public sealed class EventDispatchResult
    {
        internal EventDispatchResult(Type eventType, int subscriberCount, int invokedCount, IReadOnlyList<Exception> exceptions, TimeSpan duration)
        {
            EventType = eventType;
            SubscriberCount = subscriberCount;
            InvokedCount = invokedCount;
            Exceptions = exceptions;
            Duration = duration;
        }

        /// <summary>Gets the published event type.</summary>
        public Type EventType { get; }

        /// <summary>Gets the number of live subscribers considered for dispatch.</summary>
        public int SubscriberCount { get; }

        /// <summary>Gets the number of subscribers invoked.</summary>
        public int InvokedCount { get; }

        /// <summary>Gets subscriber exceptions captured during dispatch.</summary>
        public IReadOnlyList<Exception> Exceptions { get; }

        /// <summary>Gets the elapsed dispatch duration.</summary>
        public TimeSpan Duration { get; }

        /// <summary>Gets whether every invoked subscriber completed successfully.</summary>
        public bool Succeeded => Exceptions.Count == 0;
    }

    /// <summary>Contains cumulative, immutable dispatch statistics for an event type.</summary>
    public sealed class EventStatistics
    {
        internal EventStatistics(Type eventType, long publishedCount, long queuedCount, long delayedCount, long deliveredCount, long failureCount, TimeSpan totalDispatchDuration)
        {
            EventType = eventType;
            PublishedCount = publishedCount;
            QueuedCount = queuedCount;
            DelayedCount = delayedCount;
            DeliveredCount = deliveredCount;
            FailureCount = failureCount;
            TotalDispatchDuration = totalDispatchDuration;
        }

        /// <summary>Gets the event type these statistics describe.</summary>
        public Type EventType { get; }

        /// <summary>Gets the number of publish requests.</summary>
        public long PublishedCount { get; }

        /// <summary>Gets the number of events placed in the immediate queue.</summary>
        public long QueuedCount { get; }

        /// <summary>Gets the number of events scheduled for delayed publishing.</summary>
        public long DelayedCount { get; }

        /// <summary>Gets the number of subscriber invocations.</summary>
        public long DeliveredCount { get; }

        /// <summary>Gets the number of subscriber failures.</summary>
        public long FailureCount { get; }

        /// <summary>Gets total time spent dispatching this event type.</summary>
        public TimeSpan TotalDispatchDuration { get; }

        /// <summary>Gets average dispatch duration, or zero when no event was published.</summary>
        public TimeSpan AverageDispatchDuration => PublishedCount == 0 ? TimeSpan.Zero : TimeSpan.FromTicks(TotalDispatchDuration.Ticks / PublishedCount);
    }

    /// <summary>Represents an optional diagnostic message emitted by <see cref="EventBus"/>.</summary>
    public sealed class EventLogEntry
    {
        internal EventLogEntry(string message, Type eventType, Exception exception)
        {
            Message = message;
            EventType = eventType;
            Exception = exception;
            TimestampUtc = DateTime.UtcNow;
        }

        /// <summary>Gets the diagnostic message.</summary>
        public string Message { get; }

        /// <summary>Gets the related event type, when applicable.</summary>
        public Type EventType { get; }

        /// <summary>Gets the related exception, when applicable.</summary>
        public Exception Exception { get; }

        /// <summary>Gets when the entry was created, in UTC.</summary>
        public DateTime TimestampUtc { get; }
    }

    /// <summary>
    /// Dispatches strongly typed events with deterministic priority ordering, optional queuing, delayed publishing, and diagnostics.
    /// This class is intended to be used from the game's main thread.
    /// </summary>
    public sealed class EventBus : IService
    {
        private readonly Dictionary<Type, List<ISubscription>> _subscriptions = new Dictionary<Type, List<ISubscription>>();
        private readonly Dictionary<Type, MutableStatistics> _statistics = new Dictionary<Type, MutableStatistics>();
        private readonly Queue<IEvent> _queuedEvents = new Queue<IEvent>();
        private readonly List<DelayedEvent> _delayedEvents = new List<DelayedEvent>();
        private long _nextSequence;
        private double _elapsedSeconds;
        private bool _isPaused;

        /// <summary>Gets or sets the default dispatch mode for <see cref="Publish{TEvent}"/>.</summary>
        public EventDispatchMode DispatchMode { get; set; } = EventDispatchMode.Immediate;

        /// <summary>Gets or sets the exception policy used by <see cref="Publish{TEvent}"/>.</summary>
        public EventExceptionPolicy ExceptionPolicy { get; set; } = EventExceptionPolicy.Propagate;

        /// <summary>Gets or sets an optional diagnostic sink. Exceptions from this sink are ignored.</summary>
        public Action<EventLogEntry> DebugLogger { get; set; }

        /// <summary>Gets whether event dispatch is paused.</summary>
        public bool IsPaused => _isPaused;

        /// <summary>Gets the total number of live subscribers across all event types.</summary>
        public int TotalSubscriberCount
        {
            get
            {
                int count = 0;
                foreach (List<ISubscription> subscriptions in _subscriptions.Values)
                {
                    RemoveDeadSubscriptions(subscriptions);
                    count += subscriptions.Count;
                }

                return count;
            }
        }

        /// <summary>Subscribes a handler with normal priority.</summary>
        public void Subscribe<TEvent>(Action<TEvent> handler)
            where TEvent : IEvent
        {
            Subscribe(handler, 0);
        }

        /// <summary>Subscribes a handler with an explicit priority. Higher priorities run first.</summary>
        public void Subscribe<TEvent>(Action<TEvent> handler, int priority)
            where TEvent : IEvent
        {
            AddSubscription(handler, priority, false, false);
        }

        /// <summary>Subscribes a handler and returns a disposable token that removes it.</summary>
        public IDisposable SubscribeDisposable<TEvent>(Action<TEvent> handler, int priority = 0)
            where TEvent : IEvent
        {
            return AddSubscription(handler, priority, false, true);
        }

        /// <summary>Subscribes a handler that is removed after its first successful invocation.</summary>
        public IDisposable SubscribeOnce<TEvent>(Action<TEvent> handler, int priority = 0)
            where TEvent : IEvent
        {
            return AddSubscription(handler, priority, true, true);
        }

        /// <summary>
        /// Subscribes without retaining the handler target. The subscription is removed automatically when the target is collected.
        /// Static handlers are subscribed normally because they have no target to collect.
        /// </summary>
        public IDisposable SubscribeWeak<TEvent>(Action<TEvent> handler, int priority = 0)
            where TEvent : IEvent
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            return AddSubscription(new WeakEventSubscription<TEvent>(handler, priority, _nextSequence++));
        }

        /// <summary>Removes a previously registered strong handler.</summary>
        public void Unsubscribe<TEvent>(Action<TEvent> handler)
            where TEvent : IEvent
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            List<ISubscription> subscriptions;
            if (!_subscriptions.TryGetValue(typeof(TEvent), out subscriptions))
            {
                return;
            }

            subscriptions.RemoveAll(subscription => subscription.Matches(handler));
            RemoveEmptySubscriptionList(typeof(TEvent), subscriptions);
        }

        /// <summary>Publishes an event using the configured dispatch and exception policies.</summary>
        public void Publish<TEvent>(TEvent eventData)
            where TEvent : IEvent
        {
            ValidateEvent(eventData);
            GetStatistics(typeof(TEvent)).PublishedCount++;

            if (_isPaused || DispatchMode == EventDispatchMode.Queued)
            {
                Queue(eventData, false);
                return;
            }

            Dispatch(eventData, ExceptionPolicy);
        }

        /// <summary>Publishes an event immediately while capturing all subscriber failures.</summary>
        public EventDispatchResult PublishSafely<TEvent>(TEvent eventData)
            where TEvent : IEvent
        {
            ValidateEvent(eventData);
            GetStatistics(typeof(TEvent)).PublishedCount++;
            return Dispatch(eventData, EventExceptionPolicy.Suppress);
        }

        /// <summary>Schedules an event using the EventBus virtual clock.</summary>
        public void PublishDelayed<TEvent>(TEvent eventData, float delaySeconds)
            where TEvent : IEvent
        {
            ValidateEvent(eventData);
            if (float.IsNaN(delaySeconds) || float.IsInfinity(delaySeconds) || delaySeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(delaySeconds), "Delay must be finite and non-negative.");
            }

            MutableStatistics statistics = GetStatistics(typeof(TEvent));
            statistics.PublishedCount++;
            statistics.DelayedCount++;
            _delayedEvents.Add(new DelayedEvent(eventData, _elapsedSeconds + delaySeconds, _nextSequence++));
            _delayedEvents.Sort(DelayedEventComparer.Instance);
        }

        /// <summary>Advances the virtual clock and dispatches delayed events that have become due.</summary>
        public void AdvanceTime(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(deltaTime), "Delta time must be finite and non-negative.");
            }

            _elapsedSeconds += deltaTime;
            int dueCount = 0;
            while (dueCount < _delayedEvents.Count && _delayedEvents[dueCount].DueSeconds <= _elapsedSeconds)
            {
                IEvent eventData = _delayedEvents[dueCount].EventData;
                if (_isPaused || DispatchMode == EventDispatchMode.Queued)
                {
                    Queue(eventData, false);
                }
                else
                {
                    Dispatch(eventData, ExceptionPolicy);
                }

                dueCount++;
            }

            if (dueCount > 0)
            {
                _delayedEvents.RemoveRange(0, dueCount);
            }
        }

        /// <summary>Flushes queued events in first-in, first-out order.</summary>
        /// <returns>The number of events dispatched.</returns>
        public int Flush()
        {
            if (_isPaused)
            {
                return 0;
            }

            int count = 0;
            while (_queuedEvents.Count > 0)
            {
                IEvent eventData = _queuedEvents.Dequeue();
                Dispatch(eventData, ExceptionPolicy);
                count++;
            }

            return count;
        }

        /// <summary>Pauses normal and delayed event dispatch. Events published while paused are queued.</summary>
        public void Pause()
        {
            _isPaused = true;
        }

        /// <summary>Resumes dispatch and optionally flushes events accumulated while paused.</summary>
        public void Resume(bool flushQueuedEvents = true)
        {
            _isPaused = false;
            if (flushQueuedEvents)
            {
                Flush();
            }
        }

        /// <summary>Gets whether an event type has one or more live subscribers.</summary>
        public bool HasSubscribers<TEvent>()
            where TEvent : IEvent
        {
            return SubscriberCount<TEvent>() > 0;
        }

        /// <summary>Gets the number of live subscribers for an event type.</summary>
        public int SubscriberCount<TEvent>()
            where TEvent : IEvent
        {
            List<ISubscription> subscriptions;
            if (!_subscriptions.TryGetValue(typeof(TEvent), out subscriptions))
            {
                return 0;
            }

            RemoveDeadSubscriptions(subscriptions);
            RemoveEmptySubscriptionList(typeof(TEvent), subscriptions);
            return subscriptions.Count;
        }

        /// <summary>Removes all subscribers and pending events.</summary>
        public void Clear()
        {
            _subscriptions.Clear();
            _queuedEvents.Clear();
            _delayedEvents.Clear();
        }

        /// <summary>Removes all subscribers, queued events, and delayed events for an event type.</summary>
        public void Clear<TEvent>()
            where TEvent : IEvent
        {
            Type eventType = typeof(TEvent);
            _subscriptions.Remove(eventType);
            RemoveQueuedEvents(eventData => eventData.GetType() == eventType);
            _delayedEvents.RemoveAll(delayedEvent => delayedEvent.EventData.GetType() == eventType);
        }

        /// <summary>Gets immutable statistics for an event type.</summary>
        public EventStatistics GetStatistics<TEvent>()
            where TEvent : IEvent
        {
            return GetStatistics(typeof(TEvent)).ToSnapshot();
        }

        private IDisposable AddSubscription<TEvent>(Action<TEvent> handler, int priority, bool once, bool returnDisposable)
            where TEvent : IEvent
        {
            if (handler == null)
            {
                throw new ArgumentNullException(nameof(handler));
            }

            StrongEventSubscription<TEvent> subscription = new StrongEventSubscription<TEvent>(handler, priority, _nextSequence++, once);
            AddSubscription(subscription);
            return returnDisposable ? new SubscriptionToken(this, typeof(TEvent), subscription.Id) : null;
        }

        private IDisposable AddSubscription(ISubscription subscription)
        {
            Type eventType = subscription.EventType;
            List<ISubscription> subscriptions;
            if (!_subscriptions.TryGetValue(eventType, out subscriptions))
            {
                subscriptions = new List<ISubscription>();
                _subscriptions.Add(eventType, subscriptions);
            }

            ISubscription existingSubscription = subscriptions.Find(existing => existing.Matches(subscription));
            if (existingSubscription == null)
            {
                subscriptions.Add(subscription);
                subscriptions.Sort(SubscriptionComparer.Instance);
                existingSubscription = subscription;
            }

            return new SubscriptionToken(this, eventType, existingSubscription.Id);
        }

        private EventDispatchResult Dispatch(IEvent eventData, EventExceptionPolicy exceptionPolicy)
        {
            Type eventType = eventData.GetType();
            List<ISubscription> subscriptions;
            if (!_subscriptions.TryGetValue(eventType, out subscriptions))
            {
                return new EventDispatchResult(eventType, 0, 0, Array.Empty<Exception>(), TimeSpan.Zero);
            }

            RemoveDeadSubscriptions(subscriptions);
            ISubscription[] snapshot = subscriptions.ToArray();
            List<Exception> exceptions = new List<Exception>();
            Stopwatch stopwatch = Stopwatch.StartNew();
            int invokedCount = 0;

            foreach (ISubscription subscription in snapshot)
            {
                if (!subscription.IsAlive)
                {
                    continue;
                }

                try
                {
                    invokedCount++;
                    subscription.Invoke(eventData);
                }
                catch (Exception exception)
                {
                    exceptions.Add(exception);
                    Log("Event subscriber failed.", eventType, exception);
                    if (exceptionPolicy == EventExceptionPolicy.Propagate)
                    {
                        stopwatch.Stop();
                        MutableStatistics propagatedStatistics = GetStatistics(eventType);
                        propagatedStatistics.DeliveredCount += invokedCount;
                        propagatedStatistics.FailureCount += exceptions.Count;
                        propagatedStatistics.TotalDispatchDuration += stopwatch.Elapsed;
                        throw;
                    }
                }
                finally
                {
                    if (subscription.IsOneShot)
                    {
                        RemoveSubscription(eventType, subscription.Id);
                    }
                }
            }

            stopwatch.Stop();
            MutableStatistics statistics = GetStatistics(eventType);
            statistics.DeliveredCount += invokedCount;
            statistics.FailureCount += exceptions.Count;
            statistics.TotalDispatchDuration += stopwatch.Elapsed;
            EventDispatchResult result = new EventDispatchResult(eventType, snapshot.Length, invokedCount, exceptions.AsReadOnly(), stopwatch.Elapsed);

            if (exceptions.Count > 0 && exceptionPolicy == EventExceptionPolicy.Continue)
            {
                throw new AggregateException("One or more event subscribers failed.", exceptions);
            }

            return result;
        }

        private void Queue(IEvent eventData, bool delayed)
        {
            _queuedEvents.Enqueue(eventData);
            GetStatistics(eventData.GetType()).QueuedCount++;
            Log(delayed ? "Delayed event queued." : "Event queued.", eventData.GetType(), null);
        }

        private void RemoveSubscription(Type eventType, Guid subscriptionId)
        {
            List<ISubscription> subscriptions;
            if (!_subscriptions.TryGetValue(eventType, out subscriptions))
            {
                return;
            }

            subscriptions.RemoveAll(subscription => subscription.Id == subscriptionId);
            RemoveEmptySubscriptionList(eventType, subscriptions);
        }

        private void RemoveDeadSubscriptions(List<ISubscription> subscriptions)
        {
            subscriptions.RemoveAll(subscription => !subscription.IsAlive);
        }

        private void RemoveEmptySubscriptionList(Type eventType, List<ISubscription> subscriptions)
        {
            if (subscriptions.Count == 0)
            {
                _subscriptions.Remove(eventType);
            }
        }

        private void RemoveQueuedEvents(Predicate<IEvent> predicate)
        {
            if (_queuedEvents.Count == 0)
            {
                return;
            }

            Queue<IEvent> retainedEvents = new Queue<IEvent>();
            while (_queuedEvents.Count > 0)
            {
                IEvent eventData = _queuedEvents.Dequeue();
                if (!predicate(eventData))
                {
                    retainedEvents.Enqueue(eventData);
                }
            }

            while (retainedEvents.Count > 0)
            {
                _queuedEvents.Enqueue(retainedEvents.Dequeue());
            }
        }

        private MutableStatistics GetStatistics(Type eventType)
        {
            MutableStatistics statistics;
            if (!_statistics.TryGetValue(eventType, out statistics))
            {
                statistics = new MutableStatistics(eventType);
                _statistics.Add(eventType, statistics);
            }

            return statistics;
        }

        private static void ValidateEvent(IEvent eventData)
        {
            if (ReferenceEquals(eventData, null))
            {
                throw new ArgumentNullException(nameof(eventData));
            }
        }

        private void Log(string message, Type eventType, Exception exception)
        {
            Action<EventLogEntry> logger = DebugLogger;
            if (logger == null)
            {
                return;
            }

            try
            {
                logger(new EventLogEntry(message, eventType, exception));
            }
            catch
            {
            }
        }

        private interface ISubscription
        {
            Guid Id { get; }
            Type EventType { get; }
            int Priority { get; }
            long Sequence { get; }
            bool IsAlive { get; }
            bool IsOneShot { get; }
            bool Matches(Delegate handler);
            bool Matches(ISubscription subscription);
            void Invoke(IEvent eventData);
        }

        private sealed class StrongEventSubscription<TEvent> : ISubscription
            where TEvent : IEvent
        {
            private readonly Action<TEvent> _handler;

            public StrongEventSubscription(Action<TEvent> handler, int priority, long sequence, bool isOneShot)
            {
                _handler = handler;
                Priority = priority;
                Sequence = sequence;
                IsOneShot = isOneShot;
                Id = Guid.NewGuid();
            }

            public Guid Id { get; }
            public Type EventType => typeof(TEvent);
            public int Priority { get; }
            public long Sequence { get; }
            public bool IsAlive => true;
            public bool IsOneShot { get; }

            public bool Matches(Delegate handler)
            {
                return _handler.Equals(handler);
            }

            public bool Matches(ISubscription subscription)
            {
                StrongEventSubscription<TEvent> other = subscription as StrongEventSubscription<TEvent>;
                return other != null && _handler.Equals(other._handler);
            }

            public void Invoke(IEvent eventData)
            {
                _handler((TEvent)eventData);
            }
        }

        private sealed class WeakEventSubscription<TEvent> : ISubscription
            where TEvent : IEvent
        {
            private readonly WeakReference _target;
            private readonly MethodInfo _method;
            private readonly Action<TEvent> _staticHandler;

            public WeakEventSubscription(Action<TEvent> handler, int priority, long sequence)
            {
                _method = handler.Method;
                _staticHandler = handler.Target == null ? handler : null;
                _target = handler.Target == null ? null : new WeakReference(handler.Target);
                Priority = priority;
                Sequence = sequence;
                Id = Guid.NewGuid();
            }

            public Guid Id { get; }
            public Type EventType => typeof(TEvent);
            public int Priority { get; }
            public long Sequence { get; }
            public bool IsAlive => _staticHandler != null || _target.IsAlive;
            public bool IsOneShot => false;

            public bool Matches(Delegate handler)
            {
                return _staticHandler != null && _staticHandler.Equals(handler);
            }

            public bool Matches(ISubscription subscription)
            {
                return false;
            }

            public void Invoke(IEvent eventData)
            {
                if (_staticHandler != null)
                {
                    _staticHandler((TEvent)eventData);
                    return;
                }

                object target = _target.Target;
                if (target != null)
                {
                    _method.Invoke(target, new object[] { eventData });
                }
            }
        }

        private sealed class SubscriptionToken : IDisposable
        {
            private EventBus _eventBus;
            private readonly Type _eventType;
            private readonly Guid _subscriptionId;

            public SubscriptionToken(EventBus eventBus, Type eventType, Guid subscriptionId)
            {
                _eventBus = eventBus;
                _eventType = eventType;
                _subscriptionId = subscriptionId;
            }

            public void Dispose()
            {
                if (_eventBus == null)
                {
                    return;
                }

                _eventBus.RemoveSubscription(_eventType, _subscriptionId);
                _eventBus = null;
            }
        }

        private sealed class SubscriptionComparer : IComparer<ISubscription>
        {
            public static readonly SubscriptionComparer Instance = new SubscriptionComparer();

            public int Compare(ISubscription left, ISubscription right)
            {
                int priorityComparison = right.Priority.CompareTo(left.Priority);
                return priorityComparison != 0 ? priorityComparison : left.Sequence.CompareTo(right.Sequence);
            }
        }

        private sealed class MutableStatistics
        {
            public MutableStatistics(Type eventType)
            {
                EventType = eventType;
            }

            public Type EventType { get; }
            public long PublishedCount { get; set; }
            public long QueuedCount { get; set; }
            public long DelayedCount { get; set; }
            public long DeliveredCount { get; set; }
            public long FailureCount { get; set; }
            public TimeSpan TotalDispatchDuration { get; set; }

            public EventStatistics ToSnapshot()
            {
                return new EventStatistics(EventType, PublishedCount, QueuedCount, DelayedCount, DeliveredCount, FailureCount, TotalDispatchDuration);
            }
        }

        private sealed class DelayedEvent
        {
            public DelayedEvent(IEvent eventData, double dueSeconds, long sequence)
            {
                EventData = eventData;
                DueSeconds = dueSeconds;
                Sequence = sequence;
            }

            public IEvent EventData { get; }
            public double DueSeconds { get; }
            public long Sequence { get; }
        }

        private sealed class DelayedEventComparer : IComparer<DelayedEvent>
        {
            public static readonly DelayedEventComparer Instance = new DelayedEventComparer();

            public int Compare(DelayedEvent left, DelayedEvent right)
            {
                int dueComparison = left.DueSeconds.CompareTo(right.DueSeconds);
                return dueComparison != 0 ? dueComparison : left.Sequence.CompareTo(right.Sequence);
            }
        }
    }
}
