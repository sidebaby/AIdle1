using CashEngine.Gameplay;
using NUnit.Framework;
using WalletNamespace = CashEngine.Wallet;

namespace CashEngine.Tests
{
    public sealed class ManagerTests
    {
        [Test]
        public void ManagerManager_PurchasesManagerAndBoostsProduction()
        {
            ProgressionState progression = new ProgressionState();
            WalletNamespace.Wallet wallet = new WalletNamespace.Wallet(WalletNamespace.Currency.Coins, 10m);
            ProductionManager productionManager = new ProductionManager();
            ProductionGenerator generator = new ProductionGenerator("coffee", "Coffee", WalletNamespace.Currency.Coins, 1m);
            productionManager.Register(generator);

            ManagerManager managerManager = new ManagerManager();
            ManagerDefinition manager = new ManagerDefinition(
                "coffee-manager",
                "Coffee Manager",
                "Automates coffee production and boosts output",
                WalletNamespace.Currency.Coins,
                5m,
                "coffee",
                2m);

            managerManager.Register(manager);

            Assert.That(managerManager.TryPurchase("coffee-manager", new ManagerContext(progression, wallet, productionManager)), Is.True);
            Assert.That(generator.IsUnlocked, Is.True);
            Assert.That(generator.Multiplier, Is.EqualTo(2m));
            Assert.That(wallet.Balance, Is.EqualTo(5m));
            Assert.That(managerManager.IsPurchased("coffee-manager"), Is.True);
        }
    }
}
