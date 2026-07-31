using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace CashEngine.Gameplay
{
    /// <summary>
    /// Represents a serializable gameplay snapshot for save integration.
    /// </summary>
    public sealed class GameplaySnapshot
    {
        [JsonInclude]
        public ProgressionState Progression { get; set; } = new ProgressionState();

        [JsonInclude]
        public List<ProductionGenerator> Generators { get; set; } = new List<ProductionGenerator>();

        [JsonInclude]
        public MissionState Missions { get; set; } = new MissionState();

        [JsonInclude]
        public AchievementState Achievements { get; set; } = new AchievementState();

        [JsonInclude]
        public DailyRewardState DailyRewards { get; set; } = new DailyRewardState();

        [JsonInclude]
        public ShopState Shop { get; set; } = new ShopState();

        [JsonInclude]
        public PrestigeState Prestige { get; set; } = new PrestigeState();

        [JsonInclude]
        public ManagerState Managers { get; set; } = new ManagerState();

        [JsonInclude]
        public CosmeticState Cosmetics { get; set; } = new CosmeticState();
    }
}
