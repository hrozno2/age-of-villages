using System.Collections;
using System.IO;
using AgeOfVillages.Sim.Campaign;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    /// <summary>The tour of the campaign: it comes once with a new campaign, lights something real at every stop, can be left, changes nothing and never touches a save.</summary>
    public class CampaignTourTest
    {
        const string Key = "campaign.tour";
        MainMenu menu;
        VisualElement root;

        [SetUp] public void Fresh() { TrainingProgress.Prefix = "test.tour."; }
        [TearDown] public void PutBack() { Forget(); TrainingProgress.Prefix = TrainingProgress.DefaultPrefix; }
        static void Forget() { PlayerPrefs.DeleteKey(TrainingProgress.Prefix + "done." + Key); }

        IEnumerator Open()
        {
            PlayerPrefs.SetInt(GameSettings.TutorialOfferedKey, 1);
            CampaignSaveSystem.Delete();
            Forget();
            yield return UnityEngine.SceneManagement.SceneManager.LoadSceneAsync(MatchLaunch.MenuScene);
            yield return null;
            yield return null;
            menu = Object.FindAnyObjectByType<MainMenu>();
            root = menu.GetComponent<UIDocument>().rootVisualElement;
        }

        static IEnumerator Settle(float s) { for (float until = Time.realtimeSinceStartup + s; Time.realtimeSinceStartup < until;) yield return null; }

        [UnityTest, Timeout(300000)]
        public IEnumerator EveryStopShowsWhatItSpeaksOf([Values(1920, 1366)] int wide)
        {
            yield return Open();
            menu.ShowCampaign();
            var screen = (CampaignScreen)menu.Campaign;
            screen.PickFaction("compact");
            yield return null;
            Assert.AreEqual(0, screen.TourStop, "it comes by itself with the first campaign");
            string before = screen.Game.Save();
            var doc = menu.GetComponent<UIDocument>();
            var settings = doc.panelSettings;
            var rt = new RenderTexture(wide, wide == 1920 ? 1080 : 768, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt;
            try
            {
                string folder = Path.Combine(System.Environment.GetFolderPath(System.Environment.SpecialFolder.UserProfile), ".cache/age-of-villages/tour-shots");
                Directory.CreateDirectory(folder);
                int stops = CampaignText.Load().Tour.Count;
                Assert.Greater(stops, 15);
                for (int i = 0; i < stops; i++)
                {
                    var s = CampaignText.Load().Tour[i];
                    Assert.AreEqual(i, screen.TourStop);
                    yield return Settle(0.8f);
                    var card = root.Q("campaign-tour-card").worldBound;
                    var all = root.worldBound;
                    Assert.IsTrue(card.xMin >= all.xMin && card.yMin >= all.yMin && card.xMax <= all.xMax && card.yMax <= all.yMax, s.Id + ": the card is on the screen");
                    StringAssert.DoesNotContain("{", root.Q<Label>("campaign-tour-line").text, s.Id);
                    if (s.Point.Length > 0 || s.Card.Length > 0)
                    {
                        Assert.IsFalse(root.Q("campaign-tour-glow").ClassListContains("hidden"), s.Id + ": something is lit");
                        var lit = s.Card.Length > 0 ? root.Q("campaign-card").worldBound : root.Q(s.Point).worldBound;
                        Assert.IsFalse(card.Overlaps(lit), s.Id + ": the card does not cover what it speaks of");
                    }
                    var old = RenderTexture.active; RenderTexture.active = rt;
                    var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
                    t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0); t.Apply();
                    RenderTexture.active = old;
                    File.WriteAllBytes(Path.Combine(folder, wide + "-" + (i + 1).ToString("00") + "-" + s.Id + ".png"), t.EncodeToPNG());
                    Object.Destroy(t);
                    screen.GoTour(i + 1);
                }
            }
            finally { settings.targetTexture = null; rt.Release(); Object.Destroy(rt); }
            Assert.AreEqual(-1, screen.TourStop, "over");
            Assert.AreEqual(CampaignScreen.Card.None, screen.CardShown);
            Assert.AreEqual(before, screen.Game.Save(), "it changed nothing");
            CampaignSaveSystem.Delete();
            menu.ShowTitle();
        }

        [UnityTest, Timeout(120000)]
        public IEnumerator ItIsSkippedForGoodAndLeavesTheSaveAlone()
        {
            yield return Open();
            menu.ShowCampaign();
            var screen = (CampaignScreen)menu.Campaign;
            screen.PickFaction("kin");
            yield return null;
            screen.GoTour(8);
            screen.EndTour();
            Assert.AreEqual(-1, screen.TourStop);
            Assert.AreEqual(CampaignScreen.Card.None, screen.CardShown);
            Assert.IsTrue(TrainingProgress.Done(Key));
            Assert.IsTrue(CampaignSaveSystem.HasSave);
            string turn = screen.Game.Save();
            // From the Tutorial page: over a map of its own.
            menu.ShowTitle();
            menu.ShowCampaign();
            screen = (CampaignScreen)menu.Campaign;
            screen.ShowTourOnly();
            yield return null;
            Assert.AreEqual(0, screen.TourStop);
            screen.EndTour();
            Assert.AreEqual(CampaignScreen.View.Chapters, screen.Showing);
            Assert.AreEqual(turn, CampaignSaveSystem.Load(CampaignDefs.Parse(Resources.Load<TextAsset>("campaign").text), out _).Save(), "the saved campaign is as it was");
            CampaignSaveSystem.Delete();
            menu.ShowTitle();
        }
    }
}
