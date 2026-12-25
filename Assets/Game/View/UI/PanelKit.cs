using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// What every panel that opens during a match shares (Panels.uss holds the look): a nailed wooden frame with dark
    /// leather set into it, one title, one close button, one price. Panels.uss is scoped by <see cref="Panel"/>, so
    /// nothing here touches the permanent screen.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class PanelKit
    {
        /// <summary>The class every match panel carries; Panels.uss is scoped by it.</summary>
        public const string Panel = "pn";

        /// <summary>The match whose stock prices are judged against (set when the HUD's parts are built).</summary>
        public static MatchRunner Runner;

        /// <summary>The human's stock, or null outside a match.</summary>
        public static PlayerState Stock
        {
            get
            {
                var m = Runner != null ? Runner.Match : null;
                int me = m != null ? Runner.HumanPlayer : -1;
                return m != null && me >= 0 && me < m.State.Players.Length ? m.State.Players[me] : null;
            }
        }

        /// <summary>Frames a panel in wood, once; whatever paper it had is taken off.</summary>
        public static void Frame(VisualElement panel)
        {
            if (panel == null) return;
            panel.RemoveFromClassList("panel-paper");
            panel.AddToClassList(Panel);
            Wood.Nail(panel);
            // Always behind what the panel holds, however often it was built again.
            var nails = panel.Q<WoodTrim>();
            if (nails != null && nails.parent == panel) nails.SendToBack();
            foreach (var child in panel.Children()) if (child.name == "wood-inset") { child.SendToBack(); break; }
        }

        /// <summary>The one close button: a drawn cross on a small plate.</summary>
        public static Button Close(string name, System.Action click)
        {
            var b = new Button(click) { name = name, focusable = false };
            b.ClearClassList();
            b.AddToClassList("pn-close");
            b.Add(new Cross());
            return b;
        }

        /// <summary>A hover card of plain words: a title and its sentences.</summary>
        public static CardInfo Words(string title, string icon, params string[] lines)
        {
            var c = new CardInfo { Title = title, Icon = icon };
            foreach (var l in lines) if (!string.IsNullOrEmpty(l)) c.Effects.Add(l);
            return c;
        }

        public static void Set(Label l, string text) { if (l != null && l.text != text) l.text = text; }

        sealed class Cross : VisualElement
        {
            public Cross()
            {
                pickingMode = PickingMode.Ignore;
                AddToClassList("pn-close__cross");
                generateVisualContent += Draw;
            }

            static void Draw(MeshGenerationContext ctx)
            {
                var r = ctx.visualElement.contentRect;
                if (!(r.width > 1f)) return;
                var p = ctx.painter2D;
                p.strokeColor = new Color(0.95f, 0.85f, 0.57f);
                p.lineWidth = 2.4f;
                p.lineCap = LineCap.Round;
                p.BeginPath();
                p.MoveTo(r.min + Vector2.one); p.LineTo(r.max - Vector2.one);
                p.MoveTo(new Vector2(r.xMax - 1f, r.yMin + 1f)); p.LineTo(new Vector2(r.xMin + 1f, r.yMax - 1f));
                p.Stroke();
            }
        }
    }

    /// <summary>
    /// A price as the whole game shows it: a small picture of the stock and its number, red when there is not enough.
    /// Writes only when a number or its colour changes, and holds only the stocks it has shown: there is a price on
    /// hundreds of buttons, and most cost one stock.
    /// </summary>
    public sealed class PriceTag : VisualElement
    {
        static readonly string[] Kinds = { "wood", "stone", "gold", "food" };
        readonly VisualElement[] coins = new VisualElement[4];
        readonly Label[] amounts = new Label[4];
        readonly int[] shown = { -1, -1, -1, -1 };
        readonly bool[] shortOf = new bool[4];
        Label word;
        string shownShort;

        public PriceTag(string cls = null, string name = null)
        {
            pickingMode = PickingMode.Ignore;
            if (name != null) this.name = name;
            AddToClassList("pn-price");
            if (!string.IsNullOrEmpty(cls)) foreach (var c in cls.Split(' ')) AddToClassList(c);
        }

        /// <summary>An amount of one stock, with whether it can be paid.</summary>
        public void SetOne(Resource what, int amount, bool ok)
        {
            Set(what == Resource.Wood ? amount : 0, what == Resource.Gold ? amount : 0, what == Resource.Food ? amount : 0, ok, ok, ok, what == Resource.Stone ? amount : 0, ok);
        }

        /// <summary>What it costs, against the human's own stock.</summary>
        public void Set(int wood, int gold, int food = 0, int stone = 0)
        {
            var p = PanelKit.Stock;
            Set(wood, gold, food, p == null || p.Wood >= wood * 1000, p == null || p.Gold >= gold * 1000, p == null || p.Food >= food * 1000, stone, p == null || p.Stone >= stone * 1000);
        }

        /// <summary>What it costs, with each stock's enough or not given (a hero's own gold).</summary>
        public void Set(int wood, int gold, int food, bool woodOk, bool goldOk, bool foodOk, int stone = 0, bool stoneOk = true)
        {
            shownShort = null;
            Word("");
            One(0, wood, woodOk); One(1, stone, stoneOk); One(2, gold, goldOk); One(3, food, foodOk);
        }

        /// <summary>The short prices of the building actions: "120w 40t 80g" (t: stone, since s would read as seconds), or a word ("done", "free").</summary>
        public void SetShort(string text)
        {
            if (text == null) text = "";
            int wood = 0, gold = 0, food = 0, stone = 0;
            bool price = text.Length > 0 && Parse(text, ref wood, ref gold, ref food, ref stone);
            if (price) { Set(wood, gold, food, stone); shownShort = text; return; }
            if (shownShort == text) return;
            shownShort = text;
            for (int i = 0; i < Kinds.Length; i++) One(i, 0, true);
            Word(text);
        }

        static bool Parse(string text, ref int wood, ref int gold, ref int food, ref int stone)
        {
            int n = 0; bool digits = false, any = false;
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                if (c >= '0' && c <= '9') { n = n * 10 + (c - '0'); digits = true; continue; }
                if (c == ' ' && !digits) continue;
                if (!digits) return false;
                if (c == 'w') wood = n; else if (c == 'g') gold = n; else if (c == 'f') food = n; else if (c == 't') stone = n; else return false;
                n = 0; digits = false; any = true;
            }
            return any && !digits;
        }

        void Word(string text)
        {
            if (word == null && text.Length > 0) word = HudArt.Text("", "pn-price__word", this);
            if (word == null || word.text == text) return;
            word.text = text;
            word.EnableInClassList("hidden", text.Length == 0);
        }

        void One(int i, int amount, bool ok)
        {
            if (amounts[i] == null)
            {
                if (amount <= 0) return;
                int at = 0;
                for (int k = 0; k < i; k++) if (amounts[k] != null) at += 2; // wood, stone, gold, food, then the word
                Insert(at, coins[i] = HudArt.Box("pn-price__coin pn-price__coin--" + Kinds[i] + " icon-i-" + Kinds[i]));
                Insert(at + 1, amounts[i] = HudArt.Text("", "pn-price__amount"));
            }
            if (amount != shown[i])
            {
                shown[i] = amount;
                amounts[i].text = amount > 0 ? amount.ToString() : "";
                coins[i].EnableInClassList("hidden", amount <= 0);
                amounts[i].EnableInClassList("hidden", amount <= 0);
            }
            if (ok == shortOf[i])
            {
                shortOf[i] = !ok;
                amounts[i].EnableInClassList("pn-price__amount--short", !ok);
            }
        }
    }
}
