using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>What the human's next wave would field if it left now: read-only, mirroring WaveSystem's rule.</summary>
    public struct WaveForecast
    {
        /// <summary>Filled slots with a recruit (active).</summary>
        public int Active;
        /// <summary>Active slots whose unit is dead or absent: the recruits the wave wants.</summary>
        public int Wanted;
        /// <summary>The food and gold those recruits cost, in whole units.</summary>
        public int WantedFood, WantedGold;
        /// <summary>How many of them the stock pays for, in slot order, as the wave does.</summary>
        public int Spawning;
        /// <summary>Whether a recruit the stock could not pay for lacked food, gold, or both.</summary>
        public bool ShortOfFood, ShortOfGold;

        /// <summary>Walks the board in slot order like WaveSystem.SpawnWave, paying from a copy of the stock.</summary>
        public static WaveForecast For(MatchState s, GameDefs d, int player)
        {
            var f = new WaveForecast();
            var p = s.Players[player];
            long food = p.Food, gold = p.Gold;
            for (int slot = 0; slot < p.BoardSlots.Length; slot++)
            {
                int u = p.BoardSlots[slot];
                if (!p.SlotActive[slot] || u < 0 || u >= d.units.Count || Fusion.Forging(s, player, slot)) continue;
                f.Active++;
                if (IsAlive(s, p.SlotUnitId[slot])) continue;
                var def = d.units[u];
                int w = Board.Weight(d, Board.Star(s, player, slot));
                int costFood = w * def.costFood, costGold = w * def.costGold;
                f.Wanted++;
                f.WantedFood += costFood;
                f.WantedGold += costGold;
                bool foodShort = food < costFood * 1000L, goldShort = gold < costGold * 1000L;
                if (foodShort || goldShort)
                {
                    f.ShortOfFood |= foodShort;
                    f.ShortOfGold |= goldShort;
                    continue;
                }
                food -= costFood * 1000L;
                gold -= costGold * 1000L;
                f.Spawning++;
            }
            return f;
        }

        /// <summary>The unit with this entity id, or null.</summary>
        public static Unit FindUnit(MatchState s, int unitId)
        {
            if (unitId == 0) return null;
            for (int i = 0; i < s.Units.Count; i++)
                if (s.Units[i].Id == unitId) return s.Units[i];
            return null;
        }

        static bool IsAlive(MatchState s, int unitId)
        {
            var u = FindUnit(s, unitId);
            return u != null && u.Hp > 0;
        }
    }

    /// <summary>
    /// The next-wave timer under the faces, at the left edge: a bar filling toward the human's next wave, the seconds left, and how
    /// many units the wave will spawn with the food and gold in stock now, and which of the two stops the rest.
    /// </summary>
    [DefaultExecutionOrder(105)]
    [RequireComponent(typeof(UIDocument))]
    public sealed class WaveTimer : MonoBehaviour
    {
        MatchRunner runner;
        UIDocument document;
        VisualElement root, fill;
        Label seconds, units;
        int shownSeconds = -1, shownSpawning = -1, shownWanted = -1, shownShort = -1, forecastTick = -1;

        void Awake()
        {
            document = GetComponent<UIDocument>();
            runner = FindAnyObjectByType<MatchRunner>();
        }

        void OnEnable() { if (runner != null) runner.MatchStarted += Bind; }

        void OnDisable() { if (runner != null) runner.MatchStarted -= Bind; root = null; }

        void Bind()
        {
            var doc = document != null ? document.rootVisualElement : null;
            if (doc == null || runner == null || runner.Match == null) return;
            root = doc.Q("wave-timer");
            root.Clear();
            root.pickingMode = PickingMode.Position;

            var caption = new Label("Next wave") { pickingMode = PickingMode.Ignore };
            caption.AddToClassList("caption");
            var row = new VisualElement { pickingMode = PickingMode.Ignore };
            row.AddToClassList("wave-timer__row");
            seconds = new Label { name = "wave-seconds", pickingMode = PickingMode.Ignore };
            seconds.AddToClassList("wave-timer__seconds");
            seconds.AddToClassList("num"); // Theme.uss: numbers that matter
            units = new Label { name = "wave-units", pickingMode = PickingMode.Ignore };
            units.AddToClassList("wave-timer__units");
            row.Add(units);
            var track = new VisualElement { pickingMode = PickingMode.Ignore };
            track.AddToClassList("wave-timer__track");
            fill = new VisualElement { pickingMode = PickingMode.Ignore };
            fill.AddToClassList("wave-timer__fill");
            track.Add(fill);
            // HUD v2: the caption line carries the Board button (B), since the board hangs under this header.
            var head = new VisualElement { pickingMode = PickingMode.Ignore };
            head.AddToClassList("wave-timer__head");
            head.Add(caption);
            head.Add(seconds);
            var board = new Button(() => { var bp = FindAnyObjectByType<BoardPanel>(); if (bp != null) bp.Toggle(); })
                { name = "board-open", focusable = false, text = "" };
            board.ClearClassList();
            board.AddToClassList("board-open");
            var boardText = new Label("Board") { pickingMode = PickingMode.Ignore };
            boardText.AddToClassList("board-open__text");
            var boardKey = new Label("B") { pickingMode = PickingMode.Ignore };
            boardKey.AddToClassList("key-badge");
            board.Add(boardText); board.Add(boardKey);
            head.Add(board);
            root.Add(head); root.Add(row); root.Add(track);
            shownSeconds = shownSpawning = shownWanted = shownShort = forecastTick = -1;
        }

        void LateUpdate()
        {
            if (root == null) Bind();
            if (root == null) return;
            var m = runner.Match;
            var s = m.State;
            bool stream = Stream.On(s); // the core game has no waves
            root.style.display = stream ? DisplayStyle.None : StyleKeyword.Null;
            if (stream) return;
            var p = s.Players[runner.HumanPlayer];
            int interval = Mathf.Max(1, m.Defs.rules.waveIntervalTicks);

            // The countdown drops by one each tick; between ticks the bar slides on with the runner's tick alpha.
            float left = Mathf.Max(0f, p.WaveCountdown - runner.TickAlpha);
            fill.style.width = Length.Percent(100f * Mathf.Clamp01(1f - left / interval));

            int secs = Mathf.CeilToInt(p.WaveCountdown * MatchRunner.TickSeconds);
            if (secs != shownSeconds)
            {
                seconds.text = (secs / 60) + ":" + (secs % 60).ToString("00");
                shownSeconds = secs;
            }

            if (s.Tick == forecastTick) return;
            forecastTick = s.Tick;
            var f = WaveForecast.For(s, m.Defs, runner.HumanPlayer);
            int key = f.Active == 0 ? -2 : f.Wanted;
            int shortKey = (f.ShortOfFood ? 1 : 0) + (f.ShortOfGold ? 2 : 0);
            if (f.Spawning == shownSpawning && key == shownWanted && shortKey == shownShort) return;
            shownSpawning = f.Spawning; shownWanted = key; shownShort = shortKey;
            if (f.Active == 0) units.text = "board empty";
            else if (f.Wanted == 0) units.text = "all fielded";
            else if (f.Spawning == f.Wanted) units.text = f.Spawning + (f.Spawning == 1 ? " unit" : " units");
            else units.text = f.Spawning + " of " + f.Wanted + (f.Wanted == 1 ? " unit" : " units") + ShortText(f);
            units.EnableInClassList("short", f.Spawning < f.Wanted);
            seconds.EnableInClassList("short", f.Spawning < f.Wanted);
            units.EnableInClassList("idle", f.Active == 0);
        }

        static string ShortText(WaveForecast f)
        {
            if (f.ShortOfFood && f.ShortOfGold) return " - no food or gold";
            if (f.ShortOfFood) return " - no food";
            return f.ShortOfGold ? " - no gold" : "";
        }
    }
}
