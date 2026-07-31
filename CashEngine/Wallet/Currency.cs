using System;

namespace CashEngine.Wallet
{
    /// <summary>
    /// Represents a currency used by a <see cref="Wallet"/>.
    /// </summary>
    [Serializable]
    public sealed class Currency : IEquatable<Currency>
    {
        /// <summary>Gets the stable, case-insensitive currency identifier.</summary>
        public string Id { get; }

        /// <summary>Gets the player-facing currency name.</summary>
        public string DisplayName { get; }

        /// <summary>Gets the optional display symbol.</summary>
        public string Symbol { get; }

        /// <summary>Gets the number of fractional digits supported by this currency.</summary>
        public int Precision { get; }

        /// <summary>Initializes a currency definition.</summary>
        public Currency(string id, string displayName, string symbol, int precision = 0)
        {
            if (string.IsNullOrWhiteSpace(id))
            {
                throw new ArgumentException("A currency id is required.", nameof(id));
            }

            if (string.IsNullOrWhiteSpace(displayName))
            {
                throw new ArgumentException("A display name is required.", nameof(displayName));
            }

            if (precision < 0 || precision > 28)
            {
                throw new ArgumentOutOfRangeException(nameof(precision), "Currency precision must be between 0 and 28.");
            }

            Id = id.Trim();
            DisplayName = displayName.Trim();
            Symbol = symbol ?? string.Empty;
            Precision = precision;
        }

        /// <inheritdoc />
        public bool Equals(Currency other)
        {
            return !ReferenceEquals(other, null)
                && (ReferenceEquals(this, other)
                    || string.Equals(Id, other.Id, StringComparison.OrdinalIgnoreCase));
        }

        /// <inheritdoc />
        public override bool Equals(object obj)
        {
            return Equals(obj as Currency);
        }

        /// <inheritdoc />
        public override int GetHashCode()
        {
            return StringComparer.OrdinalIgnoreCase.GetHashCode(Id);
        }

        /// <inheritdoc />
        public override string ToString()
        {
            return string.IsNullOrEmpty(Symbol) ? DisplayName : DisplayName + " (" + Symbol + ")";
        }

        /// <summary>Compares two currencies by identifier.</summary>
        public static bool operator ==(Currency left, Currency right)
        {
            return Equals(left, right);
        }

        /// <summary>Compares two currencies by identifier.</summary>
        public static bool operator !=(Currency left, Currency right)
        {
            return !Equals(left, right);
        }

        /// <summary>Gets the default soft currency.</summary>
        public static readonly Currency Coins = new Currency("COINS", "Coins", "$");

        /// <summary>Gets the default premium currency.</summary>
        public static readonly Currency Gems = new Currency("GEMS", "Gems", "♦");
    }
}
