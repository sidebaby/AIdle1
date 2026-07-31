using System;
using System.Collections.Generic;
using System.IO;
using CashEngine.Save;
using NUnit.Framework;

namespace CashEngine.Tests
{
    public sealed class SaveTests
    {
        [Test]
        public void JsonSaveStore_PersistsAndLoadsState()
        {
            string filePath = Path.Combine(Path.GetTempPath(), "cashengine-save-test-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                JsonSaveStore store = new JsonSaveStore(filePath);
                Dictionary<string, object> state = new Dictionary<string, object>
                {
                    ["balance"] = 42m,
                    ["activeMission"] = "intro"
                };

                store.Save("profile-1", state);
                Assert.That(store.HasProfile("profile-1"), Is.True);

                Dictionary<string, object> loaded = store.Load<Dictionary<string, object>>("profile-1");

                Assert.That(loaded["balance"], Is.EqualTo(42m));
                Assert.That(loaded["activeMission"], Is.EqualTo("intro"));
                Assert.That(File.Exists(filePath), Is.True);

                store.Delete("profile-1");
                Assert.That(store.HasProfile("profile-1"), Is.False);
            }
            finally
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
        }

        [Test]
        public void SaveStore_ThrowsForMissingProfile()
        {
            string filePath = Path.Combine(Path.GetTempPath(), "cashengine-save-test-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                JsonSaveStore store = new JsonSaveStore(filePath);
                Assert.That(() => store.Load<Dictionary<string, object>>("missing"), Throws.TypeOf<InvalidOperationException>());
            }
            finally
            {
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
        }
    }
}
