using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Action and building icons drawn in code with Painter2D (no image files): one simple Western glyph per key, in
    /// one tint. <see cref="Keys"/> lists every key; an unknown key draws a plain brass star. Used by the building
    /// panel's action row, the hover cards, the hero cards' needs and the market buttons on the resource bar.
    /// </summary>
    public sealed class DrawnIcon : VisualElement
    {
        public static readonly string[] Keys =
        {
            "level", "tier", "research", "upgrade", "repair", "wall", "fortify", "outpost", "escort", "buy", "sell",
            "craft", "board", "boon", "docsoffice", "chapel", "trainingyard", "stagecoach", "telegraph", "bank", "trade",
            "workers", "building", "up", "down", "even", "check",
            "bathhouse", "apothecary", "clocktower", "livery", "powderhouse", "waterwagon", "ammocrate", "hitchingpost", // wells
            "plan", "like", "quest", "set", "pair", // loop-town
            // match screen redesign: the build cards are pictures, so every building has its own
            "house", "farm", "homestead", "windmill", "sawmill", "lumbercamp", "goldmine", "mine", "depot", "saloon", "generator",
            "sheriff", "range", "stable", "teslaworkshop", "watchtower", "gatlingtower", "sharpshootertower", "gate", "freightdepot",
            "scrappost", "switchhouse", "croupierspost", "lightningrod", "brazier", "patch", "dynamite", "bugle", "lastround",
            "stat-damage", "stat-armor", "stat-hp", "stat-speed", "stat-range", "stat-output", "stat-growth", "stat-tower", // playtest 4: one per kind of research
            "stat-power", "stat-aspeed", "stat-haste", "stat-ward", "stat-mana", // the core game's fighting stats
            // the Hero Shop's items by their ids ("lightningrod" is above), and the picture of a shelf for an id without one
            "squirrelrifle", "primer", "horseshoe", "trailknife", "hairtrigger", "snakeoil", "canteen", "dustercoat", "leathervest", "wovencharm", "spurs",
            "ironstirrups", "charmboots", "rowelspurs", "courierboots", "pearlgrips", "leechjar", "telegraphkey", "buffalocoat",
            "hangmanrifle", "undertakersflask", "safecracker", "buffalogun", "scattergun", "ponyexpress", "nitrocrate", "galvanicpistol", "lightningcoil",
            "assayersacid", "pinebox", "doctorsbag", "ironclad", "cactuscoat", "prairiequilt", "ballandchain",
            "item-attack", "item-magic", "item-defence", "item-support", "item-boots",
            // the core screen: its build bar is glyphs, one per building of the core game
            "church", "hearth", "cauldron", "hawkhouse", "wagonworks", "skydock", "cartridgeworks", "tonicshop", "gunworks", "foundry",
            "railstation", "brawlpit", "riflelodge", "grove", "quarry", "timbermill", "oremill", "stonecutter", "campfire",
        };

        string key;
        Color tint;

        public DrawnIcon(string key, Color? tint = null)
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("drawn-icon");
            this.key = key;
            this.tint = tint ?? HudArt.Cream;
            generateVisualContent += Draw;
        }

        public string Key { get { return key; } }

        public void Set(string newKey, Color? newTint = null)
        {
            var t = newTint ?? tint;
            if (newKey == key && t == tint) return;
            key = newKey; tint = t;
            MarkDirtyRepaint();
        }

        /// <summary>Whether a key has its own drawing (else the star).</summary>
        public static bool Known(string key) { return System.Array.IndexOf(Keys, key) >= 0; }

        void Draw(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (r.width <= 1f || r.height <= 1f) return;
            float s = Mathf.Min(r.width, r.height);
            var o = new Vector2(r.x + (r.width - s) * 0.5f, r.y + (r.height - s) * 0.5f);
            var p = ctx.painter2D;
            p.strokeColor = tint;
            p.fillColor = tint;
            p.lineWidth = Mathf.Max(1.2f, s * 0.085f);
            p.lineCap = LineCap.Round;
            p.lineJoin = LineJoin.Round;
            System.Func<float, float, Vector2> P = (x, y) => o + new Vector2(x * s, y * s);
            switch (key)
            {
                case "level": // two chevrons up
                    Line(p, P(0.22f, 0.55f), P(0.5f, 0.3f), P(0.78f, 0.55f));
                    Line(p, P(0.22f, 0.78f), P(0.5f, 0.53f), P(0.78f, 0.78f));
                    break;
                case "tier": // the hall: roof, body, flag
                    Poly(p, true, P(0.15f, 0.48f), P(0.5f, 0.22f), P(0.85f, 0.48f));
                    Rect(p, 0.24f, 0.48f, 0.52f, 0.36f, P, false);
                    Line(p, P(0.5f, 0.22f), P(0.5f, 0.06f));
                    Poly(p, true, P(0.5f, 0.06f), P(0.7f, 0.11f), P(0.5f, 0.16f));
                    break;
                case "research": // a flask
                    Line(p, P(0.4f, 0.12f), P(0.6f, 0.12f));
                    Poly(p, false, P(0.43f, 0.12f), P(0.43f, 0.4f), P(0.2f, 0.85f), P(0.8f, 0.85f), P(0.57f, 0.4f), P(0.57f, 0.12f));
                    Poly(p, true, P(0.3f, 0.66f), P(0.7f, 0.66f), P(0.78f, 0.82f), P(0.22f, 0.82f));
                    break;
                case "upgrade": // a tower with an arrow up
                    Rect(p, 0.18f, 0.4f, 0.36f, 0.48f, P, false);
                    Line(p, P(0.18f, 0.4f), P(0.18f, 0.3f), P(0.27f, 0.3f), P(0.27f, 0.4f), P(0.36f, 0.4f), P(0.36f, 0.3f), P(0.45f, 0.3f), P(0.45f, 0.4f), P(0.54f, 0.4f), P(0.54f, 0.3f));
                    Line(p, P(0.76f, 0.85f), P(0.76f, 0.15f));
                    Line(p, P(0.62f, 0.3f), P(0.76f, 0.15f), P(0.9f, 0.3f));
                    break;
                case "repair": // a hammer
                    Line(p, P(0.25f, 0.85f), P(0.62f, 0.38f));
                    Poly(p, true, P(0.45f, 0.22f), P(0.7f, 0.08f), P(0.9f, 0.32f), P(0.66f, 0.48f));
                    break;
                case "wall": // palisade stakes
                    for (int i = 0; i < 4; i++)
                    {
                        float x = 0.14f + i * 0.19f;
                        Poly(p, true, P(x, 0.88f), P(x, 0.35f), P(x + 0.07f, 0.18f), P(x + 0.14f, 0.35f), P(x + 0.14f, 0.88f));
                    }
                    break;
                case "fortify": // a shield with a bar
                    Poly(p, false, P(0.5f, 0.1f), P(0.85f, 0.22f), P(0.8f, 0.58f), P(0.5f, 0.9f), P(0.2f, 0.58f), P(0.15f, 0.22f));
                    Line(p, P(0.5f, 0.25f), P(0.5f, 0.75f));
                    Line(p, P(0.3f, 0.42f), P(0.7f, 0.42f));
                    break;
                case "outpost": // a flag beside a tent
                    Line(p, P(0.25f, 0.9f), P(0.25f, 0.1f));
                    Poly(p, true, P(0.25f, 0.1f), P(0.55f, 0.2f), P(0.25f, 0.3f));
                    Poly(p, false, P(0.42f, 0.9f), P(0.66f, 0.5f), P(0.9f, 0.9f));
                    Line(p, P(0.66f, 0.9f), P(0.66f, 0.68f));
                    break;
                case "escort": // a wagon with a guard star
                    Rect(p, 0.12f, 0.38f, 0.62f, 0.26f, P, false);
                    Circle(p, P(0.28f, 0.76f), 0.1f * s, false);
                    Circle(p, P(0.6f, 0.76f), 0.1f * s, false);
                    Star(p, P(0.82f, 0.26f), 0.14f * s);
                    break;
                case "buy": // coin with a plus
                case "sell": // coin with a minus
                    Circle(p, P(0.5f, 0.5f), 0.36f * s, false);
                    Line(p, P(0.32f, 0.5f), P(0.68f, 0.5f));
                    if (key == "buy") Line(p, P(0.5f, 0.32f), P(0.5f, 0.68f));
                    break;
                case "craft": // an anvil
                    Poly(p, true, P(0.1f, 0.32f), P(0.78f, 0.32f), P(0.9f, 0.42f), P(0.62f, 0.5f), P(0.6f, 0.66f), P(0.74f, 0.82f), P(0.26f, 0.82f), P(0.4f, 0.66f), P(0.38f, 0.5f), P(0.22f, 0.46f));
                    break;
                case "board": // three columns of tokens
                    for (int c = 0; c < 3; c++) for (int row = 0; row < 3; row++) Circle(p, P(0.22f + c * 0.28f, 0.22f + row * 0.28f), 0.08f * s, row == 1);
                    break;
                case "boon": // a choice of three stars
                    Star(p, P(0.5f, 0.3f), 0.2f * s);
                    Star(p, P(0.24f, 0.72f), 0.15f * s);
                    Star(p, P(0.76f, 0.72f), 0.15f * s);
                    break;
                case "bathhouse": case "waterwagon": // a drop
                    Poly(p, true, P(0.5f, 0.08f), P(0.7f, 0.42f), P(0.78f, 0.62f), P(0.68f, 0.84f), P(0.5f, 0.92f), P(0.32f, 0.84f), P(0.22f, 0.62f), P(0.3f, 0.42f));
                    break;
                case "apothecary": case "item-support": // a bottle
                    Poly(p, false, P(0.42f, 0.1f), P(0.58f, 0.1f), P(0.58f, 0.34f), P(0.74f, 0.5f), P(0.74f, 0.9f), P(0.26f, 0.9f), P(0.26f, 0.5f), P(0.42f, 0.34f), P(0.42f, 0.1f));
                    Rect(p, 0.32f, 0.6f, 0.36f, 0.24f, P, true);
                    break;
                case "clocktower": // a clock face
                    Circle(p, P(0.5f, 0.5f), 0.38f * s, false);
                    Line(p, P(0.5f, 0.5f), P(0.5f, 0.24f));
                    Line(p, P(0.5f, 0.5f), P(0.68f, 0.6f));
                    break;
                case "livery": case "ponyexpress": // a saddle with its stirrup (the Stable has the horseshoe)
                    Poly(p, true, P(0.1f, 0.42f), P(0.28f, 0.34f), P(0.5f, 0.44f), P(0.72f, 0.26f), P(0.9f, 0.3f), P(0.84f, 0.54f), P(0.5f, 0.62f), P(0.16f, 0.58f));
                    Line(p, P(0.46f, 0.6f), P(0.46f, 0.8f));
                    Line(p, P(0.36f, 0.86f), P(0.56f, 0.86f));
                    break;
                case "hitchingpost": case "horseshoe": // a horseshoe
                    Line(p, P(0.3f, 0.88f), P(0.2f, 0.6f), P(0.22f, 0.32f), P(0.36f, 0.14f), P(0.64f, 0.14f), P(0.78f, 0.32f), P(0.8f, 0.6f), P(0.7f, 0.88f));
                    break;
                case "powderhouse": case "ammocrate": // three cartridges
                    for (int i = 0; i < 3; i++)
                    {
                        float x = 0.16f + i * 0.25f;
                        Rect(p, x, 0.4f, 0.17f, 0.48f, P, true);
                        Poly(p, true, P(x, 0.36f), P(x + 0.085f, 0.12f), P(x + 0.17f, 0.36f));
                    }
                    break;
                case "docsoffice": // a doctor's cross in a ring
                    Circle(p, P(0.5f, 0.5f), 0.38f * s, false);
                    Rect(p, 0.42f, 0.25f, 0.16f, 0.5f, P, true);
                    Rect(p, 0.25f, 0.42f, 0.5f, 0.16f, P, true);
                    break;
                case "chapel": // a steeple with a cross
                    Poly(p, false, P(0.25f, 0.9f), P(0.25f, 0.5f), P(0.5f, 0.28f), P(0.75f, 0.5f), P(0.75f, 0.9f));
                    Line(p, P(0.5f, 0.28f), P(0.5f, 0.06f));
                    Line(p, P(0.4f, 0.14f), P(0.6f, 0.14f));
                    Rect(p, 0.42f, 0.62f, 0.16f, 0.28f, P, true);
                    break;
                case "trainingyard": // a target
                    Circle(p, P(0.5f, 0.5f), 0.38f * s, false);
                    Circle(p, P(0.5f, 0.5f), 0.22f * s, false);
                    Circle(p, P(0.5f, 0.5f), 0.07f * s, true);
                    break;
                case "stagecoach": // a spoked wheel
                    Circle(p, P(0.5f, 0.5f), 0.38f * s, false);
                    for (int i = 0; i < 4; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        var d = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.38f * s;
                        Line(p, P(0.5f, 0.5f) - d, P(0.5f, 0.5f) + d);
                    }
                    break;
                case "telegraph": // a pole with a wire spark
                    Line(p, P(0.4f, 0.9f), P(0.4f, 0.12f));
                    Line(p, P(0.18f, 0.24f), P(0.62f, 0.24f));
                    Line(p, P(0.62f, 0.38f), P(0.82f, 0.5f), P(0.66f, 0.6f), P(0.88f, 0.76f));
                    break;
                case "bank": // a safe with a dial
                    Rect(p, 0.14f, 0.16f, 0.72f, 0.66f, P, false);
                    Circle(p, P(0.5f, 0.49f), 0.15f * s, false);
                    Line(p, P(0.5f, 0.49f), P(0.6f, 0.4f));
                    Line(p, P(0.24f, 0.82f), P(0.24f, 0.9f));
                    Line(p, P(0.76f, 0.82f), P(0.76f, 0.9f));
                    break;
                case "trade": // two arrows
                    Line(p, P(0.15f, 0.36f), P(0.82f, 0.36f));
                    Line(p, P(0.66f, 0.22f), P(0.82f, 0.36f), P(0.66f, 0.5f));
                    Line(p, P(0.85f, 0.66f), P(0.18f, 0.66f));
                    Line(p, P(0.34f, 0.52f), P(0.18f, 0.66f), P(0.34f, 0.8f));
                    break;
                case "workers": // a figure
                    Circle(p, P(0.5f, 0.28f), 0.14f * s, true);
                    Poly(p, true, P(0.24f, 0.88f), P(0.3f, 0.52f), P(0.7f, 0.52f), P(0.76f, 0.88f));
                    break;
                case "building": // a false-front store
                    Poly(p, false, P(0.14f, 0.88f), P(0.14f, 0.3f), P(0.32f, 0.3f), P(0.32f, 0.16f), P(0.68f, 0.16f), P(0.68f, 0.3f), P(0.86f, 0.3f), P(0.86f, 0.88f));
                    Rect(p, 0.42f, 0.56f, 0.16f, 0.32f, P, true);
                    break;
                case "up": Poly(p, true, P(0.5f, 0.2f), P(0.85f, 0.75f), P(0.15f, 0.75f)); break;
                case "down": Poly(p, true, P(0.15f, 0.25f), P(0.85f, 0.25f), P(0.5f, 0.8f)); break;
                case "even": Line(p, P(0.2f, 0.38f), P(0.8f, 0.38f)); Line(p, P(0.2f, 0.62f), P(0.8f, 0.62f)); break;
                case "check": Line(p, P(0.15f, 0.52f), P(0.4f, 0.78f), P(0.86f, 0.24f)); break;
                // Playtest 4: research by what it improves, so a row of them is not a row of flasks.
                case "stat-damage": // crossed sabres
                    Line(p, P(0.16f, 0.84f), P(0.84f, 0.16f));
                    Line(p, P(0.84f, 0.84f), P(0.16f, 0.16f));
                    Line(p, P(0.14f, 0.66f), P(0.34f, 0.86f));
                    Line(p, P(0.86f, 0.66f), P(0.66f, 0.86f));
                    break;
                case "stat-armor": // a shield
                    Poly(p, false, P(0.5f, 0.1f), P(0.84f, 0.22f), P(0.8f, 0.6f), P(0.5f, 0.9f), P(0.2f, 0.6f), P(0.16f, 0.22f), P(0.5f, 0.1f));
                    Line(p, P(0.5f, 0.28f), P(0.5f, 0.7f));
                    break;
                case "stat-hp": // a broad cross
                    Poly(p, true, P(0.38f, 0.14f), P(0.62f, 0.14f), P(0.62f, 0.38f), P(0.86f, 0.38f), P(0.86f, 0.62f), P(0.62f, 0.62f),
                        P(0.62f, 0.86f), P(0.38f, 0.86f), P(0.38f, 0.62f), P(0.14f, 0.62f), P(0.14f, 0.38f), P(0.38f, 0.38f));
                    break;
                case "stat-speed": // two chevrons forward
                    Line(p, P(0.18f, 0.2f), P(0.46f, 0.5f), P(0.18f, 0.8f));
                    Line(p, P(0.52f, 0.2f), P(0.8f, 0.5f), P(0.52f, 0.8f));
                    break;
                case "stat-range": // a mark: ring, dot and four ticks
                    Circle(p, P(0.5f, 0.5f), s * 0.28f, false);
                    Circle(p, P(0.5f, 0.5f), s * 0.07f, true);
                    Line(p, P(0.5f, 0.06f), P(0.5f, 0.24f)); Line(p, P(0.5f, 0.76f), P(0.5f, 0.94f));
                    Line(p, P(0.06f, 0.5f), P(0.24f, 0.5f)); Line(p, P(0.76f, 0.5f), P(0.94f, 0.5f));
                    break;
                case "stat-output": // a full sack
                    Poly(p, false, P(0.36f, 0.3f), P(0.18f, 0.62f), P(0.26f, 0.88f), P(0.74f, 0.88f), P(0.82f, 0.62f), P(0.64f, 0.3f), P(0.36f, 0.3f));
                    Line(p, P(0.3f, 0.12f), P(0.4f, 0.3f), P(0.6f, 0.3f), P(0.7f, 0.12f));
                    Line(p, P(0.38f, 0.62f), P(0.62f, 0.62f));
                    break;
                case "stat-growth": // a sprout
                    Line(p, P(0.5f, 0.9f), P(0.5f, 0.42f));
                    Poly(p, true, P(0.5f, 0.5f), P(0.2f, 0.42f), P(0.16f, 0.16f), P(0.42f, 0.26f));
                    Poly(p, true, P(0.5f, 0.42f), P(0.8f, 0.34f), P(0.84f, 0.08f), P(0.58f, 0.18f));
                    break;
                case "stat-tower": // a tower with its shot
                    Rect(p, 0.2f, 0.42f, 0.34f, 0.46f, P, false);
                    Poly(p, true, P(0.14f, 0.42f), P(0.37f, 0.2f), P(0.6f, 0.42f));
                    Line(p, P(0.66f, 0.5f), P(0.9f, 0.5f));
                    Circle(p, P(0.9f, 0.5f), s * 0.05f, true);
                    break;
                // loop-town: the Town plan's glyphs
                case "stat-power": // a spark ball: four long rays and a core
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f, r1 = i % 2 == 0 ? 0.42f : 0.3f;
                        Line(p, P(0.5f + Mathf.Cos(a) * 0.2f, 0.5f + Mathf.Sin(a) * 0.2f), P(0.5f + Mathf.Cos(a) * r1, 0.5f + Mathf.Sin(a) * r1));
                    }
                    Circle(p, P(0.5f, 0.5f), 0.13f * s, true);
                    break;
                case "stat-aspeed": // three quick strokes behind a blade
                    Poly(p, true, P(0.9f, 0.1f), P(0.8f, 0.42f), P(0.46f, 0.7f), P(0.32f, 0.56f), P(0.6f, 0.22f));
                    Line(p, P(0.1f, 0.34f), P(0.36f, 0.34f)); Line(p, P(0.06f, 0.54f), P(0.22f, 0.54f)); Line(p, P(0.12f, 0.86f), P(0.34f, 0.7f));
                    break;
                case "stat-haste": // an hourglass
                    Line(p, P(0.22f, 0.12f), P(0.78f, 0.12f)); Line(p, P(0.22f, 0.88f), P(0.78f, 0.88f));
                    Poly(p, false, P(0.29f, 0.14f), P(0.71f, 0.14f), P(0.29f, 0.86f), P(0.71f, 0.86f));
                    Poly(p, true, P(0.5f, 0.6f), P(0.66f, 0.84f), P(0.34f, 0.84f));
                    break;
                case "stat-ward": // a shield with a star in it
                    Poly(p, false, P(0.5f, 0.1f), P(0.84f, 0.22f), P(0.8f, 0.6f), P(0.5f, 0.9f), P(0.2f, 0.6f), P(0.16f, 0.22f));
                    Star(p, P(0.5f, 0.46f), 0.2f * s);
                    break;
                case "stat-mana": // a full drop
                    p.BeginPath();
                    p.MoveTo(P(0.5f, 0.08f));
                    p.BezierCurveTo(P(0.56f, 0.3f), P(0.8f, 0.44f), P(0.8f, 0.64f));
                    p.BezierCurveTo(P(0.8f, 0.82f), P(0.66f, 0.92f), P(0.5f, 0.92f));
                    p.BezierCurveTo(P(0.34f, 0.92f), P(0.2f, 0.82f), P(0.2f, 0.64f));
                    p.BezierCurveTo(P(0.2f, 0.44f), P(0.44f, 0.3f), P(0.5f, 0.08f));
                    p.ClosePath();
                    p.Fill();
                    break;
                // ---- the Hero Shop's items, one a key by their ids; "item-..." stands in for an id without a drawing ----
                case "trailknife": // a broad blade, its guard and grip
                    Poly(p, true, P(0.92f, 0.08f), P(0.88f, 0.36f), P(0.52f, 0.7f), P(0.34f, 0.52f));
                    Line(p, P(0.22f, 0.5f), P(0.5f, 0.78f)); Line(p, P(0.32f, 0.68f), P(0.12f, 0.88f));
                    break;
                case "pearlgrips": case "item-attack": // a revolver
                    Poly(p, true, P(0.06f, 0.24f), P(0.72f, 0.24f), P(0.82f, 0.34f), P(0.96f, 0.82f), P(0.74f, 0.88f), P(0.62f, 0.52f), P(0.36f, 0.52f), P(0.36f, 0.4f), P(0.06f, 0.4f));
                    Circle(p, P(0.52f, 0.6f), 0.1f * s, false);
                    break;
                case "hangmanrifle": // a long gun with its stock and scope
                    Line(p, P(0.94f, 0.08f), P(0.4f, 0.62f)); Line(p, P(0.76f, 0.1f), P(0.56f, 0.3f));
                    Poly(p, true, P(0.46f, 0.44f), P(0.58f, 0.56f), P(0.36f, 0.76f), P(0.24f, 0.94f), P(0.08f, 0.8f), P(0.26f, 0.66f));
                    break;
                case "nitrocrate": // a crate with a warning star
                    Rect(p, 0.1f, 0.2f, 0.8f, 0.7f, P, false);
                    Star(p, P(0.5f, 0.57f), 0.27f * s);
                    break;
                case "dustercoat": case "buffalocoat": // a long coat; the buffalo one has a fur collar and hem
                    Poly(p, true, P(0.34f, 0.12f), P(0.66f, 0.12f), P(0.95f, 0.32f), P(0.86f, 0.54f), P(0.74f, 0.46f), P(0.8f, 0.9f), P(0.54f, 0.9f), P(0.5f, 0.3f), P(0.46f, 0.9f), P(0.2f, 0.9f), P(0.26f, 0.46f), P(0.14f, 0.54f), P(0.05f, 0.32f));
                    if (key == "buffalocoat")
                        for (int i = 0; i < 6; i++) { Circle(p, P(0.22f + i * 0.112f, 0.9f), 0.075f * s, true); Circle(p, P(0.3f + i * 0.08f, 0.13f), 0.075f * s, true); }
                    break;
                case "ironclad": // a riveted breastplate
                    Poly(p, false, P(0.2f, 0.12f), P(0.38f, 0.24f), P(0.62f, 0.24f), P(0.8f, 0.12f), P(0.9f, 0.38f), P(0.78f, 0.86f), P(0.22f, 0.86f), P(0.1f, 0.38f));
                    Line(p, P(0.5f, 0.26f), P(0.5f, 0.86f)); Line(p, P(0.18f, 0.6f), P(0.82f, 0.6f));
                    Circle(p, P(0.31f, 0.43f), 0.06f * s, true); Circle(p, P(0.69f, 0.43f), 0.06f * s, true);
                    break;
                case "item-defence": // a full shield
                    Poly(p, true, P(0.5f, 0.08f), P(0.86f, 0.2f), P(0.82f, 0.58f), P(0.5f, 0.92f), P(0.18f, 0.58f), P(0.14f, 0.2f));
                    break;
                case "spurs": // the heel band and its star wheel
                    p.BeginPath(); p.Arc(P(0.3f, 0.4f), 0.22f * s, 60f, 300f); p.Stroke();
                    Line(p, P(0.4f, 0.4f), P(0.62f, 0.56f));
                    Star(p, P(0.74f, 0.66f), 0.23f * s);
                    break;
                case "item-boots": case "ironstirrups": case "charmboots": case "courierboots": // a riding boot, each kind with its own mark beside the leg
                    Poly(p, true, P(0.38f, 0.08f), P(0.7f, 0.08f), P(0.68f, 0.5f), P(0.95f, 0.68f), P(0.95f, 0.84f), P(0.52f, 0.84f), P(0.5f, 0.94f), P(0.36f, 0.94f));
                    if (key == "ironstirrups") Poly(p, false, P(0.06f, 0.34f), P(0.28f, 0.34f), P(0.26f, 0.56f), P(0.17f, 0.66f), P(0.08f, 0.56f));
                    else if (key == "charmboots") Star(p, P(0.17f, 0.48f), 0.17f * s);
                    else if (key == "courierboots") for (int i = 0; i < 3; i++) Line(p, P(0.05f + i * 0.04f, 0.28f + i * 0.17f), P(0.26f, 0.28f + i * 0.17f));
                    break;
                case "rowelspurs": // two star wheels on their shanks
                    Line(p, P(0.08f, 0.1f), P(0.3f, 0.32f)); Line(p, P(0.5f, 0.42f), P(0.68f, 0.6f));
                    Star(p, P(0.34f, 0.4f), 0.24f * s); Star(p, P(0.72f, 0.7f), 0.24f * s);
                    break;
                case "squirrelrifle": // a slim short rifle
                    Line(p, P(0.94f, 0.3f), P(0.36f, 0.5f));
                    Poly(p, true, P(0.44f, 0.4f), P(0.5f, 0.54f), P(0.3f, 0.64f), P(0.1f, 0.86f), P(0.04f, 0.68f), P(0.22f, 0.5f));
                    break;
                case "buffalogun": // a heavy octagon barrel and a wide stock
                    Poly(p, true, P(0.88f, 0.06f), P(0.96f, 0.16f), P(0.5f, 0.6f), P(0.4f, 0.5f));
                    Poly(p, true, P(0.36f, 0.48f), P(0.54f, 0.66f), P(0.34f, 0.84f), P(0.22f, 0.98f), P(0.03f, 0.76f), P(0.2f, 0.64f));
                    break;
                case "scattergun": // two barrels and the shot fanning out
                    Line(p, P(0.1f, 0.82f), P(0.5f, 0.42f)); Line(p, P(0.22f, 0.92f), P(0.6f, 0.52f));
                    foreach (float a in new[] { 0.1f, 0.55f, 1f, 1.45f }) Circle(p, P(0.52f + 0.38f * Mathf.Cos(a), 0.48f - 0.38f * Mathf.Sin(a)), 0.055f * s, true);
                    break;
                case "galvanicpistol": // a pistol throwing a spark
                    Poly(p, true, P(0.3f, 0.46f), P(0.8f, 0.46f), P(0.94f, 0.92f), P(0.74f, 0.94f), P(0.64f, 0.66f), P(0.3f, 0.62f));
                    Line(p, P(0.22f, 0.54f), P(0.1f, 0.38f), P(0.26f, 0.32f), P(0.12f, 0.12f)); Circle(p, P(0.56f, 0.34f), 0.08f * s, false);
                    break;
                case "hairtrigger": // a trigger in its guard
                    Circle(p, P(0.5f, 0.56f), 0.32f * s, false); Line(p, P(0.1f, 0.22f), P(0.9f, 0.22f));
                    p.BeginPath(); p.MoveTo(P(0.54f, 0.24f)); p.BezierCurveTo(P(0.4f, 0.44f), P(0.44f, 0.6f), P(0.62f, 0.7f)); p.Stroke();
                    break;
                case "primer": // a closed book with a star
                    Rect(p, 0.18f, 0.1f, 0.64f, 0.8f, P, false); Line(p, P(0.32f, 0.12f), P(0.32f, 0.88f));
                    Star(p, P(0.58f, 0.46f), 0.17f * s);
                    break;
                case "snakeoil": // a tall bottle, a snake round it
                    Poly(p, false, P(0.42f, 0.08f), P(0.58f, 0.08f), P(0.58f, 0.28f), P(0.7f, 0.4f), P(0.7f, 0.92f), P(0.3f, 0.92f), P(0.3f, 0.4f), P(0.42f, 0.28f));
                    p.BeginPath(); p.MoveTo(P(0.14f, 0.86f)); p.BezierCurveTo(P(0.3f, 0.6f), P(0.7f, 0.86f), P(0.88f, 0.52f)); p.Stroke(); Circle(p, P(0.88f, 0.48f), 0.07f * s, true);
                    break;
                case "canteen": // a round canteen on its strap
                    Circle(p, P(0.5f, 0.62f), 0.3f * s, true); Rect(p, 0.42f, 0.18f, 0.16f, 0.14f, P, true);
                    Line(p, P(0.22f, 0.5f), P(0.14f, 0.08f)); Line(p, P(0.78f, 0.5f), P(0.86f, 0.08f));
                    break;
                case "leathervest": // an open vest
                    Poly(p, true, P(0.26f, 0.1f), P(0.4f, 0.1f), P(0.47f, 0.5f), P(0.47f, 0.9f), P(0.18f, 0.9f), P(0.22f, 0.5f), P(0.14f, 0.3f));
                    Poly(p, true, P(0.74f, 0.1f), P(0.6f, 0.1f), P(0.53f, 0.5f), P(0.53f, 0.9f), P(0.82f, 0.9f), P(0.78f, 0.5f), P(0.86f, 0.3f));
                    break;
                case "wovencharm": // a ring with a web in it and feathers under it
                    Circle(p, P(0.5f, 0.36f), 0.27f * s, false);
                    Line(p, P(0.28f, 0.24f), P(0.7f, 0.52f)); Line(p, P(0.72f, 0.24f), P(0.3f, 0.52f));
                    for (int i = 0; i < 3; i++) Line(p, P(0.3f + i * 0.2f, 0.66f), P(0.3f + i * 0.2f, 0.92f));
                    break;
                case "leechjar": // a jar with something in it
                    Rect(p, 0.26f, 0.1f, 0.48f, 0.12f, P, true); Rect(p, 0.2f, 0.26f, 0.6f, 0.64f, P, false);
                    p.BeginPath(); p.MoveTo(P(0.36f, 0.76f)); p.BezierCurveTo(P(0.3f, 0.44f), P(0.66f, 0.76f), P(0.62f, 0.44f)); p.Stroke();
                    break;
                case "undertakersflask": // a hip flask marked with a cross
                    Rect(p, 0.42f, 0.06f, 0.16f, 0.14f, P, true); Poly(p, false, P(0.3f, 0.26f), P(0.7f, 0.26f), P(0.8f, 0.4f), P(0.76f, 0.92f), P(0.24f, 0.92f), P(0.2f, 0.4f));
                    Line(p, P(0.5f, 0.38f), P(0.5f, 0.8f)); Line(p, P(0.37f, 0.52f), P(0.63f, 0.52f));
                    break;
                case "safecracker": // a safe's dial with a drill through it
                    Circle(p, P(0.42f, 0.58f), 0.32f * s, false); Circle(p, P(0.42f, 0.58f), 0.1f * s, true);
                    Line(p, P(0.94f, 0.06f), P(0.54f, 0.46f)); Line(p, P(0.78f, 0.06f), P(0.94f, 0.22f));
                    break;
                case "assayersacid": // a flask that drips
                    Poly(p, false, P(0.4f, 0.08f), P(0.6f, 0.08f), P(0.6f, 0.32f), P(0.84f, 0.72f), P(0.16f, 0.72f), P(0.4f, 0.32f));
                    Poly(p, true, P(0.3f, 0.54f), P(0.7f, 0.54f), P(0.78f, 0.68f), P(0.22f, 0.68f));
                    for (int i = 0; i < 3; i++) Circle(p, P(0.28f + i * 0.22f, 0.9f), 0.05f * s, true);
                    break;
                case "pinebox": // a coffin
                    Poly(p, false, P(0.36f, 0.06f), P(0.64f, 0.06f), P(0.82f, 0.32f), P(0.66f, 0.94f), P(0.34f, 0.94f), P(0.18f, 0.32f));
                    Line(p, P(0.5f, 0.22f), P(0.5f, 0.64f)); Line(p, P(0.36f, 0.36f), P(0.64f, 0.36f));
                    break;
                case "doctorsbag": // a bag with a cross
                    p.BeginPath(); p.Arc(P(0.5f, 0.3f), 0.16f * s, 180f, 360f); p.Stroke();
                    Poly(p, false, P(0.2f, 0.32f), P(0.8f, 0.32f), P(0.94f, 0.86f), P(0.06f, 0.86f));
                    Line(p, P(0.5f, 0.44f), P(0.5f, 0.76f)); Line(p, P(0.34f, 0.6f), P(0.66f, 0.6f));
                    break;
                case "cactuscoat": // a cactus with its spines
                    p.lineWidth = s * 0.2f; Line(p, P(0.5f, 0.18f), P(0.5f, 0.84f));
                    p.lineWidth = s * 0.12f; Line(p, P(0.5f, 0.6f), P(0.22f, 0.6f), P(0.22f, 0.38f)); Line(p, P(0.5f, 0.5f), P(0.78f, 0.5f), P(0.78f, 0.28f));
                    p.lineWidth = s * 0.05f; Line(p, P(0.04f, 0.3f), P(0.12f, 0.36f)); Line(p, P(0.96f, 0.2f), P(0.88f, 0.26f)); Line(p, P(0.3f, 0.12f), P(0.38f, 0.18f)); Line(p, P(0.7f, 0.12f), P(0.62f, 0.18f));
                    break;
                case "prairiequilt": // a patched blanket
                    for (int i = 0; i < 9; i++) Rect(p, 0.12f + i % 3 * 0.26f, 0.12f + i / 3 * 0.26f, 0.24f, 0.24f, P, i % 2 == 0);
                    break;
                case "ballandchain":
                    Circle(p, P(0.66f, 0.66f), 0.26f * s, true);
                    for (int i = 0; i < 3; i++) Circle(p, P(0.13f + i * 0.13f, 0.13f + i * 0.13f), 0.08f * s, false);
                    break;
                case "telegraphkey": // the lever over its base, sending
                    Line(p, P(0.1f, 0.86f), P(0.9f, 0.86f)); Line(p, P(0.36f, 0.84f), P(0.36f, 0.54f)); Line(p, P(0.12f, 0.46f), P(0.82f, 0.6f));
                    Rect(p, 0.7f, 0.42f, 0.22f, 0.13f, P, true);
                    Line(p, P(0.32f, 0.12f), P(0.4f, 0.26f)); Line(p, P(0.54f, 0.08f), P(0.54f, 0.24f)); Line(p, P(0.76f, 0.12f), P(0.68f, 0.26f));
                    break;
                case "lightningcoil": // a coil tower throwing sparks
                    for (int i = 0; i < 4; i++) Line(p, P(0.32f - i * 0.04f, 0.52f + i * 0.13f), P(0.68f + i * 0.04f, 0.52f + i * 0.13f));
                    Circle(p, P(0.5f, 0.34f), 0.11f * s, true);
                    Line(p, P(0.36f, 0.26f), P(0.24f, 0.28f), P(0.22f, 0.12f), P(0.08f, 0.12f)); Line(p, P(0.64f, 0.26f), P(0.76f, 0.28f), P(0.78f, 0.12f), P(0.92f, 0.12f));
                    break;
                case "item-magic": // a glass ball on its stand
                    Circle(p, P(0.5f, 0.42f), 0.32f * s, false); Star(p, P(0.5f, 0.42f), 0.18f * s);
                    Poly(p, true, P(0.32f, 0.8f), P(0.68f, 0.8f), P(0.8f, 0.94f), P(0.2f, 0.94f));
                    break;
                case "plan": // a surveyor's sheet: a page with three ruled lines and a folded corner
                    Poly(p, false, P(0.22f, 0.1f), P(0.64f, 0.1f), P(0.8f, 0.26f), P(0.8f, 0.9f), P(0.22f, 0.9f));
                    Line(p, P(0.64f, 0.1f), P(0.64f, 0.26f), P(0.8f, 0.26f));
                    for (int row = 0; row < 3; row++) Line(p, P(0.32f, 0.42f + row * 0.15f), P(0.7f, 0.42f + row * 0.15f));
                    break;
                case "like": // a horseshoe, points down
                    Line(p, P(0.28f, 0.84f), P(0.22f, 0.5f), P(0.32f, 0.24f), P(0.5f, 0.14f), P(0.68f, 0.24f), P(0.78f, 0.5f), P(0.72f, 0.84f));
                    Circle(p, P(0.27f, 0.5f), 0.035f * s, true);
                    Circle(p, P(0.73f, 0.5f), 0.035f * s, true);
                    break;
                case "quest": // a wanted-poster scroll with a seal
                    Rect(p, 0.24f, 0.16f, 0.52f, 0.68f, P, false);
                    Line(p, P(0.18f, 0.16f), P(0.82f, 0.16f));
                    Line(p, P(0.18f, 0.84f), P(0.82f, 0.84f));
                    Circle(p, P(0.5f, 0.42f), 0.1f * s, true);
                    Line(p, P(0.34f, 0.64f), P(0.66f, 0.64f));
                    break;
                case "set": // three roofs in a row: a street
                    for (int k = 0; k < 3; k++)
                    {
                        float x = 0.08f + k * 0.3f;
                        Poly(p, false, P(x, 0.82f), P(x, 0.5f), P(x + 0.12f, 0.34f), P(x + 0.24f, 0.5f), P(x + 0.24f, 0.82f));
                    }
                    break;
                case "pair": // two buildings with a link between them
                    Rect(p, 0.1f, 0.4f, 0.28f, 0.42f, P, false);
                    Rect(p, 0.62f, 0.4f, 0.28f, 0.42f, P, false);
                    Line(p, P(0.38f, 0.6f), P(0.62f, 0.6f));
                    Circle(p, P(0.5f, 0.6f), 0.06f * s, true);
                    break;
                // ---- Match screen redesign: a picture for each building and each power ----
                case "house": // a gable and a door
                    Line(p, P(0.1f, 0.5f), P(0.5f, 0.14f), P(0.9f, 0.5f));
                    Line(p, P(0.2f, 0.44f), P(0.2f, 0.88f), P(0.8f, 0.88f), P(0.8f, 0.44f));
                    Rect(p, 0.42f, 0.6f, 0.16f, 0.28f, P, true);
                    break;
                case "homestead": // a pitchfork: its people work the field by hand
                    Line(p, P(0.5f, 0.94f), P(0.5f, 0.1f));
                    Line(p, P(0.24f, 0.1f), P(0.24f, 0.34f), P(0.36f, 0.48f), P(0.64f, 0.48f), P(0.76f, 0.34f), P(0.76f, 0.1f));
                    break;
                case "farm": // an ear of wheat
                    Line(p, P(0.5f, 0.94f), P(0.5f, 0.2f));
                    for (int i = 0; i < 4; i++)
                    {
                        float y = 0.24f + i * 0.15f;
                        Poly(p, true, P(0.5f, y + 0.12f), P(0.3f, y + 0.04f), P(0.28f, y - 0.08f), P(0.46f, y));
                        Poly(p, true, P(0.5f, y + 0.12f), P(0.7f, y + 0.04f), P(0.72f, y - 0.08f), P(0.54f, y));
                    }
                    break;
                case "windmill": // a wind pump: four blades on a pole
                    Line(p, P(0.36f, 0.92f), P(0.5f, 0.38f), P(0.64f, 0.92f));
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3f, b = a + 0.5f;
                        var c0 = P(0.5f, 0.36f);
                        Poly(p, true, c0, c0 + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.3f * s, c0 + new Vector2(Mathf.Cos(b), Mathf.Sin(b)) * 0.3f * s);
                    }
                    break;
                case "sawmill": case "timbermill": // a round saw
                    Circle(p, P(0.5f, 0.5f), 0.26f * s, false);
                    Circle(p, P(0.5f, 0.5f), 0.07f * s, true);
                    for (int i = 0; i < 8; i++)
                    {
                        float a = i * Mathf.PI / 4f;
                        var c0 = P(0.5f, 0.5f);
                        Poly(p, true, c0 + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.26f * s, c0 + new Vector2(Mathf.Cos(a + 0.2f), Mathf.Sin(a + 0.2f)) * 0.42f * s, c0 + new Vector2(Mathf.Cos(a + 0.5f), Mathf.Sin(a + 0.5f)) * 0.26f * s);
                    }
                    break;
                case "lumbercamp": // an axe
                    Line(p, P(0.26f, 0.9f), P(0.62f, 0.2f));
                    Poly(p, true, P(0.5f, 0.2f), P(0.66f, 0.1f), P(0.92f, 0.3f), P(0.84f, 0.5f), P(0.56f, 0.36f));
                    break;
                case "goldmine": case "mine": // a pick
                    Line(p, P(0.5f, 0.22f), P(0.5f, 0.92f));
                    Poly(p, true, P(0.06f, 0.46f), P(0.24f, 0.2f), P(0.5f, 0.1f), P(0.76f, 0.2f), P(0.94f, 0.46f), P(0.7f, 0.32f), P(0.5f, 0.28f), P(0.3f, 0.32f));
                    break;
                case "quarry": // three cut blocks
                    Rect(p, 0.08f, 0.54f, 0.4f, 0.32f, P, true);
                    Rect(p, 0.52f, 0.54f, 0.4f, 0.32f, P, true);
                    Rect(p, 0.3f, 0.18f, 0.4f, 0.32f, P, true);
                    break;
                case "oremill": // three stamps over a box
                    for (int i = 0; i < 3; i++)
                    {
                        float x = 0.26f + i * 0.24f, y = i == 1 ? 0.34f : 0.46f;
                        Line(p, P(x, 0.1f), P(x, y));
                        Rect(p, x - 0.08f, y, 0.16f, 0.18f, P, true);
                    }
                    Line(p, P(0.1f, 0.7f), P(0.14f, 0.9f), P(0.86f, 0.9f), P(0.9f, 0.7f));
                    break;
                case "stonecutter": // a grindstone on its stand
                    Circle(p, P(0.5f, 0.42f), 0.32f * s, false);
                    Circle(p, P(0.5f, 0.42f), 0.08f * s, true);
                    Line(p, P(0.2f, 0.92f), P(0.5f, 0.42f), P(0.8f, 0.92f));
                    break;
                case "depot": case "freightdepot": // a crate
                    Rect(p, 0.14f, 0.22f, 0.72f, 0.62f, P, false);
                    Line(p, P(0.14f, 0.42f), P(0.86f, 0.42f));
                    Line(p, P(0.14f, 0.64f), P(0.86f, 0.64f));
                    Line(p, P(0.38f, 0.22f), P(0.38f, 0.84f));
                    Line(p, P(0.62f, 0.22f), P(0.62f, 0.84f));
                    break;
                case "saloon": // a mug with foam
                    Rect(p, 0.2f, 0.36f, 0.44f, 0.5f, P, false);
                    Line(p, P(0.64f, 0.46f), P(0.84f, 0.48f), P(0.84f, 0.72f), P(0.64f, 0.74f));
                    Circle(p, P(0.28f, 0.28f), 0.1f * s, true); Circle(p, P(0.42f, 0.24f), 0.12f * s, true); Circle(p, P(0.57f, 0.28f), 0.1f * s, true);
                    break;
                case "generator": case "teslaworkshop": case "lightningrod": // a bolt, on its coil or its rod
                    Poly(p, true, P(0.58f, 0.04f), P(0.24f, 0.52f), P(0.46f, 0.52f), P(0.36f, 0.94f), P(0.76f, 0.4f), P(0.53f, 0.4f));
                    if (key == "teslaworkshop") { Line(p, P(0.1f, 0.3f), P(0.1f, 0.7f)); Line(p, P(0.9f, 0.3f), P(0.9f, 0.7f)); }
                    else if (key == "lightningrod") Line(p, P(0.12f, 0.94f), P(0.88f, 0.94f));
                    break;
                case "sheriff": Star(p, P(0.5f, 0.52f), 0.42f * s); break;
                case "range": // crossed irons over a mark
                    Circle(p, P(0.5f, 0.5f), 0.4f * s, false);
                    Circle(p, P(0.5f, 0.5f), 0.22f * s, false);
                    Circle(p, P(0.5f, 0.5f), 0.08f * s, true);
                    break;
                case "stable": // a horseshoe
                    Line(p, P(0.3f, 0.88f), P(0.2f, 0.6f), P(0.22f, 0.32f), P(0.36f, 0.14f), P(0.64f, 0.14f), P(0.78f, 0.32f), P(0.8f, 0.6f), P(0.7f, 0.88f));
                    Line(p, P(0.22f, 0.88f), P(0.38f, 0.88f)); Line(p, P(0.62f, 0.88f), P(0.78f, 0.88f));
                    break;
                case "watchtower": // a platform on legs
                    Poly(p, true, P(0.2f, 0.2f), P(0.5f, 0.04f), P(0.8f, 0.2f));
                    Rect(p, 0.26f, 0.3f, 0.48f, 0.16f, P, true);
                    Line(p, P(0.32f, 0.46f), P(0.2f, 0.94f)); Line(p, P(0.68f, 0.46f), P(0.8f, 0.94f)); Line(p, P(0.27f, 0.7f), P(0.73f, 0.7f));
                    break;
                case "gatlingtower": // three barrels
                    for (int i = 0; i < 3; i++) Line(p, P(0.36f, 0.3f + i * 0.14f), P(0.94f, 0.3f + i * 0.14f));
                    Circle(p, P(0.26f, 0.44f), 0.19f * s, true);
                    Line(p, P(0.28f, 0.6f), P(0.14f, 0.92f)); Line(p, P(0.28f, 0.6f), P(0.5f, 0.92f));
                    break;
                case "sharpshootertower": // a sight
                    Circle(p, P(0.5f, 0.5f), 0.3f * s, false);
                    Line(p, P(0.5f, 0.06f), P(0.5f, 0.4f)); Line(p, P(0.5f, 0.6f), P(0.5f, 0.94f));
                    Line(p, P(0.06f, 0.5f), P(0.4f, 0.5f)); Line(p, P(0.6f, 0.5f), P(0.94f, 0.5f));
                    break;
                case "gate": // two posts, a bar and the open leaf
                    Line(p, P(0.16f, 0.92f), P(0.16f, 0.16f), P(0.84f, 0.16f), P(0.84f, 0.92f));
                    Line(p, P(0.3f, 0.36f), P(0.5f, 0.44f), P(0.5f, 0.92f), P(0.3f, 0.84f), P(0.3f, 0.36f));
                    break;
                case "scrappost": // a sling's fork
                    Line(p, P(0.5f, 0.92f), P(0.5f, 0.54f), P(0.24f, 0.18f)); Line(p, P(0.5f, 0.54f), P(0.76f, 0.18f));
                    Line(p, P(0.24f, 0.18f), P(0.5f, 0.34f), P(0.76f, 0.18f));
                    break;
                case "switchhouse": // a parting of rails
                    Line(p, P(0.36f, 0.94f), P(0.36f, 0.06f)); Line(p, P(0.36f, 0.6f), P(0.8f, 0.1f));
                    Circle(p, P(0.36f, 0.6f), 0.09f * s, true);
                    break;
                case "croupierspost": // a wheel with a pointer
                    Circle(p, P(0.5f, 0.56f), 0.34f * s, false);
                    for (int i = 0; i < 3; i++) { float a = i * Mathf.PI / 3f; var v = new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * 0.34f * s; Line(p, P(0.5f, 0.56f) - v, P(0.5f, 0.56f) + v); }
                    Poly(p, true, P(0.42f, 0.04f), P(0.58f, 0.04f), P(0.5f, 0.24f));
                    break;
                case "brazier": // a fire in a bowl
                    Poly(p, true, P(0.5f, 0.06f), P(0.68f, 0.34f), P(0.6f, 0.54f), P(0.4f, 0.54f), P(0.32f, 0.34f));
                    Line(p, P(0.18f, 0.56f), P(0.28f, 0.74f), P(0.72f, 0.74f), P(0.82f, 0.56f));
                    Line(p, P(0.36f, 0.74f), P(0.28f, 0.94f)); Line(p, P(0.64f, 0.74f), P(0.72f, 0.94f));
                    break;
                case "patch": // a broad cross
                    Poly(p, true, P(0.38f, 0.14f), P(0.62f, 0.14f), P(0.62f, 0.38f), P(0.86f, 0.38f), P(0.86f, 0.62f), P(0.62f, 0.62f),
                        P(0.62f, 0.86f), P(0.38f, 0.86f), P(0.38f, 0.62f), P(0.14f, 0.62f), P(0.14f, 0.38f), P(0.38f, 0.38f));
                    break;
                case "dynamite": // three sticks, a band and a lit fuse
                    for (int i = 0; i < 3; i++) Rect(p, 0.2f + i * 0.19f, 0.38f, 0.15f, 0.52f, P, true);
                    Line(p, P(0.48f, 0.38f), P(0.52f, 0.2f), P(0.7f, 0.16f));
                    Star(p, P(0.8f, 0.14f), 0.12f * s);
                    break;
                case "bugle": // a bugle
                    Line(p, P(0.08f, 0.5f), P(0.66f, 0.42f));
                    Poly(p, true, P(0.64f, 0.4f), P(0.92f, 0.2f), P(0.92f, 0.66f), P(0.64f, 0.48f));
                    Line(p, P(0.24f, 0.5f), P(0.26f, 0.72f), P(0.52f, 0.7f), P(0.54f, 0.46f));
                    break;
                case "lastround": // a filled glass
                    Line(p, P(0.22f, 0.16f), P(0.3f, 0.86f), P(0.7f, 0.86f), P(0.78f, 0.16f), P(0.22f, 0.16f));
                    Poly(p, true, P(0.26f, 0.44f), P(0.74f, 0.44f), P(0.69f, 0.82f), P(0.31f, 0.82f));
                    break;
                // ---- the core game's own buildings ----
                case "church": // a steeple with its cross
                    Poly(p, false, P(0.28f, 0.92f), P(0.28f, 0.5f), P(0.5f, 0.28f), P(0.72f, 0.5f), P(0.72f, 0.92f));
                    Line(p, P(0.5f, 0.04f), P(0.5f, 0.28f)); Line(p, P(0.4f, 0.13f), P(0.6f, 0.13f));
                    Rect(p, 0.42f, 0.66f, 0.16f, 0.26f, P, true);
                    break;
                case "campfire": // flames over crossed logs
                    Poly(p, true, P(0.5f, 0.06f), P(0.72f, 0.42f), P(0.6f, 0.68f), P(0.4f, 0.68f), P(0.28f, 0.42f));
                    Line(p, P(0.14f, 0.72f), P(0.86f, 0.92f)); Line(p, P(0.86f, 0.72f), P(0.14f, 0.92f));
                    break;
                case "hearth": // a flame in a bowl
                    Poly(p, true, P(0.5f, 0.08f), P(0.68f, 0.36f), P(0.6f, 0.54f), P(0.4f, 0.54f), P(0.32f, 0.36f));
                    Poly(p, true, P(0.16f, 0.6f), P(0.84f, 0.6f), P(0.7f, 0.8f), P(0.3f, 0.8f));
                    Line(p, P(0.3f, 0.92f), P(0.7f, 0.92f));
                    break;
                case "cauldron": // a cauldron on its legs, bubbling
                    Poly(p, true, P(0.16f, 0.42f), P(0.84f, 0.42f), P(0.8f, 0.68f), P(0.64f, 0.82f), P(0.36f, 0.82f), P(0.2f, 0.68f));
                    Line(p, P(0.1f, 0.38f), P(0.9f, 0.38f));
                    Line(p, P(0.32f, 0.8f), P(0.26f, 0.94f)); Line(p, P(0.68f, 0.8f), P(0.74f, 0.94f));
                    Circle(p, P(0.38f, 0.22f), 0.07f * s, false); Circle(p, P(0.6f, 0.14f), 0.09f * s, false);
                    break;
                case "hawkhouse": // a hawk on the wing
                    Line(p, P(0.06f, 0.4f), P(0.28f, 0.28f), P(0.5f, 0.48f), P(0.72f, 0.28f), P(0.94f, 0.4f));
                    Poly(p, true, P(0.42f, 0.44f), P(0.58f, 0.44f), P(0.5f, 0.78f));
                    break;
                case "wagonworks": // an iron wagon
                    Rect(p, 0.1f, 0.3f, 0.8f, 0.3f, P, true);
                    Circle(p, P(0.3f, 0.74f), 0.13f * s, false); Circle(p, P(0.7f, 0.74f), 0.13f * s, false);
                    Line(p, P(0.1f, 0.22f), P(0.9f, 0.22f));
                    break;
                case "skydock": // an airship: the gas bag and its gondola
                    Poly(p, true, P(0.04f, 0.34f), P(0.1f, 0.22f), P(0.26f, 0.14f), P(0.5f, 0.12f), P(0.74f, 0.14f), P(0.9f, 0.22f), P(0.96f, 0.34f),
                        P(0.9f, 0.46f), P(0.74f, 0.54f), P(0.5f, 0.56f), P(0.26f, 0.54f), P(0.1f, 0.46f));
                    Line(p, P(0.36f, 0.52f), P(0.4f, 0.68f)); Line(p, P(0.64f, 0.52f), P(0.6f, 0.68f));
                    Rect(p, 0.36f, 0.68f, 0.28f, 0.14f, P, false);
                    break;
                case "cartridgeworks": // a cartridge box, two rounds standing out of it (the Powder House has three loose)
                    Rect(p, 0.14f, 0.5f, 0.72f, 0.38f, P, false);
                    Line(p, P(0.14f, 0.62f), P(0.86f, 0.62f));
                    for (int i = 0; i < 2; i++)
                    {
                        float x = 0.3f + i * 0.24f;
                        Rect(p, x, 0.3f, 0.16f, 0.2f, P, true);
                        Poly(p, true, P(x, 0.27f), P(x + 0.08f, 0.08f), P(x + 0.16f, 0.27f));
                    }
                    break;
                case "tonicshop": // a round flask with its cork, half full
                    Circle(p, P(0.5f, 0.62f), 0.27f * s, false);
                    Rect(p, 0.42f, 0.1f, 0.16f, 0.25f, P, false);
                    Poly(p, true, P(0.27f, 0.66f), P(0.73f, 0.66f), P(0.62f, 0.84f), P(0.38f, 0.84f));
                    break;
                case "gunworks": // a gun carriage: barrels over a spoked wheel
                    Circle(p, P(0.32f, 0.68f), 0.2f * s, false);
                    Line(p, P(0.32f, 0.48f), P(0.32f, 0.88f)); Line(p, P(0.12f, 0.68f), P(0.52f, 0.68f));
                    for (int i = 0; i < 3; i++) Line(p, P(0.4f, 0.3f + i * 0.1f), P(0.94f, 0.18f + i * 0.1f));
                    break;
                case "foundry": // a cannon on its wheel
                    Poly(p, true, P(0.08f, 0.36f), P(0.78f, 0.2f), P(0.84f, 0.42f), P(0.14f, 0.54f));
                    Circle(p, P(0.4f, 0.68f), 0.2f * s, false);
                    Circle(p, P(0.4f, 0.68f), 0.05f * s, true);
                    break;
                case "railstation": // a locomotive
                    Rect(p, 0.1f, 0.4f, 0.52f, 0.26f, P, true);
                    Rect(p, 0.62f, 0.24f, 0.26f, 0.42f, P, true);
                    Poly(p, true, P(0.18f, 0.4f), P(0.15f, 0.16f), P(0.33f, 0.16f), P(0.3f, 0.4f));
                    for (int i = 0; i < 3; i++) Circle(p, P(0.26f + i * 0.25f, 0.8f), 0.09f * s, true);
                    break;
                case "brawlpit": // a fist
                    Rect(p, 0.24f, 0.3f, 0.52f, 0.36f, P, true);
                    for (int i = 0; i < 4; i++) Circle(p, P(0.31f + i * 0.13f, 0.28f), 0.07f * s, true);
                    Rect(p, 0.34f, 0.7f, 0.32f, 0.2f, P, false);
                    break;
                case "riflelodge": // a long rifle under a roof
                    Line(p, P(0.08f, 0.44f), P(0.5f, 0.12f), P(0.92f, 0.44f));
                    Line(p, P(0.28f, 0.72f), P(0.94f, 0.54f));
                    Poly(p, true, P(0.06f, 0.72f), P(0.3f, 0.64f), P(0.34f, 0.74f), P(0.1f, 0.92f));
                    break;
                case "grove": // three trees
                    Poly(p, true, P(0.5f, 0.08f), P(0.7f, 0.6f), P(0.3f, 0.6f));
                    Poly(p, true, P(0.22f, 0.34f), P(0.38f, 0.74f), P(0.06f, 0.74f));
                    Poly(p, true, P(0.78f, 0.34f), P(0.94f, 0.74f), P(0.62f, 0.74f));
                    Line(p, P(0.5f, 0.6f), P(0.5f, 0.92f)); Line(p, P(0.22f, 0.74f), P(0.22f, 0.92f)); Line(p, P(0.78f, 0.74f), P(0.78f, 0.92f));
                    break;
                default:
                    Star(p, P(0.5f, 0.52f), 0.4f * s);
                    break;
            }
        }

        static void Line(Painter2D p, params Vector2[] pts)
        {
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++) p.LineTo(pts[i]);
            p.Stroke();
        }

        static void Poly(Painter2D p, bool fill, params Vector2[] pts)
        {
            p.BeginPath();
            p.MoveTo(pts[0]);
            for (int i = 1; i < pts.Length; i++) p.LineTo(pts[i]);
            p.ClosePath();
            if (fill) p.Fill(); else p.Stroke();
        }

        static void Rect(Painter2D p, float x, float y, float w, float h, System.Func<float, float, Vector2> P, bool fill)
        {
            Poly(p, fill, P(x, y), P(x + w, y), P(x + w, y + h), P(x, y + h));
        }

        static void Circle(Painter2D p, Vector2 c, float radius, bool fill)
        {
            p.BeginPath();
            p.Arc(c, radius, 0f, 360f);
            p.ClosePath();
            if (fill) p.Fill(); else p.Stroke();
        }

        static void Star(Painter2D p, Vector2 c, float radius)
        {
            p.BeginPath();
            for (int i = 0; i < 10; i++)
            {
                float a = -Mathf.PI / 2f + i * Mathf.PI / 5f;
                float rr = i % 2 == 0 ? radius : radius * 0.45f;
                var pt = c + new Vector2(Mathf.Cos(a), Mathf.Sin(a)) * rr;
                if (i == 0) p.MoveTo(pt); else p.LineTo(pt);
            }
            p.ClosePath();
            p.Fill();
        }
    }

    /// <summary>A ring that fills clockwise from twelve o'clock as a job runs (the action row's progress ring).</summary>
    public sealed class ProgressRing : VisualElement
    {
        float fraction = -1f;

        public ProgressRing()
        {
            pickingMode = PickingMode.Ignore;
            AddToClassList("progress-ring");
            generateVisualContent += Draw;
        }

        /// <summary>0..1 while a job runs; below 0 hides the ring.</summary>
        public void Set(float f)
        {
            f = f < 0f ? -1f : Mathf.Round(Mathf.Clamp01(f) * 60f) / 60f;
            if (Mathf.Approximately(f, fraction)) return;
            fraction = f;
            MarkDirtyRepaint();
        }

        void Draw(MeshGenerationContext ctx)
        {
            if (fraction < 0f) return;
            var r = contentRect;
            float radius = Mathf.Min(r.width, r.height) * 0.5f - 2f;
            if (radius <= 1f) return;
            var p = ctx.painter2D;
            p.lineWidth = 3f;
            p.strokeColor = new Color(0f, 0f, 0f, 0.45f);
            p.BeginPath(); p.Arc(r.center, radius, 0f, 360f); p.Stroke();
            if (fraction <= 0f) return;
            p.strokeColor = HudArt.Brass;
            p.BeginPath(); p.Arc(r.center, radius, -90f, -90f + 360f * fraction); p.Stroke();
        }
    }

    /// <summary>The icon for a building def: its own drawn glyph when it has one (the support buildings, the market,
    /// the Smithy, towers, walls), else its category's icon from the shared set.</summary>
    public static class BuildingIcons
    {
        public static string Key(GameDefs d, int def)
        {
            if (def < 0 || def >= d.buildings.Count) return "building";
            var b = d.buildings[def];
            if (DrawnIcon.Known(b.id)) return PeopleNames.Icon(d, b.id);
            if (b.id == MarketSystem.MarketId) return "trade";
            if (def == SupportSystem.HouseDef(d)) return "boon"; // Meeting House round
            if (b.id == "smithy" || (d.shop != null && d.shop.building != null && b.id == d.shop.building.id)) return "craft";
            if (b.id == Sim.Placement.TownHallId) return "tier";
            if (b.towerDamage > 0) return "upgrade";
            if (b.id == "wall" || b.id == "gate") return "wall";
            if (!string.IsNullOrEmpty(b.unlocksUnit)) return "board";
            if (b.housing > 0) return "workers";
            return "building";
        }

        /// <summary>A small element showing the building's icon.</summary>
        public static VisualElement Make(GameDefs d, int def, string cls)
        {
            var icon = new DrawnIcon(Key(d, def));
            if (!string.IsNullOrEmpty(cls)) icon.AddToClassList(cls);
            return icon;
        }
    }
}
