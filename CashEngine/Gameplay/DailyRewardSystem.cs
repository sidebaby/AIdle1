using System;
using System.Collections.Generic;
using CashEngine.Core;
using WalletNamespace = CashEngine.Wallet;

namespace CashEngine.Gameplay
{
    /// <summary>
    /// Context required to grant a daily reward.
    /// </summary>
    public sealed class DailyRewardContext
    {
        public DailyRewardContext(ProgressionState progression, WalletNamespace.Wallet wallet)
        {
            Progression = progression ?? throw new ArgumentNullException(nameof(progression));
            Wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
        }

        public ProgressionState Progression { get; }
        public WalletNamespace.Wallet Wallet { get; }
    }

    /// <summary>
    /// Describes one daily reward definition that can be claimed once per day.
    /// </summary>
    public sealed class DailyRewardDefinition
    {
        public DailyRewardDefinition(string id, string displayName, string description, WalletNamespace.Currency currency, decimal baseCurrencyAmount, decimal progressionRewardAmount = 0m, string? progressionRewardKey = null)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("A daily reward id is required.", nameof(id));
            }

            if (baseCurrencyAmount < 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(baseCurrencyAmount), "The reward amount cannot be negative.");
            }

            Id = id;
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
            Currency = currency ?? throw new ArgumentNullException(nameof(currency));
            BaseCurrencyAmount = baseCurrencyAmount;
            ProgressionRewardAmount = progressionRewardAmount;
            ProgressionRewardKey = progressionRewardKey;
        }

        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public WalletNamespace.Currency Currency { get; }
        public decimal BaseCurrencyAmount { get; }
        public decimal ProgressionRewardAmount { get; }
        public string? ProgressionRewardKey { get; }
    }

    /// <summary>
    /// Serializable state for one daily reward schedule.
    /// </summary>
    public sealed class DailyRewardState
    {
        public Dictionary<string, DailyRewardClaimSnapshot> ClaimsById { get; set; } = new Dictionary<string, DailyRewardClaimSnapshot>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Serializable claim information for a daily reward schedule.
    /// </summary>
    public sealed class DailyRewardClaimSnapshot
    {
        public DateOnly? LastClaimedDay { get; set; }
        public int Streak { get; set; } = 1;
    }

    /// <summary>
    /// Manages daily reward claims, streaks and reward application.
    /// </summary>
    public sealed class DailyRewardManager : IService
    {
        private readonly Dictionary<string, DailyRewardDefinition> _definitions = new Dictionary<string, DailyRewardDefinition>(StringComparer.OrdinalIgnoreCase);

        public DailyRewardManager() : this(null)
        {
        }

        public DailyRewardManager(DailyRewardState? state)
        {
            Restore(state);
        }

        public DailyRewardState State { get; } = new DailyRewardState();

        public void Register(DailyRewardDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            _definitions[definition.Id] = definition;
            if (!State.ClaimsById.ContainsKey(definition.Id))
            {
                State.ClaimsById[definition.Id] = new DailyRewardClaimSnapshot();
            }
        }

        public void Restore(DailyRewardState? state)
        {
            State.ClaimsById.Clear();
            if (state == null)
            {
                return;
            }

            foreach (KeyValuePair<string, DailyRewardClaimSnapshot> entry in state.ClaimsById)
            {
                State.ClaimsById[entry.Key] = entry.Value;
            }
        }

        public bool CanClaim(string rewardId, DateOnly today)
        {
            if (string.IsNullOrWhiteSpace(rewardId))
            {
                throw new ArgumentException("A daily reward id is required.", nameof(rewardId));
            }

            if (!State.ClaimsById.TryGetValue(rewardId, out DailyRewardClaimSnapshot snapshot))
            {
                return true;
            }

            if (!snapshot.LastClaimedDay.HasValue)
            {
                return true;
            }

            return today > snapshot.LastClaimedDay.Value;
        }

        public void Claim(string rewardId, DateOnly today, DailyRewardContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (!TryGetDefinition(rewardId, out DailyRewardDefinition definition))
            {
                throw new InvalidOperationException("The requested daily reward does not exist.");
            }

            if (!CanClaim(rewardId, today))
            {
                throw new InvalidOperationException("The reward has already been claimed for this day.");
            }

            if (!State.ClaimsById.TryGetValue(rewardId, out DailyRewardClaimSnapshot snapshot))
            {
                snapshot = new DailyRewardClaimSnapshot();
                State.ClaimsById[rewardId] = snapshot;
            }

            int streak = 1;
            if (snapshot.LastClaimedDay.HasValue)
            {
                if (today == snapshot.LastClaimedDay.Value.AddDays(1))
                {
                    streak = snapshot.Streak + 1;
                }
                else if (today <= snapshot.LastClaimedDay.Value)
                {
                    throw new InvalidOperationException("The claimed day is not in the future.");
                }
            }

            snapshot.LastClaimedDay = today;
            snapshot.Streak = streak;

            decimal rewardAmount = definition.BaseCurrencyAmount * streak;
            context.Wallet.Add(rewardAmount, "DailyReward", definition.Id);

            if (!string.IsNullOrWhiteSpace(definition.ProgressionRewardKey) && definition.ProgressionRewardAmount > 0m)
            {
                context.Progression.SetLevel(definition.ProgressionRewardKey, context.Progression.GetLevel(definition.ProgressionRewardKey) + definition.ProgressionRewardAmount * streak);
            }
        }

        private bool TryGetDefinition(string rewardId, out DailyRewardDefinition definition)
        {
            return _definitions.TryGetValue(rewardId, out definition);
        }
    }
}
