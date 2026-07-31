using System;
using System.Collections.Generic;
using CashEngine.Ads;
using CashEngine.Core;
using WalletNamespace = CashEngine.Wallet;

namespace CashEngine.Gameplay
{
    /// <summary>
    /// Bootstraps the reusable gameplay systems as a single module.
    /// </summary>
    public sealed class GameplayModule : IModule
    {
        public string Name => "Gameplay";

        public void Initialize(ServiceRegistry services)
        {
            if (services == null)
            {
                throw new ArgumentNullException(nameof(services));
            }

            if (!services.TryGet(out WalletNamespace.Wallet wallet))
            {
                services.Register(new WalletNamespace.Wallet(WalletNamespace.Currency.Coins, 0m));
            }

            if (!services.TryGet(out ProgressionState progression))
            {
                services.Register(new ProgressionState());
            }

            if (!services.TryGet(out ProductionManager productionManager))
            {
                services.Register(new ProductionManager());
            }

            if (!services.TryGet(out UpgradeManager upgradeManager))
            {
                services.Register(new UpgradeManager());
            }

            if (!services.TryGet(out UnlockManager unlockManager))
            {
                services.Register(new UnlockManager());
            }

            if (!services.TryGet(out MissionManager missionManager))
            {
                services.Register(new MissionManager());
            }

            if (!services.TryGet(out AchievementManager achievementManager))
            {
                services.Register(new AchievementManager());
            }

            if (!services.TryGet(out DailyRewardManager dailyRewardManager))
            {
                services.Register(new DailyRewardManager());
            }

            if (!services.TryGet(out RewardedAdManager adManager))
            {
                services.Register(new RewardedAdManager());
            }

            if (!services.TryGet(out ShopManager shopManager))
            {
                services.Register(new ShopManager());
            }

            if (!services.TryGet(out PrestigeManager prestigeManager))
            {
                services.Register(new PrestigeManager());
            }

            if (!services.TryGet(out ManagerManager managerManager))
            {
                services.Register(new ManagerManager());
            }
        }

        public void Shutdown()
        {
        }
    }
}
