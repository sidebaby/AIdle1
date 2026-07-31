using System;
using System.Collections.Generic;
using CashEngine.Core;
using WalletNamespace = CashEngine.Wallet;

namespace CashEngine.Gameplay
{
    /// <summary>
    /// Context used when processing a shop purchase.
    /// </summary>
    public sealed class ShopContext
    {
        public ShopContext(ProgressionState progression, WalletNamespace.Wallet wallet, ProductionManager? productionManager = null)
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
    /// Describes a gameplay effect that can be applied by a shop item.
    /// </summary>
    public interface IShopEffect
    {
        void Apply(ShopContext context);
    }

    /// <summary>
    /// Applies a production multiplier to a generator.
    /// </summary>
    public sealed class ShopProductionMultiplierEffect : IShopEffect
    {
        public ShopProductionMultiplierEffect(string generatorId, decimal multiplier)
        {
            if (string.IsNullOrWhiteSpace(generatorId))
            {
                throw new ArgumentException("A generator id is required.", nameof(generatorId));
            }

            if (multiplier <= 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(multiplier), "A multiplier must be positive.");
            }

            GeneratorId = generatorId;
            Multiplier = multiplier;
        }

        public string GeneratorId { get; }
        public decimal Multiplier { get; }

        public void Apply(ShopContext context)
        {
            if (context.ProductionManager == null)
            {
                return;
            }

            foreach (ProductionGenerator generator in context.ProductionManager.Generators)
            {
                if (string.Equals(generator.Id, GeneratorId, StringComparison.OrdinalIgnoreCase))
                {
                    generator.ApplyMultiplier(Multiplier);
                    return;
                }
            }
        }
    }

    /// <summary>
    /// Applies a progression reward effect.
    /// </summary>
    public sealed class ShopProgressionRewardEffect : IShopEffect
    {
        public ShopProgressionRewardEffect(string key, decimal amount)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("A progression key is required.", nameof(key));
            }

            if (amount <= 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(amount), "A reward amount must be positive.");
            }

            Key = key;
            Amount = amount;
        }

        public string Key { get; }
        public decimal Amount { get; }

        public void Apply(ShopContext context)
        {
            context.Progression.SetLevel(Key, context.Progression.GetLevel(Key) + Amount);
        }
    }

    /// <summary>
    /// Describes one shop item that can be purchased.
    /// </summary>
    public sealed class ShopItemDefinition
    {
        public ShopItemDefinition(string id, string displayName, string description, WalletNamespace.Currency currency, decimal cost, params IShopEffect[] effects)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("A shop item id is required.", nameof(id));
            }

            Id = id;
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
            Currency = currency ?? throw new ArgumentNullException(nameof(currency));
            Cost = cost;
            Effects = effects ?? Array.Empty<IShopEffect>();
        }

        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public WalletNamespace.Currency Currency { get; }
        public decimal Cost { get; }
        public IReadOnlyList<IShopEffect> Effects { get; }
    }

    /// <summary>
    /// Serializable purchase state for the shop system.
    /// </summary>
    public sealed class ShopState
    {
        public Dictionary<string, ShopPurchaseSnapshot> PurchasesById { get; set; } = new Dictionary<string, ShopPurchaseSnapshot>(StringComparer.OrdinalIgnoreCase);
    }

    /// <summary>
    /// Serializable purchase info for one shop item.
    /// </summary>
    public sealed class ShopPurchaseSnapshot
    {
        public bool IsPurchased { get; set; }
    }

    /// <summary>
    /// Manages shop purchases and applies their effects.
    /// </summary>
    public sealed class ShopManager : IService
    {
        private readonly Dictionary<string, ShopItemDefinition> _definitions = new Dictionary<string, ShopItemDefinition>(StringComparer.OrdinalIgnoreCase);

        public ShopManager() : this(null)
        {
        }

        public ShopManager(ShopState? state)
        {
            Restore(state);
        }

        public ShopState State { get; } = new ShopState();

        public void Register(ShopItemDefinition definition)
        {
            if (definition == null)
            {
                throw new ArgumentNullException(nameof(definition));
            }

            _definitions[definition.Id] = definition;
            if (!State.PurchasesById.ContainsKey(definition.Id))
            {
                State.PurchasesById[definition.Id] = new ShopPurchaseSnapshot();
            }
        }

        public void Restore(ShopState? state)
        {
            State.PurchasesById.Clear();
            if (state == null)
            {
                return;
            }

            foreach (KeyValuePair<string, ShopPurchaseSnapshot> entry in state.PurchasesById)
            {
                State.PurchasesById[entry.Key] = entry.Value;
            }
        }

        public bool IsPurchased(string itemId)
        {
            if (string.IsNullOrWhiteSpace(itemId))
            {
                throw new ArgumentException("A shop item id is required.", nameof(itemId));
            }

            return State.PurchasesById.TryGetValue(itemId, out ShopPurchaseSnapshot snapshot) && snapshot.IsPurchased;
        }

        public bool TryPurchase(string itemId, ShopContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            if (!TryGetDefinition(itemId, out ShopItemDefinition definition))
            {
                throw new InvalidOperationException("The requested shop item does not exist.");
            }

            if (IsPurchased(itemId))
            {
                return false;
            }

            if (!context.Wallet.CanSpend(definition.Cost))
            {
                return false;
            }

            context.Wallet.Spend(definition.Cost, "ShopPurchase", definition.Id);
            foreach (IShopEffect effect in definition.Effects)
            {
                effect.Apply(context);
            }

            if (!State.PurchasesById.TryGetValue(itemId, out ShopPurchaseSnapshot snapshot))
            {
                snapshot = new ShopPurchaseSnapshot();
                State.PurchasesById[itemId] = snapshot;
            }

            snapshot.IsPurchased = true;
            return true;
        }

        private bool TryGetDefinition(string itemId, out ShopItemDefinition definition)
        {
            return _definitions.TryGetValue(itemId, out definition);
        }
    }
}
