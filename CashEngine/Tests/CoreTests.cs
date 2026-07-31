using System;
using System.Collections.Generic;
using NUnit.Framework;
using NUnit.Framework.Legacy;

namespace CashEngine.Core.Tests
{
    public sealed class CoreTests
    {
        [Test]
        public void EventBus_PublishesInSubscriptionOrderAndIgnoresDuplicateHandlers()
        {
            EventBus eventBus = new EventBus();
            List<string> received = new List<string>();
            Action<TestEvent> firstHandler = eventData => received.Add("first:" + eventData.Value);
            Action<TestEvent> secondHandler = eventData => received.Add("second:" + eventData.Value);

            eventBus.Subscribe(firstHandler);
            eventBus.Subscribe(firstHandler);
            eventBus.Subscribe(secondHandler);
            eventBus.Publish(new TestEvent("income"));

            CollectionAssert.AreEqual(
                new[] { "first:income", "second:income" },
                received);
        }

        [Test]
        public void EventBus_UsesASnapshotWhenHandlersChangeDuringDispatch()
        {
            EventBus eventBus = new EventBus();
            List<string> received = new List<string>();
            Action<TestEvent> secondHandler = eventData => received.Add("second");
            Action<TestEvent> firstHandler = eventData =>
            {
                received.Add("first");
                eventBus.Unsubscribe(secondHandler);
            };

            eventBus.Subscribe(firstHandler);
            eventBus.Subscribe(secondHandler);
            eventBus.Publish(new TestEvent("first-publication"));
            eventBus.Publish(new TestEvent("second-publication"));

            CollectionAssert.AreEqual(
                new[] { "first", "second", "first" },
                received);
        }

        [Test]
        public void ServiceRegistry_RequiresExplicitReplacementAndReportsMissingServices()
        {
            ServiceRegistry services = new ServiceRegistry();
            TestService initialService = new TestService("initial");
            TestService replacementService = new TestService("replacement");

            services.Register(initialService);

            Assert.That(services.Get<TestService>(), Is.SameAs(initialService));
            Assert.That(() => services.Register(new TestService("duplicate")), Throws.TypeOf<InvalidOperationException>());
            Assert.That(() => services.Get<AnotherTestService>(), Throws.TypeOf<InvalidOperationException>());

            services.Replace(replacementService);

            Assert.That(services.Get<TestService>(), Is.SameAs(replacementService));
            Assert.That(services.Unregister<TestService>(), Is.True);
            Assert.That(services.TryGet<TestService>(out TestService service), Is.False);
            Assert.That(service, Is.Null);
        }

        [Test]
        public void TickManager_UsesASnapshotAndRejectsNegativeDeltaTime()
        {
            TickManager tickManager = new TickManager();
            List<string> calls = new List<string>();
            Action<float> secondHandler = deltaTime => calls.Add("second");
            Action<float> firstHandler = deltaTime =>
            {
                calls.Add("first");
                tickManager.Unsubscribe(secondHandler);
            };

            tickManager.Subscribe(firstHandler);
            tickManager.Subscribe(secondHandler);
            tickManager.Tick(0.25f);
            tickManager.Tick(0.25f);

            CollectionAssert.AreEqual(new[] { "first", "second", "first" }, calls);
            Assert.That(() => tickManager.Tick(-0.01f), Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(() => tickManager.Tick(float.NaN), Throws.TypeOf<ArgumentOutOfRangeException>());
            Assert.That(() => tickManager.Tick(float.PositiveInfinity), Throws.TypeOf<ArgumentOutOfRangeException>());
        }

        [Test]
        public void Bootstrap_InitializesInOrderAndShutsDownInReverseOrder()
        {
            List<string> calls = new List<string>();
            Bootstrap bootstrap = new Bootstrap();
            RecordingModule first = new RecordingModule("First", calls);
            RecordingModule second = new RecordingModule("Second", calls);

            bootstrap.Initialize(first, second);
            bootstrap.Shutdown();

            CollectionAssert.AreEqual(
                new[] { "initialize:First", "initialize:Second", "shutdown:Second", "shutdown:First" },
                calls);
            Assert.That(bootstrap.IsInitialized, Is.False);
            Assert.That(bootstrap.Services.Get<EventBus>(), Is.Not.Null);
            Assert.That(bootstrap.Services.Get<TickManager>(), Is.Not.Null);
        }

        [Test]
        public void Bootstrap_FailedInitializationShutsDownPreviouslyInitializedModules()
        {
            List<string> calls = new List<string>();
            Bootstrap bootstrap = new Bootstrap();
            RecordingModule first = new RecordingModule("First", calls);
            RecordingModule failing = new RecordingModule("Failing", calls, shouldFailInitialization: true);

            Assert.That(() => bootstrap.Initialize(first, failing), Throws.TypeOf<InvalidOperationException>());

            CollectionAssert.AreEqual(new[] { "initialize:First", "initialize:Failing", "shutdown:First" }, calls);
            Assert.That(bootstrap.IsInitialized, Is.False);
        }

        private sealed class TestEvent : IEvent
        {
            public TestEvent(string value)
            {
                Value = value;
            }

            public string Value { get; }
        }

        private sealed class TestService : IService
        {
            public TestService(string name)
            {
                Name = name;
            }

            public string Name { get; }
        }

        private sealed class AnotherTestService : IService
        {
        }

        private sealed class RecordingModule : IModule
        {
            private readonly List<string> _calls;
            private readonly bool _shouldFailInitialization;

            public RecordingModule(string name, List<string> calls, bool shouldFailInitialization = false)
            {
                Name = name;
                _calls = calls;
                _shouldFailInitialization = shouldFailInitialization;
            }

            public string Name { get; }

            public void Initialize(ServiceRegistry services)
            {
                Assert.That(services.Get<EventBus>(), Is.Not.Null);
                _calls.Add("initialize:" + Name);

                if (_shouldFailInitialization)
                {
                    throw new InvalidOperationException("Initialization failed.");
                }
            }

            public void Shutdown()
            {
                _calls.Add("shutdown:" + Name);
            }
        }
    }
}
