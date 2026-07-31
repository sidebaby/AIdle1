using System;
using System.Collections.Generic;
using CashEngine.Core;
using WalletNamespace = CashEngine.Wallet;

namespace CashEngine.Gameplay
{
    /// <summary>
    /// Context available to achievement evaluation and reward application.
    /// </summary>
    public sealed class AchievementContext
    {
        public AchievementContext(ProgressionState progression, WalletNamespace.Wallet wallet)
        {
            Progression = progression ?? throw new ArgumentNullException(nameof(progression));
            Wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
        }

        public ProgressionState Progression { get; }
        public WalletNamespace.Wallet Wallet { get; }
    }

    /// <summary>
    /// Describes how an achievement is evaluated.
    /// </summary>
    public interface IAchievementObjective
    {
        decimal GetProgress(AchievementContext context);
        bool IsCompleted(AchievementContext context);
        decimal Target { get; }
    }

    /// <summary>
    /// Achievement objective based on accumulated wallet income.
    /// </summary>
    public sealed class WalletIncomeAchievementObjective : IAchievementObjective
    {
        public WalletIncomeAchievementObjective(decimal target)
        {
            if (target <= 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(target), "An achievement target must be positive.");
            }

            Target = target;
        }

        public decimal Target { get; }

        public decimal GetProgress(AchievementContext context)
        {
            return context.Wallet.LifetimeIncome();
        }

        public bool IsCompleted(AchievementContext context)
        {
            return GetProgress(context) >= Target;
        }
    }

    /// <summary>
    /// Achievement objective based on progression levels.
    /// </summary>
    public sealed class ProgressionAchievementObjective : IAchievementObjective
    {
        public ProgressionAchievementObjective(string key, decimal target)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("A progression key is required.", nameof(key));
            }

            if (target <= 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(target), "An achievement target must be positive.");
            }

            Key = key;
            Target = target;
        }

        public string Key { get; }
        public decimal Target { get; }

        public decimal GetProgress(AchievementContext context)
        {
            return context.Progression.GetLevel(Key);
        }

        public bool IsCompleted(AchievementContext context)
        {
            return GetProgress(context) >= Target;
        }
    }

    /// <summary>
    /// Describes a reward granted when an achievement is unlocked.
    /// </summary>
    public interface IAchievementReward
    {
        void Apply(AchievementContext context, AchievementDefinition definition);
    }

    /// <summary>
    /// Gives a wallet reward for unlocking an achievement.
    /// </summary>
    public sealed class AchievementCurrencyReward : IAchievementReward
    {
        public AchievementCurrencyReward(WalletNamespace.Currency currency, decimal amount, string reason = "AchievementReward")
        {
            Currency = currency ?? throw new ArgumentNullException(nameof(currency));
            Amount = amount;
            Reason = reason ?? string.Empty;
        }

        public WalletNamespace.Currency Currency { get; }
        public decimal Amount { get; }
        public string Reason { get; }

        public void Apply(AchievementContext context, AchievementDefinition definition)
        {
            context.Wallet.Add(Amount, Reason, definition.Id);
        }
    }

    /// <summary>
    /// Gives progression reward for unlocking an achievement.
    /// </summary>
    public sealed class AchievementProgressionReward : IAchievementReward
    {
        public AchievementProgressionReward(string key, decimal amount)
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

        public void Apply(AchievementContext context, AchievementDefinition definition)
        {
            context.Progression.SetLevel(Key, context.Progression.GetLevel(Key) + Amount);
        }
    }

    /// <summary>
    /// Describes a reusable achievement definition.
    /// </summary>
    public sealed class AchievementDefinition
    {
        public AchievementDefinition(string id, string displayName, string description, IAchievementObjective objective, params IAchievementReward[] rewards)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("An achievement id is required.", nameof(id));
            }

            if (objective == null)
            {
                throw new ArgumentNullException(nameof(objective));
            }

            Id = id;
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
            Objective = objective;
            Rewards = rewards ?? Array.Empty<IAchievementReward>();
        }

        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public IAchievementObjective Objective { get; }
        public IReadOnlyList<IAchievementReward> Rewards { get; }
    }

    /// <summary>
    /// Runtime progress for one achievement.
    /// </summary>
    public sealed class AchievementProgress
    {
        public AchievementProgress(string achievementId)
        {
            if (string.IsNullOrWhiteSpace(achievementId))
            {
                throw new ArgumentException("An achievement id is required.", nameof(achievementId));
            }

            AchievementId = achievementId;
        }

        public string AchievementId { get; }
        public decimal CurrentProgress { get; private set; }
        public bool IsUnlocked { get; private set; }
        public bool IsClaimed { get; private set; }

        public void UpdateProgress(decimal progress)
        {
            if (progress < 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(progress), "Achievement progress cannot be negative.");
            }

            if (IsUnlocked)
            {
                return;
            }

            CurrentProgress = progress;
        }

        public void Unlock()
        {
            IsUnlocked = true;
        }

        public void Claim()
        {
            if (IsUnlocked)
            {
                IsClaimed = true;
            }
        }
    }

    /// <summary>
    /// Serializable snapshot for achievement runtime state.
    /// </summary>
    public sealed class AchievementState
    {
        public Dictionary<string, AchievementProgressSnapshot> ProgressById { get; set; } = new Dictionary<string, AchievementProgressSnapshot>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Serializable progress data for a single achievement.
    /// </summary>
    public sealed class AchievementProgressSnapshot
    {
        public decimal CurrentProgress { get; set; }
        public bool IsUnlocked { get; set; }
        public bool IsClaimed { get; set; }
    }

    /// <summary>
    /// Evaluates achievements and applies rewards when milestones are reached.
    /// </summary>
    public sealed class AchievementManager : IService
    {
        private readonly Dictionary<string, AchievementDefinition> _definitions = new Dictionary<string, AchievementDefinition>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<string, AchievementProgress> _progress = new Dictionary<string, AchievementProgress>(StringComparer.OrdinalIgnoreCase);

        public AchievementManager() : this(null)
        {
        }

        public AchievementManager(AchievementState? state)
        {
            Restore(state);
        }

        public AchievementState State { get; } = new AchievementState();

        public void Register(AchievementDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            _definitions[definition.Id] = definition;
            if (!_progress.ContainsKey(definition.Id))
            {
                _progress[definition.Id] = new AchievementProgress(definition.Id);
            }
        }

        public void Restore(AchievementState? state)
        {
            _progress.Clear();
            State.ProgressById.Clear();

            if (state == null)
            {
                return;
            }

            foreach (KeyValuePair<string, AchievementProgressSnapshot> entry in state.ProgressById)
            {
                AchievementProgress progress = new AchievementProgress(entry.Key);
                progress.UpdateProgress(entry.Value.CurrentProgress);
                if (entry.Value.IsUnlocked)
                {
                    progress.Unlock();
                }

                if (entry.Value.IsClaimed)
                {
                    progress.Claim();
                }

                _progress[entry.Key] = progress;
                State.ProgressById[entry.Key] = entry.Value;
            }
        }

        public void Update(AchievementContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            foreach (AchievementDefinition definition in _definitions.Values)
            {
                AchievementProgress progress = GetOrCreate(definition.Id);
                if (progress.IsUnlocked)
                {
                    continue;
                }

                decimal observedProgress = definition.Objective.GetProgress(context);
                progress.UpdateProgress(observedProgress);

                if (definition.Objective.IsCompleted(context))
                {
                    progress.Unlock();
                    foreach (IAchievementReward reward in definition.Rewards)
                    {
                        reward.Apply(context, definition);
                    }

                    progress.Claim();
                }
            }

            SyncState();
        }

        private AchievementProgress GetOrCreate(string achievementId)
        {
            if (_progress.TryGetValue(achievementId, out AchievementProgress progress))
            {
                return progress;
            }

            AchievementProgress created = new AchievementProgress(achievementId);
            _progress[achievementId] = created;
            return created;
        }

        private void SyncState()
        {
            State.ProgressById.Clear();
            foreach (KeyValuePair<string, AchievementProgress> entry in _progress)
            {
                State.ProgressById[entry.Key] = new AchievementProgressSnapshot
                {
                    CurrentProgress = entry.Value.CurrentProgress,
                    IsUnlocked = entry.Value.IsUnlocked,
                    IsClaimed = entry.Value.IsClaimed
                };
            }
        }
    }
}
