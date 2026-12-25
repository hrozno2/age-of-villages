using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace AgeOfVillages.View.Tests
{
    public class OldSettingsTest
    {
        [Test]
        public void TheSettingsOfAnOlderVersionNeverReplaceWhatWasSetSince()
        {
            var keys = new[] { OldSettings.CopiedKey, "test.old.flag", "test.old.sound", "test.old.muted" };
            using (new KeptPrefs(keys))
            {
                foreach (var k in keys) PlayerPrefs.DeleteKey(k);
                PlayerPrefs.SetString("test.old.flag", "Set since");
                OldSettings.Copy(new Dictionary<string, object> { { "test.old.flag", "From before" }, { "test.old.sound", 0.4f }, { "test.old.muted", 1 } });
                Assert.AreEqual("Set since", PlayerPrefs.GetString("test.old.flag"));
                Assert.AreEqual(0.4f, PlayerPrefs.GetFloat("test.old.sound"));
                Assert.AreEqual(1, PlayerPrefs.GetInt("test.old.muted"));
                Assert.IsTrue(PlayerPrefs.HasKey(OldSettings.CopiedKey), "once only");
            }
        }
    }
}
