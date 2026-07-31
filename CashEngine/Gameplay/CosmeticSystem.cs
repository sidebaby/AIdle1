using System;
using System.Collections.Generic;
using WalletNamespace = CashEngine.Wallet;

namespace CashEngine.Gameplay
{
    /// <summary>
    /// Defines a cosmetic item that can be unlocked through progression and optional currency spending.
    /// </summary>
    public sealed class CosmeticDefinition
    {
        public CosmeticDefinition(string id, string displayName, string description, string requirementKey, decimal requiredLevel, decimal unlockCost = 0m, string category = "")
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("A cosmetic id is required.", nameof(id));
            }

            if (string.IsNullOrWhiteSpace(requirementKey))
            {
                throw new ArgumentException("A progression requirement key is required.", nameof(requirementKey));
            }

            if (requiredLevel < 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(requiredLevel), "The required level cannot be negative.");
            }

            if (unlockCost < 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(unlockCost), "The unlock cost cannot be negative.");
            }

            Id = id;
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
            RequirementKey = requirementKey;
            RequiredLevel = requiredLevel;
            UnlockCost = unlockCost;
            Category = category ?? string.Empty;
        }

        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public string RequirementKey { get; }
        public decimal RequiredLevel { get; }
        public decimal UnlockCost { get; }
        public string Category { get; }
    }

    /// <summary>
    /// Serializable state for cosmetic unlocks.
    /// </summary>
    public sealed class CosmeticState
    {
        public Dictionary<string, CosmeticUnlockSnapshot> UnlocksById { get; set; } = new Dictionary<string, CosmeticUnlockSnapshot>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Serializable unlock data for one cosmetic item.
    /// </summary>
    public sealed class CosmeticUnlockSnapshot
    {
        public bool IsUnlocked { get; set; }
    }

    /// <summary>
    /// Manages cosmetics and their unlock conditions.
    /// </summary>
    public sealed class CosmeticManager
    {
        private readonly Dictionary<string, CosmeticDefinition> _definitions = new Dictionary<string, CosmeticDefinition>(StringComparer.OrdinalIgnoreCase);

        public CosmeticManager() : this(null)
        {
        }

        public CosmeticManager(CosmeticState? state)
        {
            Restore(state);
        }

        public CosmeticState State { get; } = new CosmeticState();

        public void Register(CosmeticDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            _definitions[definition.Id] = definition;
            if (!State.UnlocksById.ContainsKey(definition.Id))
            {
                State.UnlocksById[definition.Id] = new CosmeticUnlockSnapshot();
            }
        }

        public void Restore(CosmeticState? state)
        {
            State.UnlocksById.Clear();
            if (state == null)
            {
                return;
            }

            foreach (KeyValuePair<string, CosmeticUnlockSnapshot> entry in state.UnlocksById)
            {
                State.UnlocksById[entry.Key] = entry.Value;
            }
        }

        public bool IsUnlocked(string cosmeticId)
        {
            if (string.IsNullOrWhiteSpace(cosmeticId))
            {
                throw new ArgumentException("A cosmetic id is required.", nameof(cosmeticId));
            }

            return State.UnlocksById.TryGetValue(cosmeticId, out CosmeticUnlockSnapshot snapshot) && snapshot.IsUnlocked;
        }

        public bool TryUnlock(string cosmeticId, ProgressionState progression, WalletNamespace.Wallet? wallet = null)
        {
            if (progression == null)
            {
                throw new ArgumentNullException(nameof(progression));
            }

            if (!TryGetDefinition(cosmeticId, out CosmeticDefinition definition))
            {
                throw new InvalidOperationException("The requested cosmetic does not exist.");
            }

            if (IsUnlocked(cosmeticId))
            {
                return false;
            }

            if (!progression.HasLevel(definition.RequirementKey, definition.RequiredLevel))
            {
                return false;
            }

            if (wallet != null && definition.UnlockCost > 0m && !wallet.CanSpend(definition.UnlockCost))
            {
                return false;
            }

            if (wallet != null && definition.UnlockCost > 0m)
            {
                wallet.Spend(definition.UnlockCost, "CosmeticUnlock", definition.Id);
            }

            if (!State.UnlocksById.TryGetValue(cosmeticId, out CosmeticUnlockSnapshot snapshot))
            {
                snapshot = new CosmeticUnlockSnapshot();
                State.UnlocksById[cosmeticId] = snapshot;
            }

            snapshot.IsUnlocked = true;
            return true;
        }

        private bool TryGetDefinition(string cosmeticId, out CosmeticDefinition definition)
        {
            return _definitions.TryGetValue(cosmeticId, out definition);
        }
    }
}
