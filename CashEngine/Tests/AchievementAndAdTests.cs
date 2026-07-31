using CashEngine.Ads;
using CashEngine.Gameplay;
using NUnit.Framework;
using WalletNamespace = CashEngine.Wallet;

namespace CashEngine.Tests
{
    public sealed class AchievementAndAdTests
    {
        [Test]
        public void AchievementManager_UnlocksAndRewardsProgress()
        {
            ProgressionState progression = new ProgressionState();
            WalletNamespace.Wallet wallet = new WalletNamespace.Wallet(WalletNamespace.Currency.Coins, 0m);
            AchievementManager achievementManager = new AchievementManager();

            AchievementDefinition achievement = new AchievementDefinition(
                "earn-100",
                "Earn 100 coins",
                "Earn enough coins to unlock the achievement",
                new WalletIncomeAchievementObjective(100m),
                new AchievementProgressionReward("mastery", 1m));

            achievementManager.Register(achievement);
            wallet.Add(100m, "TestIncome");
            achievementManager.Update(new AchievementContext(progression, wallet));

            AchievementProgressSnapshot progress = achievementManager.State.ProgressById["earn-100"];
            Assert.That(progress.IsUnlocked, Is.True);
            Assert.That(progression.GetLevel("mastery"), Is.EqualTo(1m));
        }

        [Test]
        public void RewardedAdManager_GrantsOfferRewards()
        {
            ProgressionState progression = new ProgressionState();
            WalletNamespace.Wallet wallet = new WalletNamespace.Wallet(WalletNamespace.Currency.Coins, 0m);
            RewardedAdManager adManager = new RewardedAdManager();

            RewardedAdOffer offer = new RewardedAdOffer(
                "double-reward",
                "Double reward",
                "A simple rewarded ad reward offer",
                new AdCurrencyReward(WalletNamespace.Currency.Coins, 5m),
                new AdProgressionReward("ad-boost", 1m));

            adManager.Register(offer);
            adManager.Claim("double-reward", new MissionContext(progression, wallet));

            Assert.That(wallet.Balance, Is.EqualTo(5m));
            Assert.That(progression.GetLevel("ad-boost"), Is.EqualTo(1m));
        }
    }
}
