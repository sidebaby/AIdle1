using CashEngine.Gameplay;
using NUnit.Framework;
using WalletNamespace = CashEngine.Wallet;

namespace CashEngine.Tests
{
    public sealed class CosmeticTests
    {
        [Test]
        public void CosmeticManager_UnlocksWhenRequirementsAreMet()
        {
            ProgressionState progression = new ProgressionState();
            progression.SetLevel("mastery", 2m);
            WalletNamespace.Wallet wallet = new WalletNamespace.Wallet(WalletNamespace.Currency.Coins, 5m);

            CosmeticManager cosmeticManager = new CosmeticManager();
            cosmeticManager.Register(new CosmeticDefinition("gold-theme", "Gold Theme", "A premium cosmetic", "mastery", 2m, 3m));

            Assert.That(cosmeticManager.TryUnlock("gold-theme", progression, wallet), Is.True);
            Assert.That(cosmeticManager.IsUnlocked("gold-theme"), Is.True);
            Assert.That(wallet.Balance, Is.EqualTo(2m));
        }
    }
}
