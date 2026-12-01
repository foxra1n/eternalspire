using EternalSpire.Data;
using NUnit.Framework;
using UnityEditor;

namespace EternalSpire.Tests
{
    /// <summary>Phase 12: the shop kiosk illustration is wired into the sample database.</summary>
    public sealed class Phase12KioskTests
    {
        private const string DatabasePath = "Assets/EternalSpire/Content/GameDatabase.asset";

        [Test]
        public void KioskSprite_IsWired()
        {
            var db = AssetDatabase.LoadAssetAtPath<GameDatabase>(DatabasePath);
            if (db == null)
                Assert.Ignore("Sample content missing; run EternalSpire/Build Sample Content.");
            Assert.That(db.kioskSprite, Is.Not.Null);
        }
    }
}
