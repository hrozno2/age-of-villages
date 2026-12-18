using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The red "TOWN UNDER ATTACK" banner (Hud.uxml "town-alert"), worked out by the view alone: shown while an
    /// enemy unit stands in the human's build zone or the human's town hall lost health in the last 5 seconds of
    /// match time. While it shows it flashes, and every few seconds it pings the minimap where the nearest attacker is
    /// (or the hall). TargetBar makes the Defend button pulse while <see cref="Active"/> is set.
    /// </summary>
    public sealed class TownAlert
    {
        /// <summary>How long after the hall last lost health the alert stays up, in ticks (5 s).</summary>
        public const int HallHitTicks = 50;
        const float PingEverySeconds = 3f;

        readonly Label label;
        int hallHp = -1, hallId, hitAt = int.MinValue;
        float pingAt = -100f;
        bool shown;

        public TownAlert(Label label)
        {
            this.label = label;
            label.pickingMode = PickingMode.Ignore;
            label.text = "TOWN UNDER ATTACK";
            label.AddToClassList("hidden");
        }

        /// <summary>Whether the alert is up.</summary>
        public bool Active { get { return shown; } }

        /// <summary>Re-reads the match; pings the minimap (if any) while the alert is up.</summary>
        public void Update(Match m, int player, Minimap minimap)
        {
            var s = m.State;
            var hall = Hall(m, player);
            if (hall == null) { hallHp = -1; Show(false); return; }
            if (hall.Id != hallId) { hallId = hall.Id; hallHp = hall.Hp; hitAt = int.MinValue; }
            if (hall.Hp < hallHp) hitAt = s.Tick;
            hallHp = hall.Hp;

            PingHitBuildings(m, player, minimap);

            bool enemy = Defence.EnemyInZone(s, m.Defs, player, out var at);
            bool hit = hitAt != int.MinValue && s.Tick - hitAt <= HallHitTicks;
            Show(enemy || hit);
            if (!shown) return;

            label.EnableInClassList("flash-on", Mathf.Repeat(Time.unscaledTime, 0.8f) < 0.4f);
            if (minimap != null && Time.unscaledTime >= pingAt + PingEverySeconds)
            {
                pingAt = Time.unscaledTime;
                var hallDef = m.Defs.buildings[hall.Def];
                minimap.Ping(enemy ? WorldSpace.FromMilli(at) : WorldSpace.FootprintCenter(hall.Origin, hallDef.width, hallDef.height));
            }
        }

        // Playtest 5: any of the player's buildings that lost health since the last look is pinged on the minimap,
        // towers out on the lanes included, at most once every BuildingPingSeconds.
        const float BuildingPingSeconds = 1.5f;
        readonly System.Collections.Generic.Dictionary<int, int> lastHp = new System.Collections.Generic.Dictionary<int, int>();
        float buildingPingAt = -100f;

        /// <summary>How many times a damaged building has been pinged (for tests).</summary>
        public int BuildingPings { get; private set; }

        void PingHitBuildings(Match m, int player, Minimap minimap)
        {
            var s = m.State;
            Building hurt = null;
            for (int i = 0; i < s.Buildings.Count; i++)
            {
                var b = s.Buildings[i];
                if (b.Owner != player) continue;
                if (lastHp.TryGetValue(b.Id, out int was) && b.Hp < was && hurt == null) hurt = b;
                lastHp[b.Id] = b.Hp;
            }
            if (hurt == null || Time.unscaledTime < buildingPingAt + BuildingPingSeconds) return;
            buildingPingAt = Time.unscaledTime;
            BuildingPings++;
            if (minimap == null) return;
            var def = m.Defs.buildings[hurt.Def];
            minimap.Ping(WorldSpace.FootprintCenter(hurt.Origin, def.width, def.height));
        }

        void Show(bool on)
        {
            if (on == shown) return;
            shown = on;
            label.EnableInClassList("hidden", !on);
            if (!on) { label.RemoveFromClassList("flash-on"); pingAt = -100f; }
        }

        static Building Hall(Match m, int player)
        {
            var s = m.State;
            if (player < 0 || player >= s.Map.TownHalls.Length) return null;
            int id = s.Occupancy.BuildingAt(s.Map.TownHalls[player]);
            if (id == 0) return null;
            for (int i = 0; i < s.Buildings.Count; i++)
                if (s.Buildings[i].Id == id) return s.Buildings[i];
            return null;
        }
    }
}
