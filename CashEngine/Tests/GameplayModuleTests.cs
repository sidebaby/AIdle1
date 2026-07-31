using CashEngine.Core;
using CashEngine.Gameplay;
using NUnit.Framework;

namespace CashEngine.Tests
{
    public sealed class GameplayModuleTests
    {
        [Test]
        public void GameplayModule_RegistersCoreGameplayServices()
        {
            Bootstrap bootstrap = new Bootstrap();
            GameplayModule module = new GameplayModule();

            bootstrap.Initialize(module);

            Assert.That(bootstrap.Services.Get<ProgressionState>(), Is.Not.Null);
            Assert.That(bootstrap.Services.Get<ProductionManager>(), Is.Not.Null);
            Assert.That(bootstrap.Services.Get<UpgradeManager>(), Is.Not.Null);
            Assert.That(bootstrap.Services.Get<ShopManager>(), Is.Not.Null);
            Assert.That(bootstrap.Services.Get<PrestigeManager>(), Is.Not.Null);
            Assert.That(bootstrap.Services.Get<ManagerManager>(), Is.Not.Null);

            bootstrap.Shutdown();
        }
    }
}
