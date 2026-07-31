using System;
using System.IO;
using CashEngine.Gameplay;
using CashEngine.Save;
using NUnit.Framework;
using WalletNamespace = CashEngine.Wallet;

namespace CashEngine.Tests
{
    public sealed class ShopTests
    {
        [Test]
        public void ShopManager_PurchasesItemsAndAppliesEffects()
        {
            WalletNamespace.Wallet wallet = new WalletNamespace.Wallet(WalletNamespace.Currency.Coins, 10m);
            ProgressionState progression = new ProgressionState();
            ProductionManager productionManager = new ProductionManager();
            ProductionGenerator generator = new ProductionGenerator("coffee", "Coffee", WalletNamespace.Currency.Coins, 1m);
            generator.Unlock();
            productionManager.Register(generator);

            ShopManager shopManager = new ShopManager();
            ShopItemDefinition item = new ShopItemDefinition(
                "coffee-booster",
                "Coffee Booster",
                "Doubles coffee output",
                WalletNamespace.Currency.Coins,
                5m,
                new ShopProductionMultiplierEffect("coffee", 2m),
                new ShopProgressionRewardEffect("shop-level", 1m));

            shopManager.Register(item);

            Assert.That(shopManager.TryPurchase("coffee-booster", new ShopContext(progression, wallet, productionManager)), Is.True);
            Assert.That(generator.Multiplier, Is.EqualTo(2m));
            Assert.That(wallet.Balance, Is.EqualTo(5m));
            Assert.That(progression.GetLevel("shop-level"), Is.EqualTo(1m));
            Assert.That(shopManager.IsPurchased("coffee-booster"), Is.True);
        }

        [Test]
        public void GameplaySnapshot_PersistsShopPurchaseState()
        {
            string filePath = Path.Combine(Path.GetTempPath(), "cashengine-shop-test-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                ShopManager shopManager = new ShopManager();
                ShopItemDefinition item = new ShopItemDefinition("coffee-booster", "Coffee Booster", "Doubles coffee output", WalletNamespace.Currency.Coins, 3m);
                shopManager.Register(item);

                WalletNamespace.Wallet wallet = new WalletNamespace.Wallet(WalletNamespace.Currency.Coins, 5m);
                ProgressionState progression = new ProgressionState();
                Assert.That(shopManager.TryPurchase("coffee-booster", new ShopContext(progression, wallet)), Is.True);

                GameplaySnapshot snapshot = new GameplaySnapshot { Shop = shopManager.State };
                JsonSaveStore saveStore = new JsonSaveStore(filePath);
                saveStore.Save("profile-1", snapshot);

                GameplaySnapshot loaded = saveStore.Load<GameplaySnapshot>("profile-1");
                Assert.That(loaded.Shop.PurchasesById["coffee-booster"].IsPurchased, Is.True);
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
