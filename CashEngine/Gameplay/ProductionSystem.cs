using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;
using CashEngine.Core;
using CashEngine.Wallet;

namespace CashEngine.Gameplay
{
    /// <summary>
    /// Represents one idle production generator that creates income over time.
    /// </summary>
    public sealed class ProductionGenerator
    {
        private decimal _multiplier = 1m;

        public ProductionGenerator(string id, string displayName, Currency currency, decimal baseIncomePerSecond)
            : this(id, displayName, currency, baseIncomePerSecond, 1m, false)
        {
        }

        [JsonConstructor]
        public ProductionGenerator(string id, string displayName, Currency currency, decimal baseIncomePerSecond, decimal multiplier, bool isUnlocked)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("A generator id is required.", nameof(id));
            }

            if (baseIncomePerSecond <= 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(baseIncomePerSecond), "Base income must be positive.");
            }

            if (multiplier <= 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(multiplier), "Multipliers must be positive.");
            }

            Id = id;
            DisplayName = displayName ?? string.Empty;
            Currency = currency ?? throw new ArgumentNullException(nameof(currency));
            BaseIncomePerSecond = baseIncomePerSecond;
            Multiplier = multiplier;
            IsUnlocked = isUnlocked;
        }

        [JsonInclude]
        public string Id { get; }
        [JsonInclude]
        public string DisplayName { get; }
        [JsonInclude]
        public Currency Currency { get; }
        [JsonInclude]
        public decimal BaseIncomePerSecond { get; }
        [JsonInclude]
        public decimal Multiplier
        {
            get => _multiplier;
            private set => _multiplier = value;
        }
        [JsonInclude]
        public bool IsUnlocked { get; private set; }

        public void Unlock()
        {
            IsUnlocked = true;
        }

        public void ApplyMultiplier(decimal multiplier)
        {
            if (multiplier <= 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(multiplier), "Multipliers must be positive.");
            }

            Multiplier = multiplier;
        }

        public decimal CalculateIncomePerSecond()
        {
            return BaseIncomePerSecond * Multiplier;
        }
    }

    /// <summary>
    /// Manages a collection of production generators and simulates idle earnings.
    /// </summary>
    public sealed class ProductionManager : IService
    {
        private readonly List<ProductionGenerator> _generators = new List<ProductionGenerator>();

        public IReadOnlyList<ProductionGenerator> Generators => _generators;

        public void Register(ProductionGenerator generator)
        {
            if (generator == null)
            {
                throw new ArgumentNullException(nameof(generator));
            }

            _generators.Add(generator);
        }

        public decimal SimulateAndCollect(float elapsedSeconds, CashEngine.Wallet.Wallet wallet, string reason)
        {
            if (wallet == null)
            {
                throw new ArgumentNullException(nameof(wallet));
            }

            if (elapsedSeconds < 0f)
            {
                throw new ArgumentOutOfRangeException(nameof(elapsedSeconds), "Elapsed time cannot be negative.");
            }

            decimal totalIncome = 0m;
            foreach (ProductionGenerator generator in _generators)
            {
                if (!generator.IsUnlocked)
                {
                    continue;
                }

                decimal income = generator.CalculateIncomePerSecond() * (decimal)elapsedSeconds;
                totalIncome += income;
            }

            if (totalIncome > 0m)
            {
                wallet.Add(totalIncome, reason);
            }

            return totalIncome;
        }
    }
}
