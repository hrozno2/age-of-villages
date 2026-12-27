using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The HUD v2 look shared by every chunk: team colours (ally rust orange, enemy sky blue, neutral bone), the side
    /// names, and which icon class (HudIcons.uss) stands for a hero, its ability, an item family or a building
    /// category. Team never depends on hue alone: allies are round, enemies square (the "ally"/"enemy" classes).
    /// </summary>
    public static class HudArt
    {
        public static readonly Color Ally = Hex(0xE0702E), AllyLight = Hex(0xF5A266), AllyDark = Hex(0x8C3E17);
        public static readonly Color Enemy = Hex(0x3D86D6), EnemyLight = Hex(0x9CC4F0), EnemyDark = Hex(0x1F4E86);
        public static readonly Color Neutral = Hex(0xD9C9A0), NeutralDark = Hex(0x8A7A55);
        public static readonly Color Cream = Hex(0xF4E7CA), Brass = Hex(0xC9A043), Noon = Hex(0xE8A33A);
        public static readonly Color Fallen = new Color(0.55f, 0.52f, 0.48f, 1f);

        /// <summary>
        /// Which of the two sides a seat fights on: itself with two seats; on a map with more (the final battle) the enemy
        /// is seat 1 and every further seat is allied with seat 0, the player's. The view's one place for it: the rules
        /// ask Sides.Hostile.
        /// </summary>
        public static int Team(int owner) { return owner > 1 && owner < Sides.MaxSeats ? 0 : owner; }

        /// <summary>The viewer's own town or a town allied with it.</summary>
        public static bool Friend(int owner, int viewer) { return owner >= 0 && Team(owner) == Team(viewer); }

        /// <summary>The colour of a side as the human sees it: its own side is the ally colour, whoever it plays.</summary>
        public static Color Side(int owner, int viewer)
        {
            if (owner == viewer) return Ally;
            if (owner == 0 || owner == 1) return Enemy;
            if (Friend(owner, viewer)) return Palette.Team(owner);
            return Neutral;
        }

        public static Color SideLight(int owner, int viewer)
        {
            if (owner == viewer) return AllyLight;
            if (owner == 0 || owner == 1) return EnemyLight;
            if (Friend(owner, viewer)) return Color.Lerp(Palette.Team(owner), Color.white, 0.35f);
            return Neutral;
        }

        /// <summary>The side's name in the HUD: the Posse is yours, the Ambush theirs.</summary>
        public static string SideName(int owner, int viewer) { return owner == viewer ? "Posse" : Friend(owner, viewer) ? "Allies" : "Ambush"; }

        /// <summary>"ally" or "enemy", the class that sets ring or square frames and the side colour.</summary>
        public static string SideClass(int owner, int viewer) { return Friend(owner, viewer) ? "ally" : "enemy"; }

        public static string Portrait(GameDefs d, int heroDef)
        {
            var id = HeroId(d, heroDef);
            switch (id)
            {
                case "marshal": case "preacher": case "tinkerer": case "prospector": case "outlaw":
                case "wrangler": case "sapper": case "sawbones":
                case "drifter": case "singer": case "riverpirate": case "peacekeeper": case "wantedman": case "smith": case "oathkeeper": return "icon-p-" + id;
                default: return "icon-i-people";
            }
        }

        public static string Ability(GameDefs d, int heroDef)
        {
            switch (HeroId(d, heroDef))
            {
                case "marshal": case "wantedman": return "icon-ab-fan";
                case "preacher": case "singer": case "oathkeeper": return "icon-ab-hymn";
                case "tinkerer": case "drifter": return "icon-ab-chain";
                case "prospector": return "icon-ab-dyn";
                case "outlaw": case "riverpirate": return "icon-ab-ambush";
                case "wrangler": case "peacekeeper": return "icon-ab-lasso";
                case "sapper": return "icon-ab-keg";
                case "smith": return "icon-ab-hammer";
                case "sawbones": return "icon-ab-surgery";
                default: return "icon-i-sun";
            }
        }

        public static string Category(string category)
        {
            switch (category)
            {
                case "Economy": return "icon-c-eco";
                case "Military": return "icon-c-mil";
                case "Defence": return "icon-f-def";
                case "Support": return "icon-c-sup";
                case "Shop": return "icon-c-shop";
                case "Special": return "icon-i-sun";
                default: return "icon-i-hall";
            }
        }

        public static string ShortName(string heroName)
        {
            if (string.IsNullOrEmpty(heroName)) return "";
            return heroName.StartsWith("The ") ? heroName.Substring(4) : heroName;
        }

        /// <summary>
        /// Each hero's own colour, the one their portrait's backdrop, role badge and roster band carry: by role, and
        /// never either side's orange or blue (gold carry, violet support, cyan mage, steel tank, crimson roamer, rose
        /// diver, olive siege, ivory healer).
        /// </summary>
        public static Color HeroColour(string heroId)
        {
            switch (heroId)
            {
                case "marshal": return Hex(0xD9A63A);
                case "preacher": return Hex(0x9466C2);
                case "tinkerer": return Hex(0x35B9CC);
                case "prospector": return Hex(0x8C98A4);
                case "outlaw": return Hex(0xC2343E);
                case "wrangler": return Hex(0xD2589E);
                case "sapper": return Hex(0x93A043);
                case "sawbones": return Hex(0xEDE6D6);
                case "drifter": return Hex(0x5B7BD0);
                case "singer": return Hex(0xB07AC8);
                case "riverpirate": return Hex(0x3FA58C);
                case "peacekeeper": return Hex(0xB9C4CF);
                case "wantedman": return Hex(0xA8744A);
                case "smith": return Hex(0xD08050);
                case "oathkeeper": return Hex(0xF0D27A);
                default: return Neutral;
            }
        }

        /// <summary>The hero's role as the HUD names it ("Carry", "Tank"), from the defs.</summary>
        public static string RoleName(GameDefs d, int heroDef)
        {
            var role = d != null && d.heroes != null && heroDef >= 0 && heroDef < d.heroes.Count ? d.heroes[heroDef].role : null;
            return string.IsNullOrEmpty(role) ? "" : char.ToUpperInvariant(role[0]) + role.Substring(1);
        }

        /// <summary>The hero's role as what it does, for the core game's cards.</summary>
        public static string RoleWords(GameDefs d, int heroDef)
        {
            switch (RoleName(d, heroDef))
            {
                case "Tank": return "Takes the hits for the others";
                case "Carry": return "Weak early, deadly with good items";
                case "Mage": return "Hits groups with magic";
                case "Healer": return "Heals friends";
                case "Support": return "Makes friends stronger";
                case "Diver": return "Jumps on enemy heroes";
                case "Roamer": return "Walks between the trails";
                case "Siege": return "Breaks towers";
                default: return RoleName(d, heroDef);
            }
        }

        public static string HeroId(GameDefs d, int heroDef)
        {
            return d != null && d.heroes != null && heroDef >= 0 && heroDef < d.heroes.Count ? d.heroes[heroDef].id : "";
        }

        /// <summary>A plain element with an icon class, ignoring the pointer.</summary>
        public static VisualElement Icon(string iconClass, string extraClass = null)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            e.AddToClassList("icon");
            if (!string.IsNullOrEmpty(iconClass)) e.AddToClassList(iconClass);
            if (!string.IsNullOrEmpty(extraClass)) e.AddToClassList(extraClass);
            return e;
        }

        public static Label Text(string text, string cls, VisualElement parent = null, string name = null)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            if (name != null) l.name = name;
            if (!string.IsNullOrEmpty(cls)) foreach (var c in cls.Split(' ')) l.AddToClassList(c);
            if (parent != null) parent.Add(l);
            return l;
        }

        public static VisualElement Box(string cls, VisualElement parent = null, string name = null)
        {
            var e = new VisualElement { pickingMode = PickingMode.Ignore };
            if (name != null) e.name = name;
            if (!string.IsNullOrEmpty(cls)) foreach (var c in cls.Split(' ')) e.AddToClassList(c);
            if (parent != null) parent.Add(e);
            return e;
        }

        /// <summary>Seconds as m:ss.</summary>
        public static string Clock(int seconds)
        {
            if (seconds < 0) seconds = 0;
            return (seconds / 60) + ":" + (seconds % 60).ToString("00");
        }

        public static int Seconds(int ticks) { return (ticks + 9) / 10; }

        static Color Hex(int rgb)
        {
            return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, 1f);
        }
    }
}
