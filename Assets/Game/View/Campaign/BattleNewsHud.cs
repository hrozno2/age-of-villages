using System.Collections.Generic;
using AgeOfVillages.Sim;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The first time a campaign battle brings something that changes the game (a goal, a twist, a weather, fresh
    /// fighters), a card explains it in a line or two before play starts, and the match waits. Each thing is told once
    /// (owner, 27 Dec). The words are in campaign-text.json "news".
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class BattleNewsHud : IHudPart
    {
        public const string LayerName = "battle-news";
        /// <summary>Tests that are about something else switch the card off.</summary>
        public static bool Off;

        MatchRunner runner;
        VisualElement layer, list;
        Match boundTo;
        readonly List<string> open = new List<string>();

        /// <summary>What the card on screen explains; empty when there is none (tests).</summary>
        public IReadOnlyList<string> Shown { get { return open; } }

        static string Key(string id) { return "campaign.news." + id; }

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            var old = root.Q(LayerName);
            if (old != null) old.RemoveFromHierarchy();
            layer = HudArt.Box("battle-news", root.Q("hud") ?? root, LayerName);
            layer.pickingMode = PickingMode.Position;
            var card = StreamControls.Panel("battle-news-card");
            card.style.paddingLeft = card.style.paddingRight = 20; card.style.paddingTop = card.style.paddingBottom = 16; // the shared panel sets its own in code
            layer.Add(card);
            HudArt.Text("New in this battle", "lesson-choice__title", card);
            list = HudArt.Box("battle-news__list", card);
            var go = new Button(Close) { name = "battle-news-go", focusable = false };
            go.ClearClassList();
            go.AddToClassList("lesson-choice__pick");
            go.AddToClassList("battle-news__go");
            HudArt.Text("Got it", "lesson-choice__word", go);
            card.Add(go);
            layer.style.display = DisplayStyle.None;
            boundTo = null;
            open.Clear();
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (layer == null || m == null) return;
            if (open.Count > 0 && boundTo == m)
            {
                if (!runner.MenuUp) runner.Paused = true; // the pause menu came and went: it still waits
                return;
            }
            if (boundTo == m || runner.IsLoading || (Cine.CineDirector.Current != null && Cine.CineDirector.Current.Playing)) return;
            boundTo = m;
            open.Clear();
            layer.style.display = DisplayStyle.None;
            if (Off || CampaignBattle.Fighting == null || m.State.Winner != Winner.None) return;
            var news = CampaignText.Load().News;
            list.Clear();
            foreach (var id in Of(CampaignBattle.Fighting, m.State))
            {
                if (TrainingProgress.Done(Key(id)) || !news.TryGetValue(id.StartsWith("weather.") ? "weather" : id, out var n)) continue;
                open.Add(id);
                var row = HudArt.Box("battle-news__row", list, "battle-news-" + id);
                HudArt.Text(Fill(n.Title, m), "lesson-choice__word", row);
                HudArt.Text(Fill(n.Text, m), "battle-news__text", row);
            }
            if (open.Count == 0) return;
            layer.style.display = DisplayStyle.Flex;
            layer.BringToFront();
            HoverCard.Hide();
            runner.Paused = true;
        }

        /// <summary>Read: none of it is told again, and the match goes on.</summary>
        public void Close()
        {
            if (open.Count == 0) return;
            foreach (var id in open) TrainingProgress.SetDone(Key(id));
            PlayerPrefs.Save();
            open.Clear();
            layer.style.display = DisplayStyle.None;
            runner.Paused = false;
        }

        /// <summary>Everything in this battle that an ordinary match does not have, the goal first.</summary>
        public static List<string> Of(BattleSetup b, MatchState s)
        {
            var ids = new List<string>();
            var m = s.Mission.Spec;
            if (b.Final) ids.Add("final");
            if (b.Rescue) ids.Add("rescue");
            if (m != null)
            {
                if (m.Goal != MissionGoal.Hall) ids.Add(m.Goal.ToString().ToLowerInvariant());
                foreach (var twist in BattleTwists.Names(m.Twists)) ids.Add(twist);
                if (m.LoanAt > 0) ids.Add("bargain");
                if (m.Troops.Count > 0) ids.Add("troops");
                if (Worn(m.TowerPercent[0]) || Worn(m.TowerPercent[1])) ids.Add("worn");
            }
            if (s.Weather != null && s.Weather.onTicks > 0) ids.Add("weather." + s.Weather.id);
            return ids;
        }

        static bool Worn(int percent) { return percent > 0 && percent < 100; }

        static string Fill(string words, Match m)
        {
            var w = m.State.Weather;
            return w == null ? words : words.Replace("{name}", w.name).Replace("{effects}", WeatherHud.Effects(w, m.Defs));
        }
    }
}
