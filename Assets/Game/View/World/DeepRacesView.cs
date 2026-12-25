using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's deep races on the ground: the Ancient Elves' links between buildings (one mesh, made again only when
    /// a building comes or goes) and those the building in hand would have, the jumps of their sparks, the shields; frost
    /// under whoever walks slowly from the cold; a mark under soldiers a covens' bargain makes stronger; and a ring round a
    /// Glacian mouth that closes in while the warning runs. Nothing is drawn in a match without them.
    /// </summary>
    public sealed class DeepRacesView : MonoBehaviour
    {
        static readonly Color32 Wire = new Color32(140, 205, 255, 200), Bolt = new Color32(215, 240, 255, 255), Shield = new Color32(150, 205, 255, 190);
        static readonly Color32 Frost = new Color32(190, 230, 255, 150), Warn = new Color32(255, 214, 120, 235), Hex = new Color32(190, 90, 220, 210);

        const float WireHeight = 3.5f; // over the roofs, or the houses hide them

        MatchRunner runner;
        PlacementController placement;
        UnitViews units;
        QuadBatch links, marks;
        Match linksFor;
        long linksKey;
        bool drawn;

        /// <summary>Links and spark jumps drawn now (tests).</summary>
        public int LinksDrawn { get; private set; }
        public int JumpsDrawn { get; private set; }
        /// <summary>How many links are drawn to a building, by its id.</summary>
        public readonly Dictionary<int, int> Wired = new Dictionary<int, int>();

        void Awake() { runner = GetComponent<MatchRunner>(); placement = GetComponent<PlacementController>(); }

        void LateUpdate()
        {
            var m = runner != null ? runner.Match : null;
            bool any = m != null && m.State.HouseRules.Deep.Sides.Length > 0;
            if (!any && !drawn) return;
            if (links == null)
            {
                links = new QuadBatch("Grid links", transform, ViewArt.Require().Overlay);
                marks = new QuadBatch("Race marks", transform, ViewArt.Require().Overlay);
            }
            marks.Begin();
            drawn = any;
            JumpsDrawn = 0;
            if (any) { Marks(m.State, m.Defs); Links(m); }
            else { links.Begin(); links.End(); linksFor = null; }
            marks.End();
        }

        // A soldier carries a spark for each link of its building, up to a few: a building shows that many links, and no net covers the town.
        void Links(Match m)
        {
            var s = m.State;
            long key = FogOfWar.Slow; // the enemy's links show where its town is in sight
            for (int i = 0; i < s.Buildings.Count; i++) if (s.Buildings[i].Complete) key = unchecked(key * 31 + s.Buildings[i].Id);
            if (linksFor == m && key == linksKey) return;
            linksFor = m; linksKey = key; LinksDrawn = 0;
            int most = StreamDeep.Rules(m.Defs).grid.sparkMost;
            links.Begin();
            Wired.Clear();
            for (int i = 0; i < s.Buildings.Count; i++)
                for (int k = i + 1; k < s.Buildings.Count; k++)
                {
                    int one = s.Buildings[i].Id, two = s.Buildings[k].Id;
                    Wired.TryGetValue(one, out int first); Wired.TryGetValue(two, out int second);
                    if (first >= most && second >= most || !StreamAncients.Linked(s, m.Defs, s.Buildings[i], s.Buildings[k])) continue;
                    Vector3 a = Middle(m.Defs, s.Buildings[i]), b = Middle(m.Defs, s.Buildings[k]);
                    if (FogOfWar.Hides(s.Buildings[i].Owner, a) || FogOfWar.Hides(s.Buildings[i].Owner, b)) continue;
                    links.GroundLine(On(a, WireHeight), On(b, WireHeight), 0.08f, Wire);
                    Wired[one] = first + 1; Wired[two] = second + 1;
                    LinksDrawn++;
                }
            links.End();
        }

        void Marks(MatchState s, GameDefs d)
        {
            if (placement != null && placement.HasSpot) // the wires the building in hand would have here
            {
                var bd = d.buildings[placement.Def];
                var ghost = On(WorldSpace.FootprintCenter(placement.Origin, bd.width, bd.height), WireHeight);
                foreach (var b in placement.GridLinks) marks.GroundLine(ghost, On(Middle(d, b), WireHeight), 0.08f, Wire);
            }
            foreach (var z in s.HouseRules.Deep.Zaps)
            {
                if (s.Tick - z.Tick > 3) continue;
                Vector3 a = WorldSpace.FromMilli(z.From), b = WorldSpace.FromMilli(z.To);
                if (!FogOfWar.Sees(a) && !FogOfWar.Sees(b)) continue;
                var side = Vector3.Cross(b - a, Vector3.up) * 0.12f; // two bends, so it reads as lightning
                Vector3 p = Vector3.Lerp(a, b, 0.35f) + side, q = Vector3.Lerp(a, b, 0.65f) - side;
                marks.GroundLine(On(a, 0.6f), On(p, 0.6f), 0.12f, Bolt);
                marks.GroundLine(On(p, 0.6f), On(q, 0.6f), 0.12f, Bolt);
                marks.GroundLine(On(q, 0.6f), On(b, 0.6f), 0.12f, Bolt);
                JumpsDrawn++;
            }
            if (units == null) units = GetComponent<UnitViews>();
            if (units != null)
            {
                foreach (var shield in s.Lattice.Shields) if (Where(shield.UnitId, out var at)) Diamond(at, 0.42f, 0.05f, Shield);
                foreach (var mark in s.HouseRules.ItemMarks) if (mark.Kind == ItemMarkKind.Slow && Where(mark.Unit, out var at)) Diamond(at, 0.36f, 0.12f, Frost);
            }
            for (int p = 0; p < s.Players.Length; p++)
            {
                var bargain = StreamHags.Good(s, d, p);
                if (units != null && bargain != null && bargain.damagePercent > 0)
                    foreach (var u in s.Units) if (u.Owner == p && !u.IsHero && Where(u.Id, out var at)) Diamond(at, 0.5f, 0.07f, Hex);
                int left = StreamGlacians.WarnLeft(s, d, p);
                if (left == 0) continue;
                int mouth = s.HouseRules.Deep.Sides[p].Mouth;
                foreach (var b in s.Buildings)
                    if (b.Id == mouth) Diamond(Middle(d, b), 0.9f + 2.6f * left / d.houseRules.stream.deep.gallery.warnTicks, 0.12f, Warn);
            }
        }

        static Vector3 Middle(GameDefs d, Building b) { return WorldSpace.FootprintCenter(b.Origin, d.buildings[b.Def].width, d.buildings[b.Def].height); }

        bool Where(int id, out Vector3 at)
        {
            at = default;
            if (!units.TryGet(id, out var v) || v == null || !v.isActiveAndEnabled) return false;
            at = v.transform.position;
            return true;
        }

        static Vector3 On(Vector3 p, float lift = 0.09f) { p.y = WorldGround.Height(p.x, p.z) + lift; return p; }

        void Diamond(Vector3 c, float r, float width, Color32 col)
        {
            Vector3 e = On(c + Vector3.right * r), n = On(c + Vector3.forward * r), w = On(c + Vector3.left * r), s = On(c + Vector3.back * r);
            marks.GroundLine(e, n, width, col); marks.GroundLine(n, w, width, col);
            marks.GroundLine(w, s, width, col); marks.GroundLine(s, e, width, col);
        }
    }
}
