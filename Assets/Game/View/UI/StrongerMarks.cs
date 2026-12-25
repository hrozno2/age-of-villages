using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game: a choice that worked shows once, over the town hall, a few words that rise and fade: "Riders
    /// stronger" or "Riders come sooner" when the rules' own number for a soldier building went up ("Soldiers" for more
    /// than one), a finished upgrade of the towers or the town wall and a pick on the build board by name.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class StrongerMarks : IHudPart
    {
        const int LookTicks = 10;
        const float Life = 2.6f, Rise = 46f, Gap = 1.5f; // seconds; after a gap a mark has risen clear of the next one

        sealed class Mark { public Label Label; public Vector3 At; public float Born; }

        /// <summary>The part built last.</summary>
        public static StrongerMarks Current { get; private set; }

        MatchRunner runner;
        VisualElement root, layer;
        Match boundTo;
        int shownTick;
        int[] raised;
        readonly Dictionary<int, Vector2Int> soldiers = new Dictionary<int, Vector2Int>(); // building id: percent stronger, wait
        readonly List<Mark> marks = new List<Mark>();

        /// <summary>The words of the marks that show now or wait their turn (tests).</summary>
        public static readonly List<string> Shown = new List<string>();

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Current = null; Shown.Clear(); }

        public void Build(VisualElement root, MatchRunner runner)
        {
            Current = this;
            this.root = root; this.runner = runner;
            layer = root.Q("world-labels");
            foreach (var k in marks) k.Label.RemoveFromHierarchy();
            marks.Clear(); Shown.Clear();
            boundTo = null;
        }

        public void Refresh()
        {
            var m = runner.Match;
            if (m == null || !AgeOfVillages.Sim.Stream.On(m.State)) return;
            var s = m.State;
            bool first = boundTo != m;
            if (first) { boundTo = m; soldiers.Clear(); }
            if (first || s.Tick >= shownTick + LookTicks) { shownTick = s.Tick; Look(s, m.Defs, first); }
            Move();
        }

        void Look(MatchState s, GameDefs d, bool first)
        {
            int me = runner.HumanPlayer;
            var mine = StreamOrders.SoldierBuildings(s, me);
            string who = null; bool stronger = false;
            foreach (var b in s.Buildings)
            {
                int unit = b.Complete && mine.Contains(b.Id) ? DefIndex.Unit(d, d.buildings[b.Def].unlocksUnit) : -1;
                if (unit < 0) continue;
                var now = new Vector2Int(AgeOfVillages.Sim.Stream.Better(s, d, b, unit, "hp") + AgeOfVillages.Sim.Stream.Better(s, d, b, unit, "damage"), BuildBoard.Wait(s, d, me, unit, 1000));
                if (soldiers.TryGetValue(b.Id, out var was) && (now.x > was.x || now.y < was.y))
                {
                    string name = HudController.Plural(d.units[unit].name);
                    who = who == null || who == name ? name : "Soldiers";
                    stronger |= now.x > was.x;
                }
                soldiers[b.Id] = now;
            }

            if (who != null) OverHall(who + (stronger ? " stronger" : " come sooner"));

            // A line of the town board that sends no soldiers: "Towers level 2".
            var up = s.Tech.Players[me].Raised;
            for (int i = 0; i < up.Length; i++)
                if (!first && up[i] > raised[i] && DefIndex.Unit(d, d.buildings[DefIndex.Building(d, TownLines.List(d)[i].buildings[0])].unlocksUnit) < 0) OverHall(TownLines.List(d)[i].name + " level " + (up[i] + 1));
            raised = (int[])up.Clone();
        }

        /// <summary>A few words over the player's town hall.</summary>
        public static void OverHall(string words)
        {
            var c = Current;
            var m = c != null ? c.runner.Match : null;
            if (m == null) return;
            foreach (var b in m.State.Buildings)
                if (b.Owner == c.runner.HumanPlayer && m.Defs.buildings[b.Def].id == Sim.Placement.TownHallId) c.Show(m.Defs, b, words);
        }

        /// <summary>A few words over a place in the player's town.</summary>
        public static void Over(Vector3 at, string words) { if (Current != null) Current.Show(at, words); }

        void Show(GameDefs d, Building b, string words)
        {
            var def = d.buildings[b.Def];
            Show(new Vector3(b.Origin.X + def.width * 0.5f, 0f, b.Origin.Y + def.height * 0.5f), words);
        }

        void Show(Vector3 at, string words)
        {
            at.y = WorldGround.Height(at.x, at.z) + 3.4f;
            var label = HudArt.Text(words, "world-label stronger-mark", layer);
            float born = ViewClock.Time;
            foreach (var k in marks) if (k.At == at) born = Mathf.Max(born, k.Born + Gap); // over the same place one after the other
            marks.Add(new Mark { Label = label, At = at, Born = born });
            Shown.Add(words);
        }

        // Each mark over its place once its turn comes, a little higher every frame, gone when its time is up.
        void Move()
        {
            var cam = Camera.main;
            if (cam == null || root.panel == null) return;
            for (int i = marks.Count - 1; i >= 0; i--)
            {
                var k = marks[i];
                float age = (ViewClock.Time - k.Born) / Life;
                if (age >= 1f) { k.Label.RemoveFromHierarchy(); marks.RemoveAt(i); Shown.RemoveAt(i); continue; }
                bool shows = age >= 0f && Vector3.Dot(k.At - cam.transform.position, cam.transform.forward) > 0f;
                k.Label.style.opacity = shows ? Mathf.Clamp01((1f - age) * 3f) : 0f;
                if (!shows) continue;
                var at = RuntimePanelUtils.CameraTransformWorldToPanel(root.panel, k.At, cam);
                k.Label.style.left = at.x;
                k.Label.style.top = at.y - Rise * age;
            }
        }
    }
}
