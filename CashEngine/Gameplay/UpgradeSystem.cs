using System;
using System.Collections.Generic;
using CashEngine.Core;
using CashEngine.Wallet;

namespace CashEngine.Gameplay
{
    /// <summary>
    /// Describes a gameplay effect that can be applied by an upgrade.
    /// </summary>
    public interface IUpgradeEffect
    {
        void Apply(ProductionManager productionManager, ProgressionState progression);
    }

    /// <summary>
    /// Applies a multiplier to a named generator.
    /// </summary>
    public sealed class ProductionMultiplierEffect : IUpgradeEffect
    {
        public ProductionMultiplierEffect(string generatorId, decimal multiplier)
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

        public void Apply(ProductionManager productionManager, ProgressionState progression)
        {
            if (productionManager == null)
            {
                throw new ArgumentNullException(nameof(productionManager));
            }

            foreach (ProductionGenerator generator in productionManager.Generators)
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
    /// Describes one upgrade purchase that can modify gameplay systems.
    /// </summary>
    public sealed class UpgradeDefinition
    {
        public UpgradeDefinition(string id, string displayName, string description, string category, Currency currency, decimal cost, params IUpgradeEffect[] effects)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("An upgrade id is required.", nameof(id));
            }

            Id = id;
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
            Category = category ?? string.Empty;
            Currency = currency ?? throw new ArgumentNullException(nameof(currency));
            Cost = cost;
            Effects = effects ?? Array.Empty<IUpgradeEffect>();
        }

        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public string Category { get; }
        public Currency Currency { get; }
        public decimal Cost { get; }
        public IReadOnlyList<IUpgradeEffect> Effects { get; }
    }

    /// <summary>
    /// Purchases upgrades and applies their effects to gameplay systems.
    /// </summary>
    public sealed class UpgradeManager : IService
    {
        private readonly HashSet<string> _purchasedUpgradeIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        public bool TryPurchase(UpgradeDefinition upgrade, ProductionManager productionManager, CashEngine.Wallet.Wallet wallet, ProgressionState progression)
        {
            if (upgrade == null)
            {
                throw new ArgumentNullException(nameof(upgrade));
            }

            if (_purchasedUpgradeIds.Contains(upgrade.Id))
            {
                return false;
            }

            if (wallet == null || progression == null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            if (wallet.Balance < upgrade.Cost)
            {
                return false;
            }

            wallet.Spend(upgrade.Cost, "UpgradePurchase", upgrade.Id);
            _purchasedUpgradeIds.Add(upgrade.Id);

            foreach (IUpgradeEffect effect in upgrade.Effects)
            {
                effect.Apply(productionManager, progression);
            }

            progression.SetLevel(upgrade.Id, 1m);
            return true;
        }
    }
}
