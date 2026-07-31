using System;
using System.Collections.Generic;
using CashEngine.Core;
using WalletNamespace = CashEngine.Wallet;

namespace CashEngine.Gameplay
{
    /// <summary>
    /// Context required to perform a prestige reset.
    /// </summary>
    public sealed class PrestigeContext
    {
        public PrestigeContext(ProgressionState progression, WalletNamespace.Wallet wallet, ProductionManager? productionManager = null)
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
    /// Describes a prestige reset definition.
    /// </summary>
    public sealed class PrestigeDefinition
    {
        public PrestigeDefinition(string id, string displayName, string description, decimal requiredBalance, decimal permanentMultiplier)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("A prestige id is required.", nameof(id));
            }

            if (requiredBalance < 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(requiredBalance), "The required balance cannot be negative.");
            }

            if (permanentMultiplier <= 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(permanentMultiplier), "The permanent multiplier must be positive.");
            }

            Id = id;
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
            RequiredBalance = requiredBalance;
            PermanentMultiplier = permanentMultiplier;
        }

        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public decimal RequiredBalance { get; }
        public decimal PermanentMultiplier { get; }
    }

    /// <summary>
    /// Serializable persistence state for prestige progression.
    /// </summary>
    public sealed class PrestigeState
    {
        public decimal TotalPrestiges { get; set; }
        public decimal PermanentMultiplier { get; set; } = 1m;
    }

    /// <summary>
    /// Applies prestige resets and permanent progression rewards.
    /// </summary>
    public sealed class PrestigeManager : IService
    {
        private readonly Dictionary<string, PrestigeDefinition> _definitions = new Dictionary<string, PrestigeDefinition>(StringComparer.OrdinalIgnoreCase);

        public PrestigeManager() : this(null)
        {
        }

        public PrestigeManager(PrestigeState? state)
        {
            Restore(state);
        }

        public PrestigeState State { get; } = new PrestigeState();

        public void Register(PrestigeDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            _definitions[definition.Id] = definition;
        }

        public void Restore(PrestigeState? state)
        {
            if (state == null)
            {
                State.TotalPrestiges = 0m;
                State.PermanentMultiplier = 1m;
                return;
            }

            State.TotalPrestiges = state.TotalPrestiges;
            State.PermanentMultiplier = state.PermanentMultiplier;
        }

        public bool TryPrestige(string definitionId, PrestigeContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (!TryGetDefinition(definitionId, out PrestigeDefinition definition))
            {
                throw new InvalidOperationException("The requested prestige definition does not exist.");
            }

            if (context.Wallet.Balance < definition.RequiredBalance)
            {
                return false;
            }

            context.Wallet.Reset();
            State.TotalPrestiges += 1m;
            State.PermanentMultiplier += definition.PermanentMultiplier;
            context.Progression.SetLevel("prestige", State.TotalPrestiges);

            if (context.ProductionManager != null)
            {
                foreach (ProductionGenerator generator in context.ProductionManager.Generators)
                {
                    generator.ApplyMultiplier(generator.Multiplier * State.PermanentMultiplier);
                }
            }

            return true;
        }

        private bool TryGetDefinition(string definitionId, out PrestigeDefinition definition)
        {
            return _definitions.TryGetValue(definitionId, out definition);
        }
    }
}
