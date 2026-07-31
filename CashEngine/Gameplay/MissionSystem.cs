using System;
using System.Collections.Generic;
using CashEngine.Core;
using WalletNamespace = CashEngine.Wallet;

namespace CashEngine.Gameplay
{
    /// <summary>
    /// Context data available to mission evaluation and reward application.
    /// </summary>
    public sealed class MissionContext
    {
        public MissionContext(ProgressionState progression, WalletNamespace.Wallet wallet, ProductionManager? productionManager = null)
        {
            Progression = progression ?? throw new ArgumentNullException(nameof(progression));
            Wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
            ProductionManager = productionManager;
        }

        public ProgressionState Progression { get; }
        public WalletNamespace.Wallet Wallet { get; }
        public ProductionManager? ProductionManager { get; }
    }

    /// <summary>
    /// Describes how a mission measures progress against a target.
    /// </summary>
    public interface IMissionObjective
    {
        decimal GetProgress(MissionContext context);
        bool IsCompleted(MissionContext context);
        decimal Target { get; }
    }

    /// <summary>
    /// A mission objective that tracks cumulative wallet income.
    /// </summary>
    public sealed class CurrencyEarnedObjective : IMissionObjective
    {
        public CurrencyEarnedObjective(decimal target)
        {
            if (target <= 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(target), "A mission target must be positive.");
            }

            Target = target;
        }

        public decimal Target { get; }

        public decimal GetProgress(MissionContext context)
        {
            return context.Wallet.LifetimeIncome();
        }

        public bool IsCompleted(MissionContext context)
        {
            return GetProgress(context) >= Target;
        }
    }

    /// <summary>
    /// A mission objective that tracks progression level growth for a named key.
    /// </summary>
    public sealed class ProgressionObjective : IMissionObjective
    {
        public ProgressionObjective(string key, decimal target)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("A progression key is required.", nameof(key));
            }

            if (target <= 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(target), "A mission target must be positive.");
            }

            Key = key;
            Target = target;
        }

        public string Key { get; }
        public decimal Target { get; }

        public decimal GetProgress(MissionContext context)
        {
            return context.Progression.GetLevel(Key);
        }

        public bool IsCompleted(MissionContext context)
        {
            return GetProgress(context) >= Target;
        }
    }

    /// <summary>
    /// A reward applied when a mission is completed.
    /// </summary>
    public interface IMissionReward
    {
        void Apply(MissionContext context, MissionDefinition definition);
    }

    /// <summary>
    /// Rewards a mission by adding currency to the wallet.
    /// </summary>
    public sealed class CurrencyReward : IMissionReward
    {
        public CurrencyReward(WalletNamespace.Currency currency, decimal amount, string reason = "MissionReward")
        {
            Currency = currency ?? throw new ArgumentNullException(nameof(currency));
            Amount = amount;
            Reason = reason ?? string.Empty;
        }

        public WalletNamespace.Currency Currency { get; }
        public decimal Amount { get; }
        public string Reason { get; }

        public void Apply(MissionContext context, MissionDefinition definition)
        {
            context.Wallet.Add(Amount, Reason, definition.Id);
        }
    }

    /// <summary>
    /// Rewards a mission by increasing progression for a named key.
    /// </summary>
    public sealed class ProgressionReward : IMissionReward
    {
        public ProgressionReward(string key, decimal amount)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("A progression key is required.", nameof(key));
            }

            if (amount <= 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), "Reward amounts must be positive.");
            }

            Key = key;
            Amount = amount;
        }

        public string Key { get; }
        public decimal Amount { get; }

        public void Apply(MissionContext context, MissionDefinition definition)
        {
            context.Progression.SetLevel(Key, context.Progression.GetLevel(Key) + Amount);
        }
    }

    /// <summary>
    /// Describes one reusable mission that can be registered and evaluated by a mission manager.
    /// </summary>
    public sealed class MissionDefinition
    {
        public MissionDefinition(string id, string displayName, string description, IMissionObjective objective, params IMissionReward[] rewards)
            : this(id, displayName, description, objective, null, rewards)
        {
        }

        public MissionDefinition(string id, string displayName, string description, IMissionObjective objective, IUnlockRequirement? unlockRequirement, params IMissionReward[] rewards)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("A mission id is required.", nameof(id));
            }

            if (objective == null)
            {
                throw new ArgumentNullException(nameof(objective));
            }

            Id = id;
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
            Objective = objective;
            UnlockRequirement = unlockRequirement;
            Rewards = rewards ?? Array.Empty<IMissionReward>();
        }

        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public IMissionObjective Objective { get; }
        public IUnlockRequirement? UnlockRequirement { get; }
        public IReadOnlyList<IMissionReward> Rewards { get; }
    }

    /// <summary>
    /// Tracks runtime progress for a single mission.
    /// </summary>
    public sealed class MissionProgress
    {
        public MissionProgress(string missionId)
        {
            if (string.IsNullOrWhiteSpace(missionId))
            {
                throw new ArgumentException("A mission id is required.", nameof(missionId));
            }

            MissionId = missionId;
        }

        public string MissionId { get; }
        public decimal CurrentProgress { get; private set; }
        public bool IsCompleted { get; private set; }
        public bool IsClaimed { get; private set; }

        public void UpdateProgress(decimal progress)
        {
            if (progress < 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(progress), "Mission progress cannot be negative.");
            }

            if (IsCompleted)
            {
                return;
            }

            CurrentProgress = progress;
        }

        public void Complete()
        {
            IsCompleted = true;
        }

        public void Claim()
        {
            if (IsCompleted)
            {
                IsClaimed = true;
            }
        }

        public void RestoreFromSnapshot(MissionProgressSnapshot snapshot)
        {
            if (snapshot == null)
            {
                throw new ArgumentNullException(nameof(snapshot));
            }

            CurrentProgress = snapshot.CurrentProgress;
            IsCompleted = snapshot.IsCompleted;
            IsClaimed = snapshot.IsClaimed;
        }
    }

    /// <summary>
    /// A serializable snapshot of mission progress for save integration.
    /// </summary>
    public sealed class MissionState
    {
        public Dictionary<string, MissionProgressSnapshot> ProgressById { get; set; } = new Dictionary<string, MissionProgressSnapshot>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Serializable progress data for a mission.
    /// </summary>
    public sealed class MissionProgressSnapshot
    {
        public decimal CurrentProgress { get; set; }
        public bool IsCompleted { get; set; }
        public bool IsClaimed { get; set; }
    }

    /// <summary>
    /// Manages mission definitions, runtime progress, rewards and save state.
    /// </summary>
    public sealed class MissionManager : IService
    {
        private readonly Dictionary<string, MissionDefinition> _definitions = new Dictionary<string, MissionDefinition>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, MissionProgress> _progress = new Dictionary<string, MissionProgress>(StringComparer.OrdinalIgnoreCase);

        public MissionManager() : this(null)
        {
        }

        public MissionManager(MissionState? state)
        {
            Restore(state);
        }

        public MissionState State { get; } = new MissionState();

        public void Register(MissionDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            _definitions[definition.Id] = definition;
            if (!_progress.ContainsKey(definition.Id))
            {
                _progress[definition.Id] = new MissionProgress(definition.Id);
            }
        }

        public void Restore(MissionState? state)
        {
            _progress.Clear();
            State.ProgressById.Clear();

            if (state == null)
            {
                return;
            }

            foreach (KeyValuePair<string, MissionProgressSnapshot> entry in state.ProgressById)
            {
                MissionProgress progress = new MissionProgress(entry.Key);
                progress.RestoreFromSnapshot(entry.Value);

                _progress[entry.Key] = progress;
                State.ProgressById[entry.Key] = entry.Value;
            }
        }

        public MissionProgress? GetProgress(string missionId)
        {
            if (string.IsNullOrWhiteSpace(missionId))
            {
                throw new ArgumentException("A mission id is required.", nameof(missionId));
            }

            return _progress.TryGetValue(missionId, out MissionProgress value) ? value : null;
        }

        public bool IsAvailable(MissionDefinition definition, ProgressionState progression)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            if (progression == null)
            {
                throw new ArgumentNullException(nameof(progression));
            }

            if (definition.UnlockRequirement == null)
            {
                return true;
            }

            return definition.UnlockRequirement.IsSatisfied(progression);
        }

        public void Update(MissionContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            foreach (MissionDefinition definition in _definitions.Values)
            {
                if (!IsAvailable(definition, context.Progression))
                {
                    continue;
                }

                MissionProgress progress = GetOrCreate(definition.Id);
                if (progress.IsCompleted)
                {
                    continue;
                }

                decimal observedProgress = definition.Objective.GetProgress(context);
                progress.UpdateProgress(observedProgress);

                if (definition.Objective.IsCompleted(context))
                {
                    progress.Complete();
                    foreach (IMissionReward reward in definition.Rewards)
                    {
                        reward.Apply(context, definition);
                    }

                    progress.Claim();
                }
            }

            SyncState();
        }

        private MissionProgress GetOrCreate(string missionId)
        {
            if (_progress.TryGetValue(missionId, out MissionProgress progress))
            {
                return progress;
            }

            MissionProgress created = new MissionProgress(missionId);
            _progress[missionId] = created;
            return created;
        }

        private void SyncState()
        {
            State.ProgressById.Clear();
            foreach (KeyValuePair<string, MissionProgress> entry in _progress)
            {
                State.ProgressById[entry.Key] = new MissionProgressSnapshot
                {
                    CurrentProgress = entry.Value.CurrentProgress,
                    IsCompleted = entry.Value.IsCompleted,
                    IsClaimed = entry.Value.IsClaimed
                };
            }
        }
    }
}
