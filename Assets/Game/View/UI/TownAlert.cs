using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The red "TOWN UNDER ATTACK" banner (Hud.uxml "town-alert"), worked out by the view alone: shown while an
    /// enemy unit stands in the human's build zone or the human's town hall lost health in the last 5 seconds of
    /// match time. While it shows it flashes. Whether the banner shows or not, attacks on buildings, ours and theirs, are
    /// marked on the minimap. TargetBar makes the Defend button pulse while <see cref="Active"/> is set.
    /// </summary>
    public sealed class TownAlert
    {
        /// <summary>How long after the hall last lost health the alert stays up, in ticks (5 s).</summary>
        public const int HallHitTicks = 50;

        readonly Label label;
        int hallHp = -1, hallId, hitAt = int.MinValue;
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

        /// <summary>Re-reads the match, and marks attacks on buildings on the minimap (if any).</summary>
        public void Update(Match m, int player, Minimap minimap)
        {
            var s = m.State;
            if (minimap != null)
            {
                Mark(m, mine, player, true, minimap);
                Mark(m, theirs, Sides.Rival(s, player), false, minimap);
            }
            var hall = Hall(m, player);
            if (hall == null) { hallHp = -1; Show(false); return; }
            if (hall.Id != hallId) { hallId = hall.Id; hallHp = hall.Hp; hitAt = int.MinValue; }
            if (hall.Hp < hallHp) hitAt = s.Tick;
            hallHp = hall.Hp;

            bool enemy = Defence.EnemyInZone(s, m.Defs, player, out _);
            bool hit = hitAt != int.MinValue && s.Tick - hitAt <= HallHitTicks;
            Show(enemy || hit);
            if (shown) label.EnableInClassList("flash-on", Mathf.Repeat(ViewClock.Time, 0.8f) < 0.4f);
        }

        // Owner, 24 Dec: "if my guys are attacking something or im being attacked in terms of towers or important moments
        // i want bigger alerts on the minimap". Any building of ours that is hit; of theirs the towers and the town, and
        // only in sight, but for a fallen trail tower, which everybody is told. A fall is a tower's: a house has the
        // mark of the attack. Asked every 2 s, so a mark (Minimap.AlertSeconds) lasts as long as the attack.
        readonly AttackAlerts mine = new AttackAlerts(20), theirs = new AttackAlerts(20);

        static void Mark(Match m, AttackAlerts attacks, int owner, bool ours, Minimap minimap)
        {
            var s = m.State;
            int n = attacks.Scan(s, owner);
            for (int i = 0; i < n; i++)
            {
                var a = attacks[i];
                var def = m.Defs.buildings[a.Def];
                bool trail = def.laneTier > 0, tower = trail || def.towerDamage > 0;
                if (a.Fell && !tower) continue;
                if (!ours && !tower && !Sim.Placement.InZone(s, m.Defs, owner, a.Origin)) continue;
                if (!ours && !(a.Fell && trail) && !FogOfWar.SeesAny(a.Origin, def.width, def.height)) continue;
                var alarm = a.Fell ? Minimap.Alarm.Fell : !ours ? Minimap.Alarm.Theirs
                    : def.id == Sim.Placement.TownHallId ? Minimap.Alarm.MyHall : trail ? Minimap.Alarm.MyTower : Minimap.Alarm.MyBuilding;
                minimap.Alert(WorldSpace.FootprintCenter(a.Origin, def.width, def.height), ours, alarm);
            }
        }

        void Show(bool on)
        {
            if (on == shown) return;
            shown = on;
            label.EnableInClassList("hidden", !on);
            if (!on) label.RemoveFromClassList("flash-on");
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
