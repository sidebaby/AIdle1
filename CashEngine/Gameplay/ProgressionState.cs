using System;
using System.Collections.Generic;
using CashEngine.Core;

namespace CashEngine.Gameplay
{
    /// <summary>
    /// Stores reusable progression values such as levels and unlock progress for gameplay systems.
    /// </summary>
    public sealed class ProgressionState : IService
    {
        private readonly Dictionary<string, decimal> _levels = new Dictionary<string, decimal>(StringComparer.OrdinalIgnoreCase);

        public decimal GetLevel(string key)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("A progression key is required.", nameof(key));
            }

            return _levels.TryGetValue(key, out decimal value) ? value : 0m;
        }

        public void SetLevel(string key, decimal value)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("A progression key is required.", nameof(key));
            }

            if (value < 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(value), "Progression values cannot be negative.");
            }

            _levels[key] = value;
        }

        public bool HasLevel(string key, decimal requiredLevel)
        {
            return GetLevel(key) >= requiredLevel;
        }
    }
}
