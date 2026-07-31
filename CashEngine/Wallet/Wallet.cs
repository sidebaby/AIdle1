using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using CashEngine.Core;

namespace CashEngine.Wallet
{
    /// <summary>
    /// Owns the balance and recent ledger for one game currency.
    /// Every successful balance mutation creates exactly one <see cref="Transaction"/>.
    /// </summary>
    [Serializable]
    public sealed class Wallet : IService
    {
        private const int DefaultHistoryCapacity = 100;
        private readonly List<Transaction> _history;
        private readonly ReadOnlyCollection<Transaction> _readOnlyHistory;
        private readonly int _historyCapacity;
        private decimal _lifetimeIncome;
        private decimal _lifetimeExpense;

        /// <summary>Gets the currency managed by this wallet.</summary>
        public Currency Currency { get; }

        /// <summary>Gets the current, currency-normalized balance.</summary>
        public decimal Balance { get; private set; }

        /// <summary>Gets the most recent transactions, oldest first.</summary>
        public IReadOnlyList<Transaction> History => _readOnlyHistory;

        /// <summary>Gets the number of transactions currently retained in <see cref="History"/>.</summary>
        public int TransactionCount => _history.Count;

        /// <summary>Gets the configured number of recent transactions retained.</summary>
        public int HistoryCapacity => _historyCapacity;


        /// <summary>Raised after a successful transaction is recorded.</summary>
        [field: NonSerialized]
        public event Action<Transaction> TransactionAdded;

        /// <summary>Raised after a successful mutation changes the balance.</summary>
        [field: NonSerialized]
        public event Action<decimal> BalanceChanged;

        /// <summary>Initializes an empty wallet.</summary>
        /// <param name="currency">The currency the wallet manages.</param>
        /// <param name="initialBalance">The starting balance. It does not create a transaction.</param>
        /// <param name="historyCapacity">The number of most-recent transactions to retain.</param>
        public Wallet(Currency currency, decimal initialBalance = 0m, int historyCapacity = DefaultHistoryCapacity)
        {
            Currency = currency ?? throw new ArgumentNullException(nameof(currency));

            if (historyCapacity < 1)
            {
                throw new ArgumentOutOfRangeException(nameof(historyCapacity), "History capacity must be at least one.");
            }

            Balance = NormalizeNonNegative(initialBalance, nameof(initialBalance));
            _historyCapacity = historyCapacity;
            _history = new List<Transaction>(historyCapacity);
            _readOnlyHistory = _history.AsReadOnly();
        }

        /// <summary>Determines whether a positive amount can be spent without making the balance negative.</summary>
        public bool CanSpend(decimal amount)
        {
            decimal normalizedAmount;
            return TryNormalizePositiveAmount(amount, out normalizedAmount) && normalizedAmount <= Balance;
        }

        /// <summary>Adds funds and records an income transaction.</summary>
        public Transaction Add(decimal amount, string reason, string metadata = "")
        {
            return Apply(amount, TransactionType.Income, reason, metadata);
        }

        /// <summary>Attempts to spend funds and returns <c>false</c> when the wallet has insufficient balance.</summary>
        public bool TrySpend(decimal amount, string reason, out Transaction transaction, string metadata = "")
        {
            decimal normalizedAmount = NormalizePositiveAmount(amount, nameof(amount));
            ValidateReason(reason);

            if (normalizedAmount > Balance)
            {
                transaction = null;
                return false;
            }

            transaction = ApplyNormalized(normalizedAmount, TransactionType.Expense, reason, metadata);
            return true;
        }

        /// <summary>Spends funds and records an expense transaction.</summary>
        /// <exception cref="InvalidOperationException">Thrown when the wallet has insufficient balance.</exception>
        public Transaction Spend(decimal amount, string reason, string metadata = "")
        {
            decimal normalizedAmount = NormalizePositiveAmount(amount, nameof(amount));
            ValidateReason(reason);

            if (normalizedAmount > Balance)
            {
                throw new InvalidOperationException("The wallet does not contain enough funds for this transaction.");
            }

            return ApplyNormalized(normalizedAmount, TransactionType.Expense, reason, metadata);
        }

        /// <summary>Removes retained transaction records without changing the balance or lifetime totals.</summary>
        public void ClearHistory()
        {
            _history.Clear();
        }

        /// <summary>Gets the total income represented by the retained history.</summary>
        public decimal TotalIncome()
        {
            return TotalFor(TransactionType.Income);
        }

        /// <summary>Gets the total expense represented by the retained history.</summary>
        public decimal TotalExpense()
        {
            return TotalFor(TransactionType.Expense);
        }

        /// <summary>Gets all income earned since construction or the last reset.</summary>
        public decimal LifetimeIncome()
        {
            return _lifetimeIncome;
        }

        /// <summary>Gets all expense spent since construction or the last reset.</summary>
        public decimal LifetimeExpense()
        {
            return _lifetimeExpense;
        }

        /// <summary>Gets the most recent transaction, or <c>null</c> if no transaction is retained.</summary>
        public Transaction LastTransaction()
        {
            return _history.Count == 0 ? null : _history[_history.Count - 1];
        }

        /// <summary>Returns the wallet to its empty initial state without raising gameplay events.</summary>
        public void Reset()
        {
            Balance = 0m;
            _lifetimeIncome = 0m;
            _lifetimeExpense = 0m;
            _history.Clear();
        }

        private Transaction Apply(decimal amount, TransactionType type, string reason, string metadata)
        {
            decimal normalizedAmount = NormalizePositiveAmount(amount, nameof(amount));
            ValidateReason(reason);
            return ApplyNormalized(normalizedAmount, type, reason, metadata);
        }

        private Transaction ApplyNormalized(decimal amount, TransactionType type, string reason, string metadata)
        {
            decimal balanceAfter;
            checked
            {
                balanceAfter = type == TransactionType.Income ? Balance + amount : Balance - amount;
            }

            balanceAfter = decimal.Round(balanceAfter, Currency.Precision, MidpointRounding.AwayFromZero);
            Transaction transaction = new Transaction(Currency, amount, balanceAfter, type, reason.Trim(), metadata ?? string.Empty);

            Balance = balanceAfter;
            if (type == TransactionType.Income)
            {
                _lifetimeIncome += amount;
            }
            else
            {
                _lifetimeExpense += amount;
            }

            if (_history.Count == _historyCapacity)
            {
                _history.RemoveAt(0);
            }

            _history.Add(transaction);
            TransactionAdded?.Invoke(transaction);
            BalanceChanged?.Invoke(Balance);
            return transaction;
        }

        private decimal TotalFor(TransactionType type)
        {
            decimal total = 0m;
            foreach (Transaction transaction in _history)
            {
                if (transaction.Type == type)
                {
                    total += transaction.Amount;
                }
            }

            return total;
        }

        private decimal NormalizePositiveAmount(decimal amount, string parameterName)
        {
            decimal normalizedAmount;
            if (!TryNormalizePositiveAmount(amount, out normalizedAmount))
            {
                throw new ArgumentOutOfRangeException(parameterName, "Amount must remain positive after currency rounding.");
            }

            return normalizedAmount;
        }

        private decimal NormalizeNonNegative(decimal amount, string parameterName)
        {
            decimal normalizedAmount = decimal.Round(amount, Currency.Precision, MidpointRounding.AwayFromZero);
            if (normalizedAmount < 0m)
            {
                throw new ArgumentOutOfRangeException(parameterName, "Balance cannot be negative.");
            }

            return normalizedAmount;
        }

        private bool TryNormalizePositiveAmount(decimal amount, out decimal normalizedAmount)
        {
            normalizedAmount = decimal.Round(amount, Currency.Precision, MidpointRounding.AwayFromZero);
            return normalizedAmount > 0m;
        }

        private static void ValidateReason(string reason)
        {
            if (string.IsNullOrWhiteSpace(reason))
            {
                throw new ArgumentException("A transaction reason is required.", nameof(reason));
            }
        }
    }
}
