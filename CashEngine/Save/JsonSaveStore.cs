using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace CashEngine.Save
{
    /// <summary>
    /// Persists simple game state snapshots as JSON files for one or more profiles.
    /// </summary>
    public sealed class JsonSaveStore : ISaveStore
    {
        private readonly string _filePath;
        private readonly JsonSerializerOptions _serializerOptions;

        public JsonSaveStore(string filePath)
        {
            if (string.IsNullOrWhiteSpace(filePath))
            {
                throw new ArgumentException("A save path is required.", nameof(filePath));
            }

            _filePath = filePath;
            _serializerOptions = new JsonSerializerOptions
            {
                WriteIndented = true
            };
            _serializerOptions.Converters.Add(new JsonObjectConverter());
        }

        public void Save<TState>(string profileId, TState state)
        {
            if (string.IsNullOrWhiteSpace(profileId))
            {
                throw new ArgumentException("A profile id is required.", nameof(profileId));
            }

            Dictionary<string, JsonElement> snapshot = LoadSnapshot();
            snapshot[profileId] = SerializeValue(state);
            File.WriteAllText(_filePath, JsonSerializer.Serialize(snapshot, _serializerOptions));
        }

        public TState Load<TState>(string profileId)
        {
            if (string.IsNullOrWhiteSpace(profileId))
            {
                throw new ArgumentException("A profile id is required.", nameof(profileId));
            }

            Dictionary<string, JsonElement> snapshot = LoadSnapshot();
            if (!snapshot.TryGetValue(profileId, out JsonElement rawState))
            {
                throw new InvalidOperationException("No save data exists for the requested profile.");
            }

            return JsonSerializer.Deserialize<TState>(rawState.GetRawText(), _serializerOptions) ?? throw new InvalidOperationException("The save data could not be deserialized.");
        }

        public bool HasProfile(string profileId)
        {
            if (string.IsNullOrWhiteSpace(profileId))
            {
                throw new ArgumentException("A profile id is required.", nameof(profileId));
            }

            return LoadSnapshot().ContainsKey(profileId);
        }

        public void Delete(string profileId)
        {
            if (string.IsNullOrWhiteSpace(profileId))
            {
                throw new ArgumentException("A profile id is required.", nameof(profileId));
            }

            Dictionary<string, JsonElement> snapshot = LoadSnapshot();
            if (!snapshot.Remove(profileId))
            {
                return;
            }

            File.WriteAllText(_filePath, JsonSerializer.Serialize(snapshot, _serializerOptions));
        }

        private Dictionary<string, JsonElement> LoadSnapshot()
        {
            if (!File.Exists(_filePath))
            {
                return new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
            }

            string rawJson = File.ReadAllText(_filePath);
            if (string.IsNullOrWhiteSpace(rawJson))
            {
                return new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
            }

            return JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(rawJson, _serializerOptions)
                ?? new Dictionary<string, JsonElement>(StringComparer.OrdinalIgnoreCase);
        }

        private JsonElement SerializeValue<TState>(TState state)
        {
            if (state is null)
            {
                return JsonSerializer.SerializeToElement<object>(null, _serializerOptions);
            }

            return JsonSerializer.SerializeToElement(state, _serializerOptions);
        }
    }
}
