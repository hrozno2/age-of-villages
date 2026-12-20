using System.Collections;
using System.Collections.Generic;
using System.IO;
using AgeOfVillages.Sim;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.TestTools;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Tests
{
    // Match screen round: pictures of the whole match screen in a real match (a bot plays the human side too), in the
    // middle and late in it, at the sizes the redesign is judged at: calm, a build card hovered, a building selected,
    // a hero's full card, the board, the Hero Shop, the Town plan and the statistics. With AOV_MATCH_SHOTS=<folder>
    // each is written there; without it the test takes the calm pictures only, measuring how much of the screen the
    // HUD covers (the design asks for at most 22 percent).
    public class MatchScreenShotsTest
    {
        static readonly Vector2Int[] Sizes = { new Vector2Int(1366, 768), new Vector2Int(1920, 1080), new Vector2Int(2560, 1080) };

        PanelSettings settings;
        MatchRunner runner;
        HudController hud;
        PlacementController placement;
        string folder;
        float covered;

        [TearDown]
        public void PutThePanelBack()
        {
            if (settings != null) { settings.targetTexture = null; settings.clearColor = false; }
            settings = null;
        }

        [UnityTest]
        public IEnumerator PicturesOfARealMatch()
        {
            folder = System.Environment.GetEnvironmentVariable("AOV_MATCH_SHOTS");
            bool all = !string.IsNullOrEmpty(folder);
            yield return MatchScene.Load(MapLayout.Badlands);
            yield return SimWait.SceneStarted();
            runner = Object.FindAnyObjectByType<MatchRunner>();
            hud = Object.FindAnyObjectByType<HudController>();
            placement = Object.FindAnyObjectByType<PlacementController>();
            runner.DebugBotPlaysHuman = true;
            yield return Play(4500);
            yield return Moment("mid", all);
            if (!all) yield break;
            yield return Play(10500);
            yield return Moment("late", true);
        }

        // Plays on to this tick in steps, a frame between them, so the views and the message list keep up.
        IEnumerator Play(int tick)
        {
            while (runner.Match.State.Tick < tick && runner.Match.State.Winner == Winner.None)
            {
                runner.DebugFastForward(Mathf.Min(100, tick - runner.Match.State.Tick));
                yield return null;
            }
            Debug.Log("[match screen] at tick " + runner.Match.State.Tick + ", winner " + runner.Match.State.Winner);
        }

        IEnumerator Moment(string when, bool all)
        {
            var s = runner.Match.State;
            var rts = Camera.main.GetComponent<RtsCamera>();
            var home = s.Map.TownHalls[runner.HumanPlayer];
            if (rts != null) rts.LookAt(new Vector3(home.X + 9f, 0f, home.Y + 1f), rts.Height);
            foreach (var board in Object.FindObjectsByType<BoardPanel>(FindObjectsInactive.Exclude)) board.SetOpen(false);
            if (PathPicker.Current != null) PathPicker.Current.Close();
            placement.Select(0);
            yield return SimWait.Ticks(runner, 12);
            foreach (var size in Sizes)
            {
                yield return Shot(when + "-calm", size);
                Debug.Log("[match screen] " + when + " calm at " + size.x + "x" + size.y + ": the HUD covers " + covered.ToString("0.0") + "%");
            }
            if (!all) yield break;

            // The first build card, hovered.
            foreach (var size in Sizes) yield return Shot(when + "-hover", size, () =>
            {
                for (int i = 0; i < hud.BuildBar.Buttons.Count; i++)
                    if (HudOverlapTest.Shown(hud.BuildBar.Buttons[i])) { int def = hud.BuildBar.ButtonDefs[i]; HoverCard.Show(hud.BuildBar.Buttons[i], () => GameCards.ForBuilding(runner.Match.State, runner.Match.Defs, runner.HumanPlayer, def)); break; }
            });
            HoverCard.Hide();

            foreach (var id in new[] { "townhall", "meetinghouse", "sheriff" })
            {
                var b = s.Buildings.Find(x => x.Owner == runner.HumanPlayer && x.Hp > 0 && runner.Match.Defs.buildings[x.Def].id == id);
                if (b == null) continue;
                foreach (var size in Sizes) yield return Shot(when + "-" + id, size, () => placement.Select(b.Id));
            }
            placement.Select(0);

            var heroes = Object.FindAnyObjectByType<HeroPanel>();
            foreach (var size in Sizes) yield return Shot(when + "-hero", size, () => { if (size == Sizes[0]) heroes.CycleNext(); hud.State.SetHero(true); });
            hud.State.SetHero(false);

            var boards = Object.FindAnyObjectByType<BoardPanel>();
            boards.SetOpen(true);
            foreach (var size in Sizes) yield return Shot(when + "-board", size);
            boards.SetOpen(false);

            var shop = ShopSystem.BuildingOf(s, runner.HumanPlayer);
            if (shop != null) foreach (var size in Sizes) yield return Shot(when + "-shop", size, () => placement.Select(shop.Id));
            placement.Select(0);

            if (TownPlanPanel.Current != null)
            {
                TownPlanPanel.Current.SetOpen(true);
                foreach (var size in Sizes) yield return Shot(when + "-plan", size);
                TownPlanPanel.Current.SetOpen(false);
            }
            AdvancedStats.Current.SetOpen(true);
            foreach (var size in Sizes) yield return Shot(when + "-stats", size);
            AdvancedStats.Current.SetOpen(false);
            yield return null;
        }

        IEnumerator Shot(string name, Vector2Int size, System.Action ready = null)
        {
            settings = hud.GetComponent<UIDocument>().panelSettings;
            var rt = new RenderTexture(size.x, size.y, 24, RenderTextureFormat.ARGB32);
            settings.targetTexture = rt;
            settings.clearColor = true;
            settings.colorClearValue = new Color(0f, 0f, 0f, 0f);
            for (int f = 0; f < 3; f++) yield return null;
            if (ready != null) ready();
            float until = Time.realtimeSinceStartup + 0.35f; // what eases in has finished
            while (Time.realtimeSinceStartup < until) yield return null;
            for (int f = 0; f < 4; f++) yield return null;
            Measure(rt);
            if (!string.IsNullOrEmpty(folder))
            {
                Directory.CreateDirectory(folder);
                File.WriteAllBytes(Path.Combine(folder, name + "-" + size.x + "x" + size.y + ".png"), HudThemeShotsTest.Compose(Camera.main, rt));
            }
            settings.targetTexture = null;
            settings.clearColor = false;
            yield return null;
            rt.Release(); Object.Destroy(rt);
        }

        // The share of the screen under something the HUD draws (more than half opaque).
        void Measure(RenderTexture rt)
        {
            var prev = RenderTexture.active;
            RenderTexture.active = rt;
            var t = new Texture2D(rt.width, rt.height, TextureFormat.RGBA32, false);
            t.ReadPixels(new Rect(0, 0, rt.width, rt.height), 0, 0);
            RenderTexture.active = prev;
            var px = t.GetPixels32();
            int n = 0;
            for (int i = 0; i < px.Length; i++) if (px[i].a > 127) n++;
            covered = 100f * n / px.Length;
            Object.Destroy(t);
        }
    }
}
