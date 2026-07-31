using System;
using System.Collections.Generic;
using CashEngine.Core;
using CashEngine.Gameplay;
using WalletNamespace = CashEngine.Wallet;

namespace CashEngine.Ads
{
    /// <summary>
    /// Describes a reward that can be granted after a rewarded ad is watched.
    /// </summary>
    public interface IAdReward
    {
        void Apply(MissionContext context);
    }

    /// <summary>
    /// Grants wallet currency after a rewarded ad.
    /// </summary>
    public sealed class AdCurrencyReward : IAdReward
    {
        public AdCurrencyReward(WalletNamespace.Currency currency, decimal amount, string reason = "RewardedAd")
        {
            Currency = currency ?? throw new ArgumentNullException(nameof(currency));
            Amount = amount;
            Reason = reason ?? string.Empty;
        }

        public WalletNamespace.Currency Currency { get; }
        public decimal Amount { get; }
        public string Reason { get; }

        public void Apply(MissionContext context)
        {
            context.Wallet.Add(Amount, Reason, "RewardedAd");
        }
    }

    /// <summary>
    /// Grants progression when a rewarded ad is watched.
    /// </summary>
    public sealed class AdProgressionReward : IAdReward
    {
        public AdProgressionReward(string key, decimal amount)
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

        public void Apply(MissionContext context)
        {
            context.Progression.SetLevel(Key, context.Progression.GetLevel(Key) + Amount);
        }
    }

    /// <summary>
    /// A reusable rewarded-ad reward offer that can be serviced by the ad system.
    /// </summary>
    public sealed class RewardedAdOffer
    {
        public RewardedAdOffer(string id, string displayName, string description, params IAdReward[] rewards)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("An ad offer id is required.", nameof(id));
            }

            Id = id;
            DisplayName = displayName ?? string.Empty;
            Description = description ?? string.Empty;
            Rewards = rewards ?? Array.Empty<IAdReward>();
        }

        public string Id { get; }
        public string DisplayName { get; }
        public string Description { get; }
        public IReadOnlyList<IAdReward> Rewards { get; }
    }

    /// <summary>
    /// Manages rewarded-ad offers and exposes a simple completion flow.
    /// </summary>
    public sealed class RewardedAdManager : IService
    {
        private readonly Dictionary<string, RewardedAdOffer> _offers = new Dictionary<string, RewardedAdOffer>(StringComparer.OrdinalIgnoreCase);

        public RewardedAdOffer? GetOffer(string offerId)
        {
            if (string.IsNullOrWhiteSpace(offerId))
            {
                throw new ArgumentException("An offer id is required.", nameof(offerId));
            }

            return _offers.TryGetValue(offerId, out RewardedAdOffer offer) ? offer : null;
        }

        public void Register(RewardedAdOffer offer)
        {
            if (offer == null)
            {
                throw new ArgumentNullException(nameof(offer));
            }

            _offers[offer.Id] = offer;
        }

        public void Claim(string offerId, MissionContext context)
        {
            if (context == null)
            {
                throw new ArgumentNullException(nameof(context));
            }

            RewardedAdOffer? offer = GetOffer(offerId);
            if (offer == null)
            {
                throw new InvalidOperationException("The requested ad offer does not exist.");
            }

            foreach (IAdReward reward in offer.Rewards)
            {
                reward.Apply(context);
            }
        }
    }
}

/// UnlockReward

/// MissionReward

/// ItemReward

/// MultiplierReward

/// PremiumCurrencyReward

/// SkinReward
/// Requested

/// 

/// Loading

/// Showing
///↓
/// Completed
///↓
/// Reward Granted
///↓
///Saved
///↓
///Analytics
///↓
/// Events
/// Cooldown
/// Max Claims
/// Daily Claims
/// Reset
/// Expiration
/// TimesClaimed
/// LastClaimUtc
/// LifetimeClaims
/// LifetimeRewards
/// RewardedAdStarted
/// RewardedAdCompleted
/// RewardedAdSkipped
/// RewardedAdFailed
/// RewardGranted
/// AdClaimResult
/// ↓
/// Success
/// FailureReason
/// GrantedRewards
/// Duration
/// Offer
/// Timestamp
/// IRewardedAdProvider
/// ↓
/// Show()
/// IsReady()
/// Load()
/// Initialize()
/// Destroy()
/// Claim count
/// Cooldown
/// LastClaim
/// Lifetime statistics
/// RewardedAdDefinition
/// reward
/// cooldown
/// icon
/// description
/// Ad Viewed
/// Ad Failed
/// Ad Skipped
/// Ad Rewarded
/// Reward Type
/// Reward Value