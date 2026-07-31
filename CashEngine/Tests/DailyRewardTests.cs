using CashEngine.Gameplay;
using NUnit.Framework;
using WalletNamespace = CashEngine.Wallet;

namespace CashEngine.Tests
{
    public sealed class DailyRewardTests
    {
        [Test]
        public void DailyRewardManager_ClaimsCurrencyAndProgressionReward()
        {
            ProgressionState progression = new ProgressionState();
            WalletNamespace.Wallet wallet = new WalletNamespace.Wallet(WalletNamespace.Currency.Coins, 0m);
            DailyRewardManager manager = new DailyRewardManager();

            DailyRewardDefinition reward = new DailyRewardDefinition(
                "starter",
                "Starter reward",
                "Daily starter reward",
                WalletNamespace.Currency.Coins,
                5m,
                1m,
                "daily-streak");

            manager.Register(reward);
            manager.Claim("starter", new DateOnly(2026, 7, 29), new DailyRewardContext(progression, wallet));

            Assert.That(wallet.Balance, Is.EqualTo(5m));
            Assert.That(progression.GetLevel("daily-streak"), Is.EqualTo(1m));
        }
    }
}
