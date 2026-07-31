using System;
using System.Collections.Generic;
using System.IO;
using CashEngine.Gameplay;
using CashEngine.Save;
using NUnit.Framework;
using WalletNamespace = CashEngine.Wallet;

namespace CashEngine.Tests
{
    public sealed class GameplayTests
    {
        [Test]
        public void ProductionManager_SimulatesIdleProductionAndAppliesUpgrades()
        {
            WalletNamespace.Wallet wallet = new WalletNamespace.Wallet(WalletNamespace.Currency.Coins, 10m);
            ProgressionState progression = new ProgressionState();
            ProductionManager productionManager = new ProductionManager();
            ProductionGenerator generator = new ProductionGenerator("coffee", "Coffee", WalletNamespace.Currency.Coins, 1.5m);
            generator.Unlock();
            productionManager.Register(generator);

            UpgradeDefinition upgrade = new UpgradeDefinition(
                "coffee-booster",
                "Coffee Booster",
                "Doubles coffee output",
                "Production",
                WalletNamespace.Currency.Coins,
                5m,
                new ProductionMultiplierEffect("coffee", 2m));

            UpgradeManager upgradeManager = new UpgradeManager();
            Assert.That(upgradeManager.TryPurchase(upgrade, productionManager, wallet, progression), Is.True);
            Assert.That(generator.Multiplier, Is.EqualTo(2m));

            decimal earned = productionManager.SimulateAndCollect(2f, wallet, "Coffee Production");

            Assert.That(earned, Is.EqualTo(6m));
            Assert.That(wallet.Balance, Is.EqualTo(11m));
        }

        [Test]
        public void UnlockManager_TracksFeatureUnlocksAndRequirements()
        {
            ProgressionState progression = new ProgressionState();
            UnlockManager unlockManager = new UnlockManager();
            UnlockDefinition unlock = new UnlockDefinition(
                "coffee-shop",
                "Coffee Shop",
                "Unlocks coffee production",
                new RequiredLevelRequirement("coffee", 1));

            progression.SetLevel("coffee", 1);
            Assert.That(unlockManager.IsUnlocked(unlock, progression), Is.True);
        }

        [Test]
        public void GameplaySnapshot_PersistsWithSaveStore()
        {
            string filePath = Path.Combine(Path.GetTempPath(), "cashengine-gameplay-test-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                ProductionManager productionManager = new ProductionManager();
                ProductionGenerator generator = new ProductionGenerator("coffee", "Coffee", WalletNamespace.Currency.Coins, 1m);
                generator.Unlock();
                productionManager.Register(generator);

                GameplaySnapshot snapshot = new GameplaySnapshot
                {
                    Progression = new ProgressionState(),
                    Generators = new List<ProductionGenerator> { generator }
                };

                JsonSaveStore saveStore = new JsonSaveStore(filePath);
                saveStore.Save("profile-1", snapshot);

                GameplaySnapshot loaded = saveStore.Load<GameplaySnapshot>("profile-1");
                Assert.That(loaded.Generators[0].Id, Is.EqualTo("coffee"));
                Assert.That(loaded.Generators[0].IsUnlocked, Is.True);
            }
            finally
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
        }
    }
}
