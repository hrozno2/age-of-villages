using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>Which door a new soldier of the core game comes out of: a tent of the camp on the spot its side has won
    /// (<see cref="ForwardCampView"/>), else the building beside it, the one that trains its kind first.</summary>
    public static class SoldierDoors
    {
        const float Reach = 4f; // tiles from the building's wall

        public static bool Find(MatchState s, GameDefs d, Unit u, BuildingViews buildings, out Vector3 door, out Vector3 step)
        {
            door = step = default;
            if (!Stream.On(s) || u.Owner < 0 || u.Owner >= s.Players.Length) return false;
            var at = WorldSpace.FromMilli(u.Pos);
            if (!u.IsHero && buildings != null && buildings.TryGetComponent<ForwardCampView>(out var camps) && camps.Tent(u, at, out door, out step)) return true;
            Building home = null;
            float best = float.MaxValue;
            foreach (var b in s.Buildings)
            {
                if (b.Owner != u.Owner || !b.Complete || b.Hp <= 0 || Walls.IsPieceDef(s, b.Def)) continue;
                var def = d.buildings[b.Def];
                float far = Wall(b, def, at);
                if (far > Reach) continue;
                if (u.IsHero || u.Def < 0 || def.unlocksUnit != d.units[u.Def].id) far += Reach; // its own building first
                if (far < best) { best = far; home = b; }
            }
            if (home == null) return false;
            Doorway(home, d.buildings[home.Def], buildings, at, out door, out step);
            return true;
        }

        /// <summary>Tiles from the building's walls to the point; 0 inside.</summary>
        public static float Wall(Building b, BuildingDef def, Vector3 at)
        {
            float x = Mathf.Max(b.Origin.X - at.x, at.x - b.Origin.X - def.width, 0f), z = Mathf.Max(b.Origin.Y - at.z, at.z - b.Origin.Y - def.height, 0f);
            return Mathf.Sqrt(x * x + z * z);
        }

        // Doors are in the front, the side towards -z; who starts behind the building leaves by the back.
        static void Doorway(Building b, BuildingDef def, BuildingViews buildings, Vector3 at, out Vector3 door, out Vector3 step)
        {
            float mid = b.Origin.X + def.width * 0.5f, off = 0f;
            if (buildings != null && buildings.TryGetAny(b.Id, out var v) && v != null && Mathf.Abs(v.Parts.Door) < def.width * 0.5f) off = v.Parts.Door;
            bool back = at.z > b.Origin.Y + def.height;
            float wall = back ? b.Origin.Y + def.height : b.Origin.Y, way = back ? 1f : -1f;
            door = new Vector3(mid + off, 0f, wall - way * 0.35f);
            step = new Vector3(mid + off, 0f, wall + way * 0.5f);
        }
    }
}
