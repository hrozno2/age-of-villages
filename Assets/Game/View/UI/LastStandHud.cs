using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's powers of Death March: a Last Stand button in the bottom bar that comes with Death March and glows
    /// while a power can be paid, and its window with the town's two powers. It never opens by itself.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class LastStandHud : IHudPart
    {
        public const string BlockName = "last-stand-block", ButtonName = "last-stand-button", WindowName = "last-stand-window", BuyName = "last-stand-buy", CastName = "last-stand-cast-";
        static readonly Color CanPay = new Color(0.62f, 0.86f, 0.5f), CannotPay = new Color(0.96f, 0.6f, 0.48f);

        /// <summary>Whether the window shows; only a click opens it.</summary>
        public static bool Open { get; private set; }
        public static void Toggle() { Open = !Open; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Open = false; }

        /// <summary>Esc on this frame: closes the window and says whether it did.</summary>
        public static bool CloseOnEscape() { bool was = Open; Open = false; return was; }

        MatchRunner runner;
        VisualElement block, window;
        Label sub;
        Button button, buy;
        readonly Button[] cast = new Button[3];
        readonly Label[] names = new Label[2], texts = new Label[2], costs = new Label[2];
        Match boundTo;
        int shownTick;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            boundTo = null;
            Open = false;
            foreach (var n in new[] { BlockName, WindowName }) { var old = root.Q(n); if (old != null) old.RemoveFromHierarchy(); }
            var hud = root.Q("hud") ?? root;

            block = HudArt.Box("console-section bb-block", null, BlockName);
            block.pickingMode = PickingMode.Position;
            block.style.display = DisplayStyle.None;
            button = new Button(Toggle) { name = ButtonName, focusable = false };
            button.ClearClassList();
            button.AddToClassList("bb-button");
            HudArt.Text("Last Stand", "bb-button__title", button);
            sub = HudArt.Text("", "bb-button__sub", button, "last-stand-text");
            block.Add(button);
            var board = root.Q(BuildBoardHud.BlockName);
            if (board != null && board.parent != null) board.parent.Insert(board.parent.IndexOf(board) + 1, block); else hud.Add(block);

            window = StreamControls.Panel(WindowName);
            WindowFrame.Attach(window);
            var w = window.style;
            w.position = Position.Absolute; w.right = 8; w.bottom = 236; w.width = 480; w.display = DisplayStyle.None;
            var head = StreamControls.Row(window);
            StreamControls.Word("Last Stand: spend it all", 16, head).style.flexGrow = 1;
            StreamControls.Small(head, "last-stand-close", "Close (Esc)", () => Open = false);
            var pair = StreamControls.Row(window);
            pair.style.alignItems = Align.Stretch;
            for (int i = 0; i < 2; i++)
            {
                var card = new VisualElement { name = "last-stand-card-" + i };
                card.AddToClassList("bb-option");
                card.AddToClassList("bb-option--open");
                card.style.marginRight = 4;
                pair.Add(card);
                HudArt.Text(i == 0 ? "For your soldiers, once" : "A spell, again and again", "bb-option__text", card).style.fontSize = 12;
                names[i] = HudArt.Text("", "bb-option__name", card);
                texts[i] = HudArt.Text("", "bb-option__text", card);
                texts[i].style.flexGrow = 1;
                costs[i] = HudArt.Text("", "bb-option__text", card, "last-stand-cost-" + i);
                costs[i].style.fontSize = 13;
                var row = StreamControls.Row(card);
                if (i == 0) { buy = StreamControls.Small(row, BuyName, "Buy", () => runner.Enqueue(new BuyLastStand { Player = runner.HumanPlayer })); continue; }
                for (int k = 0; k < cast.Length; k++)
                {
                    int lane = k;
                    cast[k] = StreamControls.Small(row, CastName + k, "Cast", () => runner.Enqueue(new CastLastStand { Player = runner.HumanPlayer, Lane = lane }));
                }
            }
            hud.Add(window);
        }

        static void Show(VisualElement e, bool on) { e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }

        static void Say(Label l, string text) { if (l.text != text) l.text = text; }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || window == null) return;
            var s = m.State; var d = m.Defs;
            int me = runner.HumanPlayer;
            if (boundTo != m) { boundTo = m; shownTick = -1; Open = false; }
            bool on = StreamLastStand.Open(s, d, me) && s.Winner == Winner.None && !SeatSystem.IsOut(s, me);
            Show(window, on && Open);
            bool ready = on && (StreamLastStand.CanBuy(s, d, me) || StreamLastStand.CanCast(s, d, me));
            button.EnableInClassList(BuildBoardHud.ReadyClass, ready);
            button.EnableInClassList(BuildBoardHud.BrightClass, ready && ((int)(Time.unscaledTime / 0.55f) & 1) == 0);
            if (shownTick >= 0 && s.Tick >= shownTick && s.Tick < shownTick + 3) return;
            shownTick = s.Tick;
            Show(block, on);
            if (!on) return;
            var mine = StreamLastStand.Of(s, d, me);
            var side = StreamLastStand.Side(s, me);
            string wait = side.Wait > 0 ? "Ready in " + HudArt.Clock(HudArt.Seconds(side.Wait)) : null;
            Say(sub, ready ? "Ready" : wait ?? "Save up");
            Card(0, mine.buff, StreamLastStand.Rules(d).buffCost, s, me);
            Card(1, mine.spell, StreamLastStand.SpellCost(s, d, me), s, me);
            if (side.Buff) { Say(costs[0], "Your soldiers have it"); costs[0].style.color = CanPay; }
            Show(buy, !side.Buff);
            StreamControls.SetOn(buy, StreamLastStand.CanBuy(s, d, me));
            int lanes = Lanes.Count(s.Map);
            for (int i = 0; i < cast.Length; i++)
            {
                Show(cast[i], mine.spell.trail ? i < lanes : i == 0);
                Say(cast[i].Q<Label>(), wait ?? (mine.spell.trail ? StreamControls.TrailWord(i, lanes) : "Cast"));
                if (wait != null) Show(cast[i], i == 0); // one button that says how long
                StreamControls.SetOn(cast[i], StreamLastStand.CanCast(s, d, me) && !StreamLastStand.Useless(s, d, me, i));
            }
        }

        void Card(int i, StandPower p, StandCost c, MatchState s, int me)
        {
            Say(names[i], p.name);
            Say(texts[i], p.text);
            Say(costs[i], c.gold + " gold, " + c.wood + " wood, " + c.stone + " stone" + (c.food > 0 ? ", " + c.food + " food" : ""));
            costs[i].style.color = StreamLastStand.CanPay(s, me, c) ? CanPay : CannotPay;
        }
    }
}
