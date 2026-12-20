using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The red "TOWN UNDER ATTACK" banner (Hud.uxml "town-alert"), worked out by the view alone: shown while an
    /// enemy unit stands in the human's build zone or the human's town hall lost health in the last 5 seconds of
    /// match time. While it shows it flashes, and every few seconds it pings the minimap where the nearest attacker is
    /// (or the hall). Whether the banner shows or not, any of the human's buildings under attack is marked on the
    /// minimap. TargetBar makes the Defend button pulse while <see cref="Active"/> is set.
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
            PingHitBuildings(m, player, minimap);
            var hall = Hall(m, player);
            if (hall == null) { hallHp = -1; Show(false); return; }
            if (hall.Id != hallId) { hallId = hall.Id; hallHp = hall.Hp; hitAt = int.MinValue; }
            if (hall.Hp < hallHp) hitAt = s.Tick;
            hallHp = hall.Hp;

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

        // Playtest 5, then "towers fall and I did not notice": each of the player's buildings that loses health gets
        // the minimap's under-attack marker (Minimap.Alert, drawn over everything), towers out on the lanes
        // included, each building at most once in 8 s, and once more when it falls. Which and how often is
        // Sim.AttackAlerts (tested without Unity); before, one thin ring for the first hurt building, at most once in
        // 1.5 s for the whole town, was drawn under the tower's own glyph.
        readonly AttackAlerts attacks = new AttackAlerts();

        /// <summary>How many times a damaged (or fallen) building has been marked (for tests).</summary>
        public int BuildingPings { get; private set; }

        void PingHitBuildings(Match m, int player, Minimap minimap)
        {
            int n = attacks.Scan(m.State, player);
            for (int i = 0; i < n; i++)
            {
                var a = attacks[i];
                BuildingPings++;
                if (minimap == null || a.Def < 0 || a.Def >= m.Defs.buildings.Count) continue;
                var def = m.Defs.buildings[a.Def];
                minimap.Alert(WorldSpace.FootprintCenter(a.Origin, def.width, def.height), a.Fell);
            }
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
