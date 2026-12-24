using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>The audiologs: every campaign moment has its recording, they play, pause, go on into a match, and end.</summary>
    public class AudiologTest
    {
        static readonly string[] Nations = { "compact", "saints", "kin", "dominion" };
        KeptPrefs kept;

        [SetUp] public void SetUp() { kept = new KeptPrefs(); Audiologs.Restore(new[] { "", "" }); }

        [TearDown]
        public void TearDown()
        {
            AudiologPlayer.ForceAuto = null;
            if (AudiologPlayer.Instance != null) Object.DestroyImmediate(AudiologPlayer.Instance.gameObject);
            kept.Dispose(); // last: the player may still write what it heard
        }

        [Test]
        public void EveryMomentHasARecordingWithASpeakerAndWords()
        {
            var logs = Audiologs.Load();
            var want = new List<string> { "final", "story.elves", "story.hags", "story.glacians", "story.pact", "story.truth", "story.banner", "end.openHand", "end.ironRoad", "end.longTable", "end.dread", "end.fallen" };
            foreach (var n in Nations) { want.Add(n); want.Add("sworn." + n); want.Add("taken." + n); }
            foreach (var id in want) Assert.IsNotNull(logs.Get(id), id);
            var defs = CampaignDefs.Parse(Resources.Load<TextAsset>("campaign").text);
            var ids = new HashSet<string>();
            int open = 0;
            foreach (var l in logs.All)
            {
                Assert.IsTrue(ids.Add(l.id), "twice: " + l.id);
                Assert.IsNotNull(logs.Who(l), l.id + " has no speaker");
                Assert.IsNotEmpty(l.title, l.id); Assert.IsNotEmpty(l.place, l.id);
                if (l.id.StartsWith("find.")) Assert.IsTrue(defs.Territories.Exists(t => t.Id == l.id.Substring(5)), l.id + " names no region");
                Assert.That(logs.TimesOf(l, null).length, Is.InRange(15f, 45f), l.id + " runs too short or too long");
                foreach (var c in Audiologs.Captions(l.text)) Assert.LessOrEqual(c.Length, 170, l.id + ": a caption too long for the strip: " + c);
                Assert.AreEqual(l.text, string.Join(" ", Audiologs.Captions(l.text)), l.id + " loses words");
                if (l.open) open++;
            }
            Assert.GreaterOrEqual(open, 10, "enough to hear before the campaign");
        }

        [Test]
        public void TheFirstRecordingOfferedHasAVoice()
        {
            var logs = Audiologs.Load();
            foreach (var l in logs.All) Assert.AreEqual(Audiologs.Voice(l) != null, logs.HasVoice(l), l.id + ": a voice in Resources/Audiologs and its times in audiolog-times.json go together");
            Assert.IsTrue(logs.HasVoice(logs.Next(null)), "a new player hears the first one offered");
        }

        [UnityTest, Timeout(150000)]
        public IEnumerator ARecordingPlaysPausesGoesOnIntoAMatchAndEnds()
        {
            SceneManager.LoadScene("MainMenu");
            for (int i = 0; i < 10; i++) yield return null;
            var p = AudiologPlayer.Ensure();
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.IsNotNull(p.Strip, "the menu shows the machine");
            Assert.IsNull(p.Current, "nothing starts by itself in a batch run");
            p.Toggle();
            Assert.IsTrue(p.Running);
            string id = p.Current.id, first = p.Caption;
            yield return new WaitForSecondsRealtime(1f);
            Assert.Greater(p.At, 0.5f);
            p.Toggle();
            float at = p.At;
            yield return new WaitForSecondsRealtime(0.4f);
            Assert.AreEqual(at, p.At, 0.001f, "paused");
            Assert.AreEqual(DisplayStyle.None, p.Strip.Box.Q("audiolog-next").resolvedStyle.display, "no Next while it is the only one with a voice");
            p.Toggle();
            yield return Shot("audiolog-menu");
            var menu = Object.FindAnyObjectByType<MainMenu>();
            menu.ShowMaps();
            yield return new WaitForSecondsRealtime(0.4f);
            yield return Shot("audiolog-skirmish");

            SceneManager.LoadScene("Match");
            for (int i = 0; i < 20; i++) yield return null;
            yield return new WaitForSecondsRealtime(0.6f);
            Assert.IsNotNull(Object.FindAnyObjectByType<HudController>(), "in the match");
            Assert.AreEqual(id, p.Current.id, "the same recording goes on");
            Assert.Greater(p.At, at, "from where it was");
            Assert.AreEqual(DisplayStyle.Flex, p.Strip.Box.resolvedStyle.display, "with its strip over the match");
            yield return Shot("audiolog-match");
            p.Stop();
            yield return null;
            Assert.AreEqual(DisplayStyle.None, p.Strip.Box.resolvedStyle.display, "closed is gone");
            Assert.IsNotEmpty(first);
        }

        [Test]
        public void AFoundRecordingWaitsItsTurnAndTheUnheardComeFirst()
        {
            var logs = Audiologs.Load();
            var p = AudiologPlayer.Ensure();
            Assert.IsFalse(logs.Found(logs.Get("story.hags")), "not before its moment");
            p.Find("story.hags");
            Assert.AreEqual("story.hags", p.Current.id);
            Assert.IsTrue(p.Paused, "with no voice it waits to be read");
            Assert.IsTrue(logs.Found(logs.Get("story.hags")));
            Audiologs.MarkFound(logs.Get("story.glacians"));
            Audiologs.MarkHeard(logs.Get("grusha"));
            Assert.AreEqual("story.glacians", logs.Next(null).id, "the first one not heard yet");
        }

        // The interface at two sizes: the machine stays on the screen and its words stay inside it, for the longest
        // caption there is. With AOV_TEXT_SHOTS=<folder> a picture of each is written there.
        static IEnumerator Shot(string name)
        {
            var p = AudiologPlayer.Instance;
            string longest = "";
            foreach (var l in Audiologs.Load().All) foreach (var c in Audiologs.Captions(l.text)) if (c.Length > longest.Length) longest = c;
            var settings = (Object.FindAnyObjectByType<HudController>() is HudController h ? h.GetComponent<UIDocument>() : Object.FindAnyObjectByType<MainMenu>().GetComponent<UIDocument>()).panelSettings;
            string folder = System.Environment.GetEnvironmentVariable("AOV_TEXT_SHOTS");
            foreach (var size in new[] { new Vector2Int(1366, 768), new Vector2Int(1920, 1080) })
            {
                var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
                settings.targetTexture = rt;
                settings.clearColor = true;
                settings.colorClearValue = new Color(0.1f, 0.07f, 0.05f, 1f);
                for (int f = 0; f < 12; f++) yield return null;
                yield return new WaitForSecondsRealtime(0.4f);
                string at = name + " " + size;
                var box = p.Strip.Box; // a new one when the screen changed
                var words = box.Q<Label>("audiolog-words");
                var screen = box.panel.visualTree.worldBound;
                Assert.IsTrue(box.worldBound.xMin >= screen.xMin - 1f && box.worldBound.xMax <= screen.xMax + 1f && box.worldBound.yMin >= screen.yMin - 1f && box.worldBound.yMax <= screen.yMax + 1f, at + ": off the screen " + box.worldBound);
                var fits = words.MeasureTextSize(longest, words.contentRect.width, VisualElement.MeasureMode.Exactly, 0f, VisualElement.MeasureMode.Undefined);
                float room = box.style.position.value == Position.Absolute ? float.MaxValue : box.worldBound.yMax - words.worldBound.yMin;
                Assert.LessOrEqual(fits.y, room + 1f, at + ": the longest caption needs " + fits.y + " px, there are " + room + " at width " + words.contentRect.width);
                if (!string.IsNullOrEmpty(folder))
                {
                    Directory.CreateDirectory(folder);
                    var prev = RenderTexture.active;
                    RenderTexture.active = rt;
                    var t = new Texture2D(size.x, size.y, TextureFormat.RGB24, false);
                    t.ReadPixels(new Rect(0, 0, size.x, size.y), 0, 0);
                    RenderTexture.active = prev;
                    File.WriteAllBytes(Path.Combine(folder, name + "-" + size.x + ".png"), t.EncodeToPNG());
                    Object.Destroy(t);
                }
                settings.targetTexture = null;
                settings.clearColor = false;
                yield return null;
                rt.Release(); Object.Destroy(rt);
            }
        }
    }
}
