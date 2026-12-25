using System.IO;
using System.Runtime.InteropServices;
using AgeOfVillages.View.Updates;
using NUnit.Framework;

namespace AgeOfVillages.View.Tests
{
    /// <summary>
    /// Up to 0.4.0 the game was "age of villages" to Unity, and on a Mac had the id of Unity's template. Whoever updates
    /// from it finds his saves, campaign and settings again. Everything here starts from what 0.4.0 leaves behind.
    /// </summary>
    public class UpdateFrom040Tests
    {
        string dir;

        [SetUp] public void Make() { dir = UpdateTestKit.NewFolder(); }
        [TearDown] public void Clear() { UpdateTestKit.Delete(dir); }

        /// <summary>The folder 0.4.0 filled, and beside it the one Unity gives a game called "Age of Villages": on Linux and some Macs a second one.</summary>
        string LeftBy040(out string unitys)
        {
            string maker = Path.Combine(dir, "DefaultCompany"), old = Path.Combine(maker, "age of villages");
            foreach (var one in new[] { "saves/quicksave.sav", "saves/autosave.sav", "campaign.sav", "logs/match-1.jsonl", "updates/previous/game/AgeOfVillages.x86_64" })
            {
                string file = Path.Combine(old, one);
                Directory.CreateDirectory(Path.GetDirectoryName(file));
                File.WriteAllText(file, "0.4.0: " + one);
            }
            unitys = Path.Combine(maker, "Age of Villages");
            Directory.CreateDirectory(unitys); // Unity makes it before any of our code runs
            return old;
        }

        [Test]
        public void SavesCampaignAndLogsAreStillThere()
        {
            string old = LeftBy040(out string unitys), found = OldNames.Folder(unitys);
            Assert.AreEqual("0.4.0: saves/quicksave.sav", File.ReadAllText(Path.Combine(found, "saves", "quicksave.sav")));
            Assert.AreEqual("0.4.0: campaign.sav", File.ReadAllText(Path.Combine(found, "campaign.sav")));
            // A new save is where 0.4.0 looks too, should a player go back to it.
            File.WriteAllText(Path.Combine(found, "saves", "new.sav"), "new");
            Assert.IsTrue(File.Exists(Path.Combine(old, "saves", "new.sav")));
            Assert.IsNull(OldNames.Folder(null));
            Assert.AreEqual("", OldNames.Folder(""));
        }

        // As the published 0.4.0 wrote them on a Linux machine, with a decimal point in any language, and on a Mac; the values are made up.
        const string Linux = "<unity_prefs version_major=\"1\" version_minor=\"1\">\n"
            + "\t<pref name=\"Screenmanager Fullscreen mode\" type=\"int\">3</pref>\n"
            + "\t<pref name=\"audio.master\" type=\"float\">0.3</pref>\n"
            + "\t<pref name=\"skirmish.banner\" type=\"string\">VG9tICYgSmVycnkncyA8VG93bj4gw6k=</pref>\n"
            + "\t<pref name=\"skirmish.logo\" type=\"string\"></pref>\n"
            + "\t<pref name=\"unity.player_session_count\" type=\"string\">Mw==</pref>\n"
            + "\t<pref name=\"0a1b-2c3d.default.unity.services.authentication.player_id\" type=\"string\">Mw==</pref>\n"
            + "\t<pref name=\"unlock.elf\" type=\"int\">1</pref>\n</unity_prefs>";

        const string Mac = "<?xml version=\"1.0\" encoding=\"UTF-8\"?>\n"
            + "<!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\">\n<plist version=\"1.0\">\n<dict>\n"
            + "\t<key>NSNavPanelExpanded</key>\n\t<true/>\n\t<key>Screenmanager Fullscreen mode</key>\n\t<integer>3</integer>\n"
            + "\t<key>audio.master</key>\n\t<real>0.30000001192092896</real>\n"
            + "\t<key>skirmish.banner</key>\n\t<string>Tom &amp; Jerry's &lt;Town&gt; é</string>\n\t<key>skirmish.logo</key>\n\t<string></string>\n"
            + "\t<key>too.big</key>\n\t<integer>9999999999</integer>\n"
            + "\t<key>unity.services.of-another-project</key>\n\t<string>not ours</string>\n"
            + "\t<key>0a1b-2c3d.default.unity.services.authentication.session_token</key>\n\t<string>the sign-in 0.3.0 left</string>\n\t<key>unlock.elf</key>\n\t<integer>1</integer>\n</dict>\n</plist>\n";

        [TestCase(GameSystem.Linux), TestCase(GameSystem.Mac)]
        public void EverySettingIsReadWithItsKindAndNothingOfUnitys(GameSystem system)
        {
            var all = OldNames.Settings(system == GameSystem.Mac ? Mac : Linux);
            Assert.AreEqual(0.3f, all["audio.master"]);
            Assert.AreEqual("Tom & Jerry's <Town> é", all["skirmish.banner"]);
            Assert.AreEqual("", all["skirmish.logo"]);
            Assert.AreEqual(1, all["unlock.elf"]);
            Assert.AreEqual(4, all.Count, "Unity's own and what is no setting stay behind: " + string.Join(", ", all.Keys));
        }

        [Test]
        public void ANewPlayerHasNoOldSettings()
        {
            Assert.AreEqual(0, OldNames.Settings("").Count);
            Assert.AreEqual(0, OldNames.Settings("<plist version=\"1.0\"><dict/></plist>").Count);
            Assert.AreEqual("", OldNames.SettingsText(GameSystem.Linux, dir));
        }

        [Test]
        public void TheLinuxFileOf040IsFoundBesideItsSaves()
        {
            string old = LeftBy040(out string unitys);
            File.WriteAllText(Path.Combine(unitys, "prefs"), "<unity_prefs version_major=\"1\" version_minor=\"1\"></unity_prefs>"); // the new game's own, which is another file on Linux only
            File.WriteAllText(Path.Combine(old, "prefs"), Linux);
            Assert.AreEqual(4, OldNames.Settings(OldNames.SettingsText(GameSystem.Linux, OldNames.Folder(unitys))).Count);
        }

        /// <summary>The real tool of macOS, on a settings file in the test's own folder.</summary>
        [Test]
        public void MacOSItselfGivesTheSettings()
        {
            if (!RuntimeInformation.IsOSPlatform(OSPlatform.OSX)) Assert.Ignore("needs a Mac");
            string file = Path.Combine(dir, "settings.plist");
            File.WriteAllText(file, Mac);
            var all = OldNames.Settings(OldNames.SettingsText(GameSystem.Mac, null, file));
            Assert.AreEqual(4, all.Count);
            Assert.AreEqual("Tom & Jerry's <Town> é", all["skirmish.banner"]); // in Unity's Mono the accent was lost
            Assert.AreEqual(0, OldNames.Settings(OldNames.SettingsText(GameSystem.Mac, null, "test.aov.nobody-has-this")).Count);
        }
    }
}
