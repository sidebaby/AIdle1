using System;
using NUnit.Framework;

namespace CashEngine.Wallet.Tests
{
    public sealed class WalletTests
    {
        [Test]
        public void Add_RecordsIncomeUpdatesBalanceAndRaisesEvents()
        {
            Wallet wallet = new Wallet(Currency.Coins);
            Transaction added = null;
            decimal changedBalance = -1m;
            wallet.TransactionAdded += transaction => added = transaction;
            wallet.BalanceChanged += balance => changedBalance = balance;

            Transaction transaction = wallet.Add(25m, "IdleIncome", "generator-1");

            Assert.That(wallet.Balance, Is.EqualTo(25m));
            Assert.That(wallet.LifetimeIncome(), Is.EqualTo(25m));
            Assert.That(wallet.History, Has.Count.EqualTo(1));
            Assert.That(added, Is.SameAs(transaction));
            Assert.That(changedBalance, Is.EqualTo(25m));
            Assert.That(transaction.IsIncome, Is.True);
            Assert.That(transaction.BalanceAfter, Is.EqualTo(25m));
        }

        [Test]
        public void TrySpend_InsufficientFundsDoesNotMutateWallet()
        {
            Wallet wallet = new Wallet(Currency.Coins, 5m);

            bool spent = wallet.TrySpend(6m, "ShopPurchase", out Transaction transaction);

            Assert.That(spent, Is.False);
            Assert.That(transaction, Is.Null);
            Assert.That(wallet.Balance, Is.EqualTo(5m));
            Assert.That(wallet.TransactionCount, Is.Zero);
        }

        [Test]
        public void Spend_RecordsExpenseAndTracksLifetimeTotal()
        {
            Wallet wallet = new Wallet(Currency.Coins, 10m);

            Transaction transaction = wallet.Spend(4m, "ShopPurchase");

            Assert.That(wallet.Balance, Is.EqualTo(6m));
            Assert.That(wallet.LifetimeExpense(), Is.EqualTo(4m));
            Assert.That(wallet.TotalExpense(), Is.EqualTo(4m));
            Assert.That(transaction.IsExpense, Is.True);
        }

        [Test]
        public void HistoryCapacity_RetainsRecentTransactionsWhileLifetimeTotalsRemainAccurate()
        {
            Wallet wallet = new Wallet(Currency.Coins, historyCapacity: 2);
            wallet.Add(1m, "First");
            wallet.Add(2m, "Second");
            wallet.Add(3m, "Third");

            Assert.That(wallet.History, Has.Count.EqualTo(2));
            Assert.That(wallet.History[0].Reason, Is.EqualTo("Second"));
            Assert.That(wallet.TotalIncome(), Is.EqualTo(5m));
            Assert.That(wallet.LifetimeIncome(), Is.EqualTo(6m));
        }

        [Test]
        public void Operations_RejectInvalidAmountsAndReasons()
        {
            Wallet wallet = new Wallet(Currency.Coins);

            Assert.That(() => wallet.Add(0m, "Income"), Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(() => wallet.Add(1m, " "), Throws.TypeOf<ArgumentException>());
            Assert.That(() => new Wallet(Currency.Coins, -1m), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void FractionalAmounts_AreNormalizedUsingCurrencyPrecision()
        {
            Currency credits = new Currency("CREDITS", "Credits", "C", 2);
            Wallet wallet = new Wallet(credits);

            Transaction transaction = wallet.Add(1.235m, "Reward");

            Assert.That(transaction.Amount, Is.EqualTo(1.24m));
            Assert.That(wallet.Balance, Is.EqualTo(1.24m));
        }
    }
}
