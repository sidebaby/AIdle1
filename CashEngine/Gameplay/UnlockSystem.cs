using System;
using System.Collections.Generic;
using CashEngine.Core;

namespace CashEngine.Gameplay
{
    /// <summary>
    /// Represents a requirement that must be satisfied before an unlock becomes available.
    /// </summary>
    public interface IUnlockRequirement
    {
        bool IsSatisfied(ProgressionState progression);
    }

    /// <summary>
    /// Requires a progression level for a named key.
    /// </summary>
    public sealed class RequiredLevelRequirement : IUnlockRequirement
    {
        public RequiredLevelRequirement(string key, decimal requiredLevel)
        {
            if (string.IsNullOrWhiteSpace(key))
            {
                throw new ArgumentException("A progression key is required.", nameof(key));
            }

            if (requiredLevel < 0m)
            {
                throw new ArgumentOutOfRangeException(nameof(requiredLevel), "The required level cannot be negative.");
            }

            Key = key;
            RequiredLevel = requiredLevel;
        }

        public string Key { get; }
        public decimal RequiredLevel { get; }

        public bool IsSatisfied(ProgressionState progression)
        {
            return progression != null && progression.HasLevel(Key, RequiredLevel);
        }
    }

    /// <summary>
    /// Describes a feature unlock that can be granted once its requirements are met.
    /// </summary>
    public sealed class UnlockDefinition
    {
        public UnlockDefinition(string id, string displayName, string description, params IUnlockRequirement[] requirements)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("An unlock id is required.", nameof(id));
            }

            Id = id;
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
            Requirements = requirements ?? Array.Empty<IUnlockRequirement>();
        }

        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public IReadOnlyList<IUnlockRequirement> Requirements { get; }
    }

    /// <summary>
    /// Evaluates unlock definitions against progression state.
    /// </summary>
    public sealed class UnlockManager : IService
    {
        public bool IsUnlocked(UnlockDefinition unlock, ProgressionState progression)
        {
            if (unlock == null)
            {
                throw new ArgumentNullException(nameof(unlock));
            }

            foreach (IUnlockRequirement requirement in unlock.Requirements)
            {
                if (!requirement.IsSatisfied(progression))
                {
                    return false;
                }
            }

            return true;
        }
    }
}
