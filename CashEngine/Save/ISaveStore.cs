using System;

namespace CashEngine.Save
{
    /// <summary>
    /// Defines a lightweight persistence contract for game profiles and state snapshots.
    /// </summary>
    public interface ISaveStore
    {
        /// <summary>Saves a state snapshot for the supplied profile identifier.</summary>
        void Save<TState>(string profileId, TState state);

        /// <summary>Loads the state snapshot for the supplied profile identifier.</summary>
        TState Load<TState>(string profileId);

        /// <summary>Determines whether a profile already has stored data.</summary>
        bool HasProfile(string profileId);

        /// <summary>Deletes any stored data for the supplied profile identifier.</summary>
        void Delete(string profileId);
    }
}
