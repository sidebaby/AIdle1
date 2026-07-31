using System;
using System.Collections.Generic;
using CashEngine.Core;
using WalletNamespace = CashEngine.Wallet;

namespace CashEngine.Gameplay
{
    /// <summary>
    /// Context used to purchase a manager upgrade.
    /// </summary>
    public sealed class ManagerContext
    {
        public ManagerContext(ProgressionState progression, WalletNamespace.Wallet wallet, ProductionManager? productionManager = null)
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
    /// Describes a manager that can unlock and boost a production generator.
    /// </summary>
    public sealed class ManagerDefinition
    {
        public ManagerDefinition(string id, string displayName, string description, WalletNamespace.Currency currency, decimal cost, string generatorId, decimal multiplier)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("A manager id is required.", nameof(id));
            }

            if (string.IsNullOrWhiteSpace(generatorId))
            {
                throw new ArgumentException("A generator id is required.", nameof(generatorId));
            }

            if (multiplier <= 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(multiplier), "A multiplier must be positive.");
            }

            Id = id;
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
            Currency = currency ?? throw new ArgumentNullException(nameof(currency));
            Cost = cost;
            GeneratorId = generatorId;
            Multiplier = multiplier;
        }

        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public WalletNamespace.Currency Currency { get; }
        public decimal Cost { get; }
        public string GeneratorId { get; }
        public decimal Multiplier { get; }
    }

    /// <summary>
    /// Serializable state for purchased managers.
    /// </summary>
    public sealed class ManagerState
    {
        public Dictionary<string, bool> PurchasedManagers { get; set; } = new Dictionary<string, bool>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Purchases managers and applies production boosts.
    /// </summary>
    public sealed class ManagerManager : IService
    {
        private readonly Dictionary<string, ManagerDefinition> _definitions = new Dictionary<string, ManagerDefinition>(StringComparer.OrdinalIgnoreCase);

        public ManagerManager() : this(null)
        {
        }

        public ManagerManager(ManagerState? state)
        {
            Restore(state);
        }

        public ManagerState State { get; } = new ManagerState();

        public void Register(ManagerDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            _definitions[definition.Id] = definition;
            if (!State.PurchasedManagers.ContainsKey(definition.Id))
            {
                State.PurchasedManagers[definition.Id] = false;
            }
        }

        public void Restore(ManagerState? state)
        {
            State.PurchasedManagers.Clear();
            if (state == null)
            {
                return;
            }

            foreach (KeyValuePair<string, bool> entry in state.PurchasedManagers)
            {
                State.PurchasedManagers[entry.Key] = entry.Value;
            }
        }

        public bool IsPurchased(string managerId)
        {
            if (string.IsNullOrWhiteSpace(managerId))
            {
                throw new ArgumentException("A manager id is required.", nameof(managerId));
            }

            return State.PurchasedManagers.TryGetValue(managerId, out bool purchased) && purchased;
        }

        public bool TryPurchase(string managerId, ManagerContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (!TryGetDefinition(managerId, out ManagerDefinition definition))
            {
                throw new InvalidOperationException("The requested manager does not exist.");
            }

            if (IsPurchased(managerId))
            {
                return false;
            }

            if (!context.Wallet.CanSpend(definition.Cost))
            {
                return false;
            }

            context.Wallet.Spend(definition.Cost, "ManagerPurchase", definition.Id);
            if (context.ProductionManager != null)
            {
                foreach (ProductionGenerator generator in context.ProductionManager.Generators)
                {
                    if (string.Equals(generator.Id, definition.GeneratorId, StringComparison.OrdinalIgnoreCase))
                    {
                        generator.Unlock();
                        generator.ApplyMultiplier(definition.Multiplier);
                        break;
                    }
                }
            }

            State.PurchasedManagers[managerId] = true;
            return true;
        }

        private bool TryGetDefinition(string managerId, out ManagerDefinition definition)
        {
            return _definitions.TryGetValue(managerId, out definition);
        }
    }
}
