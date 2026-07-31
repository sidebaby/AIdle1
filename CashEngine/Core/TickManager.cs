using System;
using System.Collections.Generic;
using System.Diagnostics;

namespace CashEngine.Core
{
    public enum TickPhase
    {
        Early,
        Variable,
        Late,
        Fixed
    }

    /// <summary>Provides immutable context for one tick callback.</summary>
    public sealed class TickContext
    {
        internal TickContext(TickPhase phase, float deltaTime, float unscaledDeltaTime, long tickCount, double totalTime)
        {
            Phase = phase;
            DeltaTime = deltaTime;
            UnscaledDeltaTime = unscaledDeltaTime;
            TickCount = tickCount;
            TotalTime = totalTime;
        }

        public TickPhase Phase { get; }
        public float DeltaTime { get; }
        public float UnscaledDeltaTime { get; }
        public long TickCount { get; }
        public double TotalTime { get; }
    }

    /// <summary>Contains immutable profiling data for one tick phase.</summary>
    public sealed class TickPhaseStatistics
    {
        internal TickPhaseStatistics(TickPhase phase, long tickCount, long handlerInvocationCount, TimeSpan totalDuration)
        {
            Phase = phase;
            TickCount = tickCount;
            HandlerInvocationCount = handlerInvocationCount;
            TotalDuration = totalDuration;
        }

        public TickPhase Phase { get; }
        public long TickCount { get; }
        public long HandlerInvocationCount { get; }
        public TimeSpan TotalDuration { get; }
        public TimeSpan AverageDuration => TickCount == 0 ? TimeSpan.Zero : TimeSpan.FromTicks(TotalDuration.Ticks / TickCount);
    }

    /// <summary>Delivers prioritized, phase-aware ticks and exposes timing metrics for the host game loop.</summary>
    public sealed class TickManager : IService
    {
        private readonly Dictionary<TickPhase, List<TickSubscription>> _subscriptions = new Dictionary<TickPhase, List<TickSubscription>>();
        private readonly HashSet<string> _pausedGroups = new HashSet<string>(StringComparer.Ordinal);
        private readonly Dictionary<TickPhase, MutablePhaseStatistics> _statistics = new Dictionary<TickPhase, MutablePhaseStatistics>();
        private long _nextSequence;
        private bool _isPaused;
        private float _timeScale = 1f;
        private float _maxDeltaTime = 0.25f;

        public bool IsPaused => _isPaused;

        public float TimeScale
        {
            get => _timeScale;
            set
            {
                if (float.IsNaN(value) || float.IsInfinity(value) || value < 0f)
                    throw new ArgumentOutOfRangeException(nameof(value), "Time scale must be finite and non-negative.");
                _timeScale = value;
            }
        }

        public float MaxDeltaTime
        {
            get => _maxDeltaTime;
            set
            {
                if (float.IsNaN(value) || float.IsInfinity(value) || value <= 0f)
                    throw new ArgumentOutOfRangeException(nameof(value), "Maximum delta time must be finite and positive.");
                _maxDeltaTime = value;
            }
        }

        public float ElapsedTime { get; private set; }
        public double TotalTime { get; private set; }
        public double UnscaledTotalTime { get; private set; }
        public long TickCount { get; private set; }
        public float AverageDeltaTime => TickCount == 0 ? 0f : (float)(UnscaledTotalTime / TickCount);
        public float FramesPerSecond => UnscaledTotalTime <= 0d ? 0f : (float)(TickCount / UnscaledTotalTime);

        public int HandlerCount
        {
            get
            {
                int count = 0;
                foreach (List<TickSubscription> subscriptions in _subscriptions.Values)
                    count += subscriptions.Count;
                return count;
            }
        }

        /// <summary>Subscribes a variable-phase handler using the delta-only callback shape.</summary>
        public IDisposable Subscribe(Action<float> handler, int priority = 0, string group = null)
        {
            if (handler == null)
                throw new ArgumentNullException(nameof(handler));

            return AddSubscription(TickPhase.Variable, context => handler(context.DeltaTime), handler, priority, group);
        }

        public void Unsubscribe(Action<float> handler)
        {
            if (handler == null)
                throw new ArgumentNullException(nameof(handler));

            List<TickSubscription> subscriptions;
            if (_subscriptions.TryGetValue(TickPhase.Variable, out subscriptions))
                subscriptions.RemoveAll(subscription => subscription.LegacyHandler != null && subscription.LegacyHandler.Equals(handler));
        }

        /// <summary>Subscribes a phase-aware handler. Higher priorities run first.</summary>
        public IDisposable Subscribe(TickPhase phase, Action<TickContext> handler, int priority = 0, string group = null)
        {
            if (handler == null)
                throw new ArgumentNullException(nameof(handler));
            return AddSubscription(phase, handler, null, priority, group);
        }

        /// <summary>Runs early, variable, and late phases for one variable-rate frame.</summary>
        public void Tick(float deltaTime)
        {
            float unscaledDeltaTime = NormalizeDeltaTime(deltaTime);
            if (_isPaused)
                return;

            float scaledDeltaTime = unscaledDeltaTime * TimeScale;
            ElapsedTime = scaledDeltaTime;
            TickCount++;
            TotalTime += scaledDeltaTime;
            UnscaledTotalTime += unscaledDeltaTime;
            ExecutePhase(TickPhase.Early, scaledDeltaTime, unscaledDeltaTime);
            ExecutePhase(TickPhase.Variable, scaledDeltaTime, unscaledDeltaTime);
            ExecutePhase(TickPhase.Late, scaledDeltaTime, unscaledDeltaTime);
        }

        /// <summary>Runs one fixed-rate tick.</summary>
        public void FixedTick(float deltaTime)
        {
            float unscaledDeltaTime = NormalizeDeltaTime(deltaTime);
            if (!_isPaused)
                ExecutePhase(TickPhase.Fixed, unscaledDeltaTime * TimeScale, unscaledDeltaTime);
        }

        public void Pause() => _isPaused = true;
        public void Resume() => _isPaused = false;

        public void PauseGroup(string group)
        {
            ValidateGroup(group);
            _pausedGroups.Add(group);
        }

        public void ResumeGroup(string group)
        {
            ValidateGroup(group);
            _pausedGroups.Remove(group);
        }

        public bool IsGroupPaused(string group)
        {
            ValidateGroup(group);
            return _pausedGroups.Contains(group);
        }

        public TickPhaseStatistics GetStatistics(TickPhase phase) => GetMutableStatistics(phase).ToSnapshot();

        private IDisposable AddSubscription(TickPhase phase, Action<TickContext> handler, Action<float> legacyHandler, int priority, string group)
        {
            if (group != null && string.IsNullOrWhiteSpace(group))
                throw new ArgumentException("A group cannot be blank.", nameof(group));

            List<TickSubscription> subscriptions;
            if (!_subscriptions.TryGetValue(phase, out subscriptions))
            {
                subscriptions = new List<TickSubscription>();
                _subscriptions.Add(phase, subscriptions);
            }

            TickSubscription existing = subscriptions.Find(subscription =>
                legacyHandler != null
                    ? subscription.LegacyHandler != null && subscription.LegacyHandler.Equals(legacyHandler)
                    : subscription.Handler.Equals(handler));
            if (existing == null)
            {
                existing = new TickSubscription(handler, legacyHandler, priority, group, _nextSequence++);
                subscriptions.Add(existing);
                subscriptions.Sort(TickSubscriptionComparer.Instance);
            }

            return new SubscriptionToken(this, phase, existing.Id);
        }

        private void ExecutePhase(TickPhase phase, float scaledDeltaTime, float unscaledDeltaTime)
        {
            MutablePhaseStatistics statistics = GetMutableStatistics(phase);
            statistics.TickCount++;
            statistics.TotalTime += scaledDeltaTime;

            List<TickSubscription> subscriptions;
            if (!_subscriptions.TryGetValue(phase, out subscriptions))
                return;

            TickSubscription[] snapshot = subscriptions.ToArray();
            Stopwatch stopwatch = Stopwatch.StartNew();
            TickContext context = new TickContext(phase, scaledDeltaTime, unscaledDeltaTime, statistics.TickCount, statistics.TotalTime);
            foreach (TickSubscription subscription in snapshot)
            {
                if (subscription.Group == null || !_pausedGroups.Contains(subscription.Group))
                {
                    subscription.Handler(context);
                    statistics.HandlerInvocationCount++;
                }
            }
            stopwatch.Stop();
            statistics.TotalDuration += stopwatch.Elapsed;
        }

        private float NormalizeDeltaTime(float deltaTime)
        {
            if (float.IsNaN(deltaTime) || float.IsInfinity(deltaTime) || deltaTime < 0f)
                throw new ArgumentOutOfRangeException(nameof(deltaTime), "Delta time must be finite and non-negative.");
            return Math.Min(deltaTime, MaxDeltaTime);
        }

        private static void ValidateGroup(string group)
        {
            if (string.IsNullOrWhiteSpace(group))
                throw new ArgumentException("A group is required.", nameof(group));
        }

        private void RemoveSubscription(TickPhase phase, Guid subscriptionId)
        {
            List<TickSubscription> subscriptions;
            if (_subscriptions.TryGetValue(phase, out subscriptions))
                subscriptions.RemoveAll(subscription => subscription.Id == subscriptionId);
        }

        private MutablePhaseStatistics GetMutableStatistics(TickPhase phase)
        {
            MutablePhaseStatistics statistics;
            if (!_statistics.TryGetValue(phase, out statistics))
            {
                statistics = new MutablePhaseStatistics(phase);
                _statistics.Add(phase, statistics);
            }
            return statistics;
        }

        private sealed class TickSubscription
        {
            public TickSubscription(Action<TickContext> handler, Action<float> legacyHandler, int priority, string group, long sequence)
            {
                Handler = handler;
                LegacyHandler = legacyHandler;
                Priority = priority;
                Group = group;
                Sequence = sequence;
                Id = Guid.NewGuid();
            }

            public Guid Id { get; }
            public Action<TickContext> Handler { get; }
            public Action<float> LegacyHandler { get; }
            public int Priority { get; }
            public string Group { get; }
            public long Sequence { get; }
        }

        private sealed class SubscriptionToken : IDisposable
        {
            private TickManager _tickManager;
            private readonly TickPhase _phase;
            private readonly Guid _subscriptionId;

            public SubscriptionToken(TickManager tickManager, TickPhase phase, Guid subscriptionId)
            {
                _tickManager = tickManager;
                _phase = phase;
                _subscriptionId = subscriptionId;
            }

            public void Dispose()
            {
                if (_tickManager != null)
                {
                    _tickManager.RemoveSubscription(_phase, _subscriptionId);
                    _tickManager = null;
                }
            }
        }

        private sealed class TickSubscriptionComparer : IComparer<TickSubscription>
        {
            public static readonly TickSubscriptionComparer Instance = new TickSubscriptionComparer();
            public int Compare(TickSubscription left, TickSubscription right)
            {
                int priorityComparison = right.Priority.CompareTo(left.Priority);
                return priorityComparison != 0 ? priorityComparison : left.Sequence.CompareTo(right.Sequence);
            }
        }

        private sealed class MutablePhaseStatistics
        {
            public MutablePhaseStatistics(TickPhase phase) { Phase = phase; }
            public TickPhase Phase { get; }
            public long TickCount { get; set; }
            public long HandlerInvocationCount { get; set; }
            public double TotalTime { get; set; }
            public TimeSpan TotalDuration { get; set; }
            public TickPhaseStatistics ToSnapshot() => new TickPhaseStatistics(Phase, TickCount, HandlerInvocationCount, TotalDuration);
        }
    }
}
