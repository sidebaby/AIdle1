using CashEngine.Gameplay;
using NUnit.Framework;
using WalletNamespace = CashEngine.Wallet;

namespace CashEngine.Tests
{
    public sealed class MissionTests
    {
        [Test]
        public void MissionManager_CompletesMissionAndAppliesRewards()
        {
            ProgressionState progression = new ProgressionState();
            WalletNamespace.Wallet wallet = new WalletNamespace.Wallet(WalletNamespace.Currency.Coins, 0m);
            MissionManager missionManager = new MissionManager();

            MissionDefinition mission = new MissionDefinition(
                "earn-10-coins",
                "Earn 10 coins",
                "Earn enough coins to complete the mission",
                new CurrencyEarnedObjective(10m),
                new CurrencyReward(WalletNamespace.Currency.Coins, 5m));

            missionManager.Register(mission);
            wallet.Add(10m, "TestIncome");

            missionManager.Update(new MissionContext(progression, wallet));

            MissionProgress progress = missionManager.GetProgress("earn-10-coins");
            Assert.That(progress, Is.Not.Null);
            Assert.That(progress.IsCompleted, Is.True);
            Assert.That(wallet.Balance, Is.EqualTo(15m));
        }

        [Test]
        public void MissionManager_RespectsUnlockRequirement()
        {
            ProgressionState progression = new ProgressionState();
            WalletNamespace.Wallet wallet = new WalletNamespace.Wallet(WalletNamespace.Currency.Coins, 0m);
            MissionManager missionManager = new MissionManager();

            MissionDefinition mission = new MissionDefinition(
                "unlock-then-earn",
                "Unlock then earn",
                "Requires a progression level",
                new ProgressionObjective("business", 1m),
                new RequiredLevelRequirement("business", 1m));

            missionManager.Register(mission);
            progression.SetLevel("business", 1m);
            missionManager.Update(new MissionContext(progression, wallet));

            MissionProgress progress = missionManager.GetProgress("unlock-then-earn");
            Assert.That(progress, Is.Not.Null);
            Assert.That(progress.IsCompleted, Is.True);
        }
    }
}
