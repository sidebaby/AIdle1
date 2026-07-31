using System;

namespace CashEngine.Wallet
{
    /// <summary>
    /// An immutable record of one completed wallet mutation.
    /// </summary>
    [Serializable]
    public sealed class Transaction
    {
        /// <summary>Gets the unique transaction identifier.</summary>
        public Guid Id { get; }

        /// <summary>Gets when the transaction was created, in UTC.</summary>
        public DateTime TimestampUtc { get; }

        /// <summary>Gets the currency affected by this transaction.</summary>
        public Currency Currency { get; }

        /// <summary>Gets the positive, currency-normalized amount moved.</summary>
        public decimal Amount { get; }

        /// <summary>Gets the wallet balance after this transaction.</summary>
        public decimal BalanceAfter { get; }

        /// <summary>Gets the gameplay reason for this transaction.</summary>
        public string Reason { get; }

        /// <summary>Gets whether funds were added or removed.</summary>
        public TransactionType Type { get; }

        /// <summary>Gets optional caller-defined context, such as an item id.</summary>
        public string Metadata { get; }

        /// <summary>Gets whether this transaction added funds.</summary>
        public bool IsIncome => Type == TransactionType.Income;

        /// <summary>Gets whether this transaction removed funds.</summary>
        public bool IsExpense => Type == TransactionType.Expense;

        internal Transaction(Currency currency, decimal amount, decimal balanceAfter, TransactionType type, string reason, string metadata)
        {
            Currency = currency;
            Amount = amount;
            BalanceAfter = balanceAfter;
            Type = type;
            Reason = reason;
            Metadata = metadata;
            Id = Guid.NewGuid();
            TimestampUtc = DateTime.UtcNow;
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return string.Format(
                "{0:u} | {1}{2} {3} | {4}",
                TimestampUtc,
                IsIncome ? "+" : "-",
                Amount,
                Currency.Symbol,
                Reason);
        }
    }

    /// <summary>Describes the direction of a wallet transaction.</summary>
    public enum TransactionType
    {
        /// <summary>Funds entered the wallet.</summary>
        Income,

        /// <summary>Funds left the wallet.</summary>
        Expense
    }
}
