using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>A chip on a setup card: a short fact, good (1), bad (-1) or plain (0) for the player who picks it.</summary>
    public struct SetupChip
    {
        public string Text;
        public int Tone;
        public SetupChip(string text, int tone) { Text = text; Tone = tone; }
    }

    /// <summary>A people's own mechanic as the data names it: any object in defs.json with a "race" and a "name".</summary>
    public sealed class RaceMechanic
    {
        public string race, name, text;
    }

    /// <summary>
    /// Setup round: what the skirmish setup's cards say, read from the data so a number or a mechanic added there shows
    /// up here with no change to this file. Race mechanics are found by shape (an object anywhere in defs.json that
    /// carries "race": "&lt;race id&gt;" and "name"; its "cardText" is the sentence shown); a faction's chips come from
    /// the numbers in factions.json; a race's chips from its trait numbers.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class SetupFacts
    {
        static List<RaceMechanic> mechanics;

        /// <summary>The mechanics defs.json gives this race, in file order.</summary>
        public static List<RaceMechanic> Mechanics(string raceId)
        {
            if (mechanics == null)
            {
                var asset = Resources.Load<TextAsset>(DefsLoader.ResourceName);
                mechanics = asset != null ? ScanMechanics(asset.text) : new List<RaceMechanic>();
            }
            var list = new List<RaceMechanic>();
            foreach (var m in mechanics) if (m.race == raceId) list.Add(m);
            return list;
        }

        /// <summary>Every object in the JSON text with a "race" and a "name" string; empty when the text does not parse.</summary>
        public static List<RaceMechanic> ScanMechanics(string json)
        {
            var found = new List<RaceMechanic>();
            if (string.IsNullOrEmpty(json)) return found;
            try { int i = 0; Value(json, ref i, found); }
            catch (Exception e) { Debug.LogWarning("Race mechanics could not be read: " + e.Message); found.Clear(); }
            return found;
        }

        static void Skip(string t, ref int i) { while (i < t.Length && char.IsWhiteSpace(t[i])) i++; }

        static void Value(string t, ref int i, List<RaceMechanic> found)
        {
            Skip(t, ref i);
            if (i >= t.Length) throw new FormatException("unexpected end");
            char c = t[i];
            if (c == '{') { Object(t, ref i, found); return; }
            if (c == '[')
            {
                i++;
                while (true)
                {
                    Skip(t, ref i);
                    if (i >= t.Length) throw new FormatException("open list");
                    if (t[i] == ']') { i++; return; }
                    if (t[i] == ',') { i++; continue; }
                    Value(t, ref i, found);
                }
            }
            if (c == '"') { Str(t, ref i); return; }
            while (i < t.Length && t[i] != ',' && t[i] != '}' && t[i] != ']') i++; // a number, true, false or null
        }

        static void Object(string t, ref int i, List<RaceMechanic> found)
        {
            string race = null, name = null, card = null, alt = null;
            bool build = false; // a build of the core game's board names its people too, but is no mechanic
            i++;
            while (true)
            {
                Skip(t, ref i);
                if (i >= t.Length) throw new FormatException("open object");
                if (t[i] == '}') { i++; break; }
                if (t[i] == ',') { i++; continue; }
                string key = Str(t, ref i);
                Skip(t, ref i);
                if (i >= t.Length || t[i] != ':') throw new FormatException("no ':' after \"" + key + "\"");
                i++;
                Skip(t, ref i);
                if (i < t.Length && t[i] == '"')
                {
                    string v = Str(t, ref i);
                    if (key == "race") race = v;
                    else if (key == "name") name = v;
                    else if (key == "cardText") card = v;
                    else if (key == "look") build = true;
                    else if (key == "text" || key == "line" || key == "blurb") alt = alt ?? v;
                }
                else Value(t, ref i, found);
            }
            if (!build && !string.IsNullOrEmpty(race) && !string.IsNullOrEmpty(name))
                found.Add(new RaceMechanic { race = race, name = name, text = card ?? alt ?? "" });
        }

        static string Str(string t, ref int i)
        {
            if (i >= t.Length || t[i] != '"') throw new FormatException("expected a string at " + i);
            i++;
            var sb = new System.Text.StringBuilder();
            while (i < t.Length && t[i] != '"')
            {
                char c = t[i++];
                if (c != '\\' || i >= t.Length) { sb.Append(c); continue; }
                char e = t[i++];
                if (e == 'n') sb.Append('\n');
                else if (e == 't') sb.Append('\t');
                else if (e == 'u' && i + 4 <= t.Length) { sb.Append((char)Convert.ToInt32(t.Substring(i, 4), 16)); i += 4; }
                else if (e != 'r' && e != 'b' && e != 'f') sb.Append(e);
            }
            i++;
            return sb.ToString();
        }

        static string Pct(int percent) { return (percent > 0 ? "+" : "") + percent + "%"; }

        /// <summary>A race's trait numbers and mechanics as chips; "No modifiers" for a race with neither.</summary>
        public static List<SetupChip> RaceChips(RaceDef r)
        {
            var chips = new List<SetupChip>();
            if (r == null) return chips;
            if (r.heroXpPercent != 0) chips.Add(new SetupChip("Heroes " + Pct(r.heroXpPercent) + " experience", r.heroXpPercent > 0 ? 1 : -1));
            if (r.fighterHpPercent != 0) chips.Add(new SetupChip("Wave fighters " + Pct(r.fighterHpPercent) + " health", r.fighterHpPercent > 0 ? 1 : -1));
            if (r.buildingHpPercent != 0) chips.Add(new SetupChip("Buildings " + Pct(r.buildingHpPercent) + " health", r.buildingHpPercent > 0 ? 1 : -1));
            if (r.fallenGold != 0) chips.Add(new SetupChip("Fallen fighters pay " + r.fallenGold + " gold", 1)); // Hag Covens
            foreach (var m in Mechanics(r.id)) chips.Add(new SetupChip(m.name, 0));
            if (chips.Count == 0) chips.Add(new SetupChip("No modifiers", 0));
            return chips;
        }

        static string BuildingName(GameDefs d, string id)
        {
            if (d != null && d.buildings != null) foreach (var b in d.buildings) if (b != null && b.id == id) return b.name;
            return id;
        }

        static string UnitName(GameDefs d, string id)
        {
            if (d != null && d.units != null) foreach (var u in d.units) if (u != null && u.id == id) return u.name;
            return id;
        }

        // One stat of one thing: who it is for, the words ("-30% cost") and whether that is good for the owner.
        struct Mod { public string Who, Words; public int Tone; }

        static void Add(List<Mod> mods, string who, int percent, string stat, bool moreIsGood)
        {
            if (percent == 0) return;
            mods.Add(new Mod { Who = who, Words = Pct(percent) + " " + stat, Tone = (percent > 0) == moreIsGood ? 1 : -1 });
        }

        static void AddBuilding(List<Mod> mods, string who, BuildingMod m)
        {
            if (m == null) return;
            Add(mods, who, m.cost, "cost", false);
            Add(mods, who, m.buildTime, "build time", false);
            Add(mods, who, m.hp, "health", true);
            Add(mods, who, m.strength, "damage", true);
        }

        static void AddUnit(List<Mod> mods, string who, UnitMod m)
        {
            if (m == null) return;
            Add(mods, who, m.hp, "health", true);
            Add(mods, who, m.damage, "damage", true);
            Add(mods, who, m.speed, "speed", true);
            Add(mods, who, m.cost, "cost", false);
        }

        /// <summary>
        /// A faction's builder bonuses as chips with their numbers, straight from factions.json: things that share a
        /// change share a chip ("Tesla Workshop, Smithy: -25% cost"), and good and bad changes never share one.
        /// </summary>
        public static List<SetupChip> FactionChips(FactionDef f, GameDefs d)
        {
            var chips = new List<SetupChip>();
            if (f == null) return chips;
            var mods = new List<Mod>();
            AddBuilding(mods, "All buildings", f.allBuildings);
            if (f.buildings != null) foreach (var b in f.buildings) if (b != null) AddBuilding(mods, BuildingName(d, b.id), b);
            AddUnit(mods, "All fighters", f.allUnits);
            if (f.units != null)
                foreach (var u in f.units)
                    if (u != null) AddUnit(mods, u.id == f.changedUnit && !string.IsNullOrEmpty(f.changedUnitName) ? f.changedUnitName : UnitName(d, u.id), u);

            // Things with the same change become one name list; then one chip per name list and tone.
            var whos = new List<string>(); var words = new List<string>(); var tones = new List<int>();
            foreach (var m in mods)
            {
                int at = -1;
                for (int i = 0; i < words.Count; i++) if (words[i] == m.Words && tones[i] == m.Tone) { at = i; break; }
                if (at < 0) { whos.Add(m.Who); words.Add(m.Words); tones.Add(m.Tone); }
                else whos[at] += ", " + m.Who;
            }
            for (int i = 0; i < whos.Count; i++)
            {
                if (whos[i] == null) continue;
                string all = words[i];
                for (int j = i + 1; j < whos.Count; j++)
                    if (whos[j] == whos[i] && tones[j] == tones[i]) { all += ", " + words[j]; whos[j] = null; }
                chips.Add(new SetupChip(whos[i] + ": " + all, tones[i]));
            }

            if (f.growthPercent != 0) chips.Add(new SetupChip("Town growth " + Pct(f.growthPercent), f.growthPercent > 0 ? 1 : -1));
            if (f.wallRefundPercent != 0) chips.Add(new SetupChip("Town walls: " + f.wallRefundPercent + "% of the price back", 1));
            if (f.gatherReach != 0) chips.Add(new SetupChip("Haulers hand over " + Tiles(f.gatherReach) + " tiles further out", f.gatherReach > 0 ? 1 : -1));
            if (f.carryPercent != 0) chips.Add(new SetupChip("Haulers carry " + Pct(f.carryPercent), f.carryPercent > 0 ? 1 : -1));
            if (f.wagonHpPercent != 0) chips.Add(new SetupChip("Supply wagon " + Pct(f.wagonHpPercent) + " health", f.wagonHpPercent > 0 ? 1 : -1));
            if (f.scrapRadius > 0 && (f.scrapUnitGold > 0 || f.scrapBuildingPercent > 0))
            {
                var parts = new List<string>();
                if (f.scrapUnitGold > 0) parts.Add(f.scrapUnitGold + " gold a unit");
                if (f.scrapBuildingPercent > 0) parts.Add(f.scrapBuildingPercent + "% of a building's cost");
                chips.Add(new SetupChip("Scrap within " + f.scrapRadius + " tiles of the hall: " + string.Join(", ", parts), 1));
            }
            return chips;
        }

        // Milli-tiles as tiles: 1500 is "1.5".
        static string Tiles(int milli)
        {
            int tenths = Mathf.RoundToInt(milli / 100f);
            return tenths % 10 == 0 ? (tenths / 10).ToString() : (tenths / 10) + "." + Mathf.Abs(tenths % 10);
        }

        /// <summary>Ticks as a clock: 1200 ticks is "2:00".</summary>
        public static string Clock(int ticks)
        {
            int s = Mathf.Max(0, Mathf.RoundToInt(ticks * MatchRunner.TickSeconds));
            return (s / 60) + ":" + (s % 60).ToString("00");
        }

        /// <summary>
        /// What the generated map itself shows that its chips do not already say: its size and the ground that bites
        /// (ice, lava, fords, a railway). <paramref name="said"/> are the chips already on the card.
        /// </summary>
        public static List<SetupChip> MapChips(MapDef map, List<string> said)
        {
            var chips = new List<SetupChip>();
            if (map == null) return chips;
            chips.Add(new SetupChip(map.Width + " x " + map.Height + " tiles", 0));
            bool ice = false, lava = false, ford = false;
            if (map.Tiles != null)
                foreach (var t in map.Tiles)
                {
                    if (t == Sim.Terrain.Ice) ice = true;
                    else if (t == Sim.Terrain.Lava) lava = true;
                    else if (t == Sim.Terrain.Ford) ford = true;
                }
            if (ice && !Said(said, "ice", "frozen")) chips.Add(new SetupChip("Ice", -1));
            if (lava && !Said(said, "lava")) chips.Add(new SetupChip("Lava", -1));
            if (ford && !Said(said, "ford", "shallows", "wade")) chips.Add(new SetupChip("Fords", 0));
            if (map.Arroyo != null && map.Arroyo.Length > 1 && !Said(said, "train", "rail")) chips.Add(new SetupChip("Railway", -1));
            return chips;
        }

        static bool Said(List<string> said, params string[] words)
        {
            if (said == null) return false;
            foreach (var s in said)
                foreach (var w in words)
                    if (s != null && s.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            return false;
        }

        /// <summary>Whether a map chip names ground that hurts or slows (drawn in the hazard colour).</summary>
        public static bool Hazard(string chip)
        {
            return Said(new List<string> { chip }, "ice", "frozen", "lava", "deep snow", "snowdrift", "train", "rail", "monster", "night");
        }

        /// <summary>A chip as a label: sk-chip, with --good or --bad by tone.</summary>
        public static Label Chip(SetupChip c, VisualElement parent)
        {
            return MenuUi.Text(c.Text, "sk-chip" + (c.Tone > 0 ? " sk-chip--good" : c.Tone < 0 ? " sk-chip--bad" : ""), parent);
        }
    }

    /// <summary>
    /// A people's portrait for its poster, drawn in code: a bust on a sepia plate, told apart by outline (a wide hat,
    /// long ears, tusks under a bowler, a beard under a fur cap). A race this file does not know gets the plain bust.
    /// </summary>
    public sealed class RaceBust : VisualElement
    {
        readonly string race;

        public RaceBust(string raceId)
        {
            race = raceId ?? "";
            pickingMode = PickingMode.Ignore;
            AddToClassList("sk-bust");
            generateVisualContent += Paint;
        }

        Rect box;

        Vector2 P(float x, float y) { return new Vector2(box.xMin + x * box.width, box.yMin + y * box.height); }

        void Poly(Painter2D p, Color c, params float[] xy)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(P(xy[0], xy[1]));
            for (int i = 2; i + 1 < xy.Length; i += 2) p.LineTo(P(xy[i], xy[i + 1]));
            p.ClosePath();
            p.Fill();
        }

        // Ancient Elves: white hair parted over the brow, a gold circlet with a star point, a blue stone, gold at the collar.
        void Circlet(Painter2D p, Color gold)
        {
            Poly(p, Palette.Snow, 0.325f, 0.46f, 0.335f, 0.35f, 0.42f, 0.28f, 0.5f, 0.27f, 0.5f, 0.31f, 0.40f, 0.36f);
            Poly(p, Palette.Snow, 0.675f, 0.46f, 0.665f, 0.35f, 0.58f, 0.28f, 0.5f, 0.27f, 0.5f, 0.31f, 0.60f, 0.36f);
            Poly(p, gold, 0.325f, 0.36f, 0.5f, 0.385f, 0.675f, 0.36f, 0.675f, 0.39f, 0.5f, 0.42f, 0.325f, 0.39f);
            Poly(p, gold, 0.46f, 0.39f, 0.5f, 0.20f, 0.54f, 0.39f);
            Poly(p, gold, 0.385f, 0.37f, 0.40f, 0.29f, 0.425f, 0.38f);
            Poly(p, gold, 0.615f, 0.37f, 0.60f, 0.29f, 0.575f, 0.38f);
            Poly(p, new Color(0.31f, 0.76f, 0.97f), 0.5f, 0.34f, 0.525f, 0.39f, 0.5f, 0.44f, 0.475f, 0.39f);
            Poly(p, gold, 0.38f, 0.70f, 0.42f, 0.70f, 0.5f, 0.87f, 0.58f, 0.70f, 0.62f, 0.70f, 0.5f, 0.93f);
        }

        void Disc(Painter2D p, Color c, float x, float y, float r, float from = 0f, float to = 360f)
        {
            p.fillColor = c;
            p.BeginPath();
            p.Arc(P(x, y), r * box.width, from, to);
            p.ClosePath();
            p.Fill();
        }

        // Hag Covens: a frilled bonnet round the face, a long nose, the shawl's tied knot and a lantern held up beside it.
        void Bonnet(Painter2D p, Color skin)
        {
            Color frill = new Color(0.89f, 0.86f, 0.80f), fold = new Color(0.72f, 0.68f, 0.60f), glow = Palette.HagGlow, iron = new Color(0.17f, 0.15f, 0.14f);
            for (int i = 0; i < 9; i++)
            {
                float a = Mathf.PI * (0.92f + i * 0.145f);
                Disc(p, i % 2 == 0 ? frill : fold, 0.5f + Mathf.Cos(a) * 0.215f, 0.45f + Mathf.Sin(a) * 0.225f, 0.06f);
            }
            Poly(p, fold, 0.31f, 0.50f, 0.345f, 0.30f, 0.43f, 0.23f, 0.57f, 0.23f, 0.655f, 0.30f, 0.69f, 0.50f, 0.64f, 0.40f, 0.57f, 0.335f, 0.43f, 0.335f, 0.36f, 0.40f);
            Poly(p, frill, 0.335f, 0.56f, 0.38f, 0.60f, 0.49f, 0.685f, 0.47f, 0.72f, 0.35f, 0.64f);
            Poly(p, frill, 0.665f, 0.56f, 0.62f, 0.60f, 0.51f, 0.685f, 0.53f, 0.72f, 0.65f, 0.64f);
            Poly(p, new Color(skin.r * 0.82f, skin.g * 0.84f, skin.b * 0.78f), 0.485f, 0.46f, 0.52f, 0.46f, 0.555f, 0.565f, 0.50f, 0.555f); // the nose
            Poly(p, new Color(0.30f, 0.20f, 0.16f), 0.435f, 0.585f, 0.50f, 0.60f, 0.575f, 0.575f, 0.50f, 0.615f); // a small sweet smile
            Poly(p, iron, 0.80f, 0.44f, 0.83f, 0.44f, 0.83f, 0.54f, 0.80f, 0.54f);
            Disc(p, new Color(glow.r, glow.g, glow.b, 0.28f), 0.815f, 0.62f, 0.12f);
            Poly(p, glow, 0.77f, 0.555f, 0.86f, 0.555f, 0.845f, 0.69f, 0.785f, 0.69f);
            Poly(p, iron, 0.755f, 0.53f, 0.875f, 0.53f, 0.86f, 0.56f, 0.77f, 0.56f);
            Poly(p, iron, 0.775f, 0.685f, 0.855f, 0.685f, 0.87f, 0.715f, 0.76f, 0.715f);
        }

        void Paint(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (float.IsNaN(r.width) || r.width < 8f || r.height < 8f) return;
            float s = Mathf.Min(r.width, r.height);
            box = new Rect(r.center.x - s * 0.5f, r.center.y - s * 0.5f, s, s);
            var p = ctx.painter2D;

            Color skin = Palette.Skin, coat = new Color(0.30f, 0.36f, 0.43f), hat = new Color(0.24f, 0.15f, 0.09f), band = new Color(0.48f, 0.14f, 0.09f);
            if (race == "elf") { skin = Palette.SkinElf; coat = new Color(0.25f, 0.38f, 0.27f); hat = new Color(0.20f, 0.26f, 0.18f); band = new Color(0.81f, 0.65f, 0.30f); }
            else if (race == "orc") { skin = Palette.SkinOrc; coat = new Color(0.42f, 0.22f, 0.13f); hat = new Color(0.13f, 0.10f, 0.08f); band = new Color(0.81f, 0.65f, 0.30f); }
            else if (race == "glacian") { skin = Palette.SkinGlacian; coat = new Color(0.27f, 0.35f, 0.47f); hat = new Color(0.86f, 0.90f, 0.93f); band = new Color(0.55f, 0.66f, 0.76f); }
            else if (race == "ancient_elf") { skin = Palette.SkinElf; coat = Palette.Lapis; hat = Palette.Snow; band = Palette.GoldFleck; }
            else if (race == "hag") { skin = Palette.SkinHag; coat = Palette.HagShawl; } // Hag Covens
            var shade = new Color(skin.r * 0.78f, skin.g * 0.76f, skin.b * 0.74f);
            var ink = new Color(0.17f, 0.11f, 0.07f);
            bool orc = race == "orc";

            // The plate: a dark wooden frame round an evening sky with the sun behind the head.
            Poly(p, new Color(0.20f, 0.12f, 0.07f), 0f, 0f, 1f, 0f, 1f, 1f, 0f, 1f);
            Poly(p, new Color(0.60f, 0.38f, 0.21f), 0.05f, 0.05f, 0.95f, 0.05f, 0.95f, 0.95f, 0.05f, 0.95f);
            Disc(p, new Color(0.77f, 0.54f, 0.29f), 0.5f, 0.47f, 0.36f);

            if (race == "elf") Poly(p, new Color(0.88f, 0.80f, 0.55f), 0.31f, 0.36f, 0.69f, 0.36f, 0.73f, 0.80f, 0.27f, 0.80f); // long hair
            bool ancient = race == "ancient_elf";
            if (ancient) Poly(p, Palette.Snow, 0.30f, 0.40f, 0.40f, 0.27f, 0.60f, 0.27f, 0.70f, 0.40f, 0.74f, 0.88f, 0.26f, 0.88f); // white hair, loose
            float w = orc ? 0.07f : 0f;
            Poly(p, coat, 0.10f - w, 0.95f, 0.17f - w, 0.80f, 0.38f, 0.70f, 0.62f, 0.70f, 0.83f + w, 0.80f, 0.90f + w, 0.95f);
            Poly(p, new Color(coat.r * 0.7f, coat.g * 0.7f, coat.b * 0.7f), 0.44f, 0.72f, 0.56f, 0.72f, 0.50f, 0.90f); // collar
            Poly(p, shade, 0.44f, 0.58f, 0.56f, 0.58f, 0.56f, 0.73f, 0.44f, 0.73f);
            if (race == "elf" || ancient)
            {
                Poly(p, skin, 0.345f, 0.43f, 0.22f, 0.30f, 0.35f, 0.52f);
                Poly(p, skin, 0.655f, 0.43f, 0.78f, 0.30f, 0.65f, 0.52f);
            }
            Disc(p, skin, 0.5f, 0.47f, orc ? 0.19f : 0.17f);
            Disc(p, ink, 0.435f, 0.47f, 0.02f);
            Disc(p, ink, 0.565f, 0.47f, 0.02f);

            if (orc)
            {
                var ivory = new Color(0.95f, 0.92f, 0.80f);
                Poly(p, ivory, 0.40f, 0.60f, 0.425f, 0.50f, 0.45f, 0.60f);
                Poly(p, ivory, 0.55f, 0.60f, 0.575f, 0.50f, 0.60f, 0.60f);
                Disc(p, hat, 0.5f, 0.36f, 0.17f, 180f, 360f); // a bowler
                Poly(p, hat, 0.27f, 0.345f, 0.73f, 0.345f, 0.71f, 0.385f, 0.29f, 0.385f);
                Poly(p, band, 0.335f, 0.315f, 0.665f, 0.315f, 0.665f, 0.345f, 0.335f, 0.345f);
            }
            else if (ancient) Circlet(p, band);
            else if (race == "hag") Bonnet(p, skin);
            else if (race == "glacian")
            {
                var beard = new Color(0.93f, 0.96f, 0.98f);
                Poly(p, beard, 0.34f, 0.50f, 0.42f, 0.545f, 0.58f, 0.545f, 0.66f, 0.50f, 0.62f, 0.72f, 0.50f, 0.84f, 0.38f, 0.72f);
                Disc(p, hat, 0.5f, 0.40f, 0.19f, 180f, 360f); // a fur cap
                Poly(p, band, 0.30f, 0.37f, 0.70f, 0.37f, 0.70f, 0.42f, 0.30f, 0.42f);
            }
            else
            {
                bool elf = race == "elf";
                float top = elf ? 0.24f : 0.17f, brim = elf ? 0.30f : 0.33f;
                Poly(p, hat, 0.36f, 0.37f, 0.385f, top, 0.5f, top + 0.03f, 0.615f, top, 0.64f, 0.37f); // the crown
                Poly(p, band, 0.365f, 0.33f, 0.635f, 0.33f, 0.64f, 0.37f, 0.36f, 0.37f);
                p.fillColor = hat; // the brim, a flat lens
                p.BeginPath();
                p.MoveTo(P(0.5f - brim, 0.375f));
                p.BezierCurveTo(P(0.5f - brim * 0.6f, 0.43f), P(0.5f + brim * 0.6f, 0.43f), P(0.5f + brim, 0.375f));
                p.BezierCurveTo(P(0.5f + brim * 0.6f, 0.345f), P(0.5f - brim * 0.6f, 0.345f), P(0.5f - brim, 0.375f));
                p.ClosePath();
                p.Fill();
                if (elf) Poly(p, new Color(0.93f, 0.90f, 0.80f), 0.60f, 0.33f, 0.74f, 0.10f, 0.78f, 0.13f, 0.645f, 0.34f); // a feather
            }
        }
    }

    /// <summary>A weather's mark, drawn in code: a sun for clear skies and heat, a flake for snow, a bolt, a funnel, drops, ash, fog bars; a cloud for any other.</summary>
    public sealed class WeatherGlyph : VisualElement
    {
        string id;
        WeatherDef def;

        public WeatherGlyph(WeatherDef w)
        {
            def = w;
            id = w != null ? w.id ?? "" : "";
            pickingMode = PickingMode.Ignore;
            AddToClassList("sk-glyph");
            generateVisualContent += Paint;
        }

        void Paint(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (float.IsNaN(r.width) || r.width < 6f || r.height < 6f) return;
            float s = Mathf.Min(r.width, r.height);
            var c = r.center;
            var p = ctx.painter2D;
            var col = resolvedStyle.color;
            p.strokeColor = col; p.fillColor = col;
            p.lineWidth = Mathf.Max(1.5f, s * 0.09f);
            p.lineCap = LineCap.Round;

            bool lightning = def != null && def.lightningEveryTicks > 0, wind = def != null && def.windPush > 0;
            if (def == null || id == "heat")
            {
                p.BeginPath(); p.Arc(c, s * 0.2f, 0f, 360f);
                if (def != null) p.Fill(); else p.Stroke();
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI / 4f;
                    var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    Line(p, c + d * s * 0.31f, c + d * s * 0.44f);
                }
            }
            else if (id == "snow" || id == "snowfall")
            {
                for (int i = 0; i < 3; i++)
                {
                    float a = i * Mathf.PI / 3f + Mathf.PI / 2f;
                    var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a));
                    Line(p, c - d * s * 0.42f, c + d * s * 0.42f);
                }
            }
            else if (wind || id == "twister")
            {
                for (int i = 0; i < 4; i++)
                {
                    float half = s * (0.42f - i * 0.1f), y = c.y - s * 0.33f + i * s * 0.22f;
                    Line(p, new Vector2(c.x - half + i * s * 0.04f, y), new Vector2(c.x + half + i * s * 0.04f, y));
                }
            }
            else if (id == "fog" || id == "dust")
            {
                for (int i = 0; i < 4; i++)
                {
                    float y = c.y - s * 0.33f + i * s * 0.22f, shift = (i % 2 == 0 ? -1f : 1f) * s * 0.08f;
                    Line(p, new Vector2(c.x - s * 0.34f + shift, y), new Vector2(c.x + s * 0.34f + shift, y));
                }
            }
            else
            {
                // A cloud, and under it what it drops.
                var top = new Vector2(c.x, c.y - s * 0.14f);
                p.BeginPath(); p.Arc(top + new Vector2(-s * 0.17f, s * 0.04f), s * 0.15f, 0f, 360f); p.Fill();
                p.BeginPath(); p.Arc(top + new Vector2(s * 0.02f, -s * 0.05f), s * 0.2f, 0f, 360f); p.Fill();
                p.BeginPath(); p.Arc(top + new Vector2(s * 0.2f, s * 0.05f), s * 0.14f, 0f, 360f); p.Fill();
                float y0 = c.y + s * 0.16f, y1 = c.y + s * 0.42f;
                if (lightning)
                {
                    p.BeginPath();
                    p.MoveTo(new Vector2(c.x + s * 0.06f, y0 - s * 0.04f)); p.LineTo(new Vector2(c.x - s * 0.1f, y0 + s * 0.14f));
                    p.LineTo(new Vector2(c.x + s * 0.02f, y0 + s * 0.14f)); p.LineTo(new Vector2(c.x - s * 0.06f, y1 + s * 0.04f));
                    p.Stroke();
                }
                else if (id == "ash")
                {
                    for (int i = 0; i < 5; i++)
                    {
                        p.BeginPath(); p.Arc(new Vector2(c.x - s * 0.26f + i * s * 0.13f, i % 2 == 0 ? y0 + s * 0.04f : y1 - s * 0.04f), s * 0.04f, 0f, 360f); p.Fill();
                    }
                }
                else if (id == "rain")
                {
                    for (int i = 0; i < 3; i++)
                    {
                        float x = c.x - s * 0.18f + i * s * 0.2f;
                        Line(p, new Vector2(x + s * 0.04f, y0), new Vector2(x - s * 0.04f, y1));
                    }
                }
            }
        }

        static void Line(Painter2D p, Vector2 a, Vector2 b) { p.BeginPath(); p.MoveTo(a); p.LineTo(b); p.Stroke(); }
    }
}
