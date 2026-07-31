using System;
using System.IO;
using CashEngine.Gameplay;
using CashEngine.Save;
using NUnit.Framework;
using WalletNamespace = CashEngine.Wallet;

namespace CashEngine.Tests
{
    public sealed class PrestigeTests
    {
        [Test]
        public void PrestigeManager_ResetsProgressAndAppliesPermanentBoost()
        {
            WalletNamespace.Wallet wallet = new WalletNamespace.Wallet(WalletNamespace.Currency.Coins, 120m);
            ProgressionState progression = new ProgressionState();
            ProductionManager productionManager = new ProductionManager();
            ProductionGenerator generator = new ProductionGenerator("coffee", "Coffee", WalletNamespace.Currency.Coins, 1m);
            generator.Unlock();
            productionManager.Register(generator);

            PrestigeManager prestigeManager = new PrestigeManager();
            PrestigeDefinition definition = new PrestigeDefinition(
                "basic-prestige",
                "Basic Prestige",
                "Resets your current wealth in exchange for a permanent multiplier",
                100m,
                0.1m);

            prestigeManager.Register(definition);

            Assert.That(prestigeManager.TryPrestige("basic-prestige", new PrestigeContext(progression, wallet, productionManager)), Is.True);
            Assert.That(wallet.Balance, Is.EqualTo(0m));
            Assert.That(progression.GetLevel("prestige"), Is.EqualTo(1m));
            Assert.That(generator.Multiplier, Is.EqualTo(1.1m));
        }

        [Test]
        public void GameplaySnapshot_PersistsPrestigeState()
        {
            string filePath = Path.Combine(Path.GetTempPath(), "cashengine-prestige-test-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                PrestigeManager prestigeManager = new PrestigeManager();
                prestigeManager.Register(new PrestigeDefinition("basic-prestige", "Basic Prestige", "", 50m, 0.1m));

                WalletNamespace.Wallet wallet = new WalletNamespace.Wallet(WalletNamespace.Currency.Coins, 60m);
                ProgressionState progression = new ProgressionState();
                Assert.That(prestigeManager.TryPrestige("basic-prestige", new PrestigeContext(progression, wallet)), Is.True);

                GameplaySnapshot snapshot = new GameplaySnapshot { Prestige = prestigeManager.State };
                JsonSaveStore saveStore = new JsonSaveStore(filePath);
                saveStore.Save("profile-1", snapshot);

                GameplaySnapshot loaded = saveStore.Load<GameplaySnapshot>("profile-1");
                Assert.That(loaded.Prestige.TotalPrestiges, Is.EqualTo(1m));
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
