using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The Sheriff's Hand on the build bar: one slim row of four buttons along the bar's foot, each with its key, name
    /// and price or the time until it is ready. The row stands where the build cards' descriptions were (their hover
    /// cards still say it all), so the bar is no taller than before. While Last Round is open the row offers the fallen
    /// heroes instead, each with its price. A line by the pointer says what the click will do, or why it cannot. Not
    /// there at all in a match without the powers. The buttons hold only their text, rebuilt only when it changes.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class HandHud : IHudPart
    {
        public const string RowName = "hand-row", ReasonName = "hand-reason", BarClass = "build-bar--hand";
        public static readonly string[] ButtonNames = { "hand-patch", "hand-dynamite", "hand-bugle", "hand-lastround" };
        public const string FallenName = "hand-fallen-"; // + the hero's slot

        /// <summary>The line by the pointer now, "" when none (tests).</summary>
        public static string LastReason { get; private set; } = "";

        static readonly Color Plain = new Color(0.24f, 0.15f, 0.08f, 0.95f), Over = new Color(0.40f, 0.26f, 0.14f, 1f), Live = new Color(0.55f, 0.24f, 0.09f, 1f);
        static readonly Color Refused = new Color(1f, 0.62f, 0.5f, 1f);

        MatchRunner runner;
        VisualElement root, bar, row;
        Label reason;
        readonly Button[] powers = new Button[HandState.Powers];
        readonly List<Button> fallen = new List<Button>();
        readonly int[] powerKey = new int[HandState.Powers];
        readonly List<int> fallenKey = new List<int>();
        readonly List<bool> shownFallen = new List<bool>();
        HandView view;
        bool shown, shownPick;
        int shownVersion = -1;
        Vector2 shownPointer;

        public void Build(VisualElement hudRoot, MatchRunner matchRunner)
        {
            runner = matchRunner;
            root = hudRoot;
            Drop(RowName); Drop(ReasonName);
            bar = root.Q("build-bar");
            row = null; reason = null; LastReason = "";
            if (bar == null) return;
            bar.RemoveFromClassList(BarClass);
            view = HandView.Ensure(runner);

            row = new VisualElement { name = RowName, pickingMode = PickingMode.Ignore };
            row.AddToClassList("hand-row");
            for (int i = 0; i < powers.Length; i++)
            {
                var p = (HandPower)i;
                powers[i] = NewButton(ButtonNames[i], () => view.Press(p));
                HoverCard.Attach(powers[i], () => Playing() ? HandText.Card(runner.Match.State, runner.Match.Defs, runner.HumanPlayer, p) : new CardInfo());
                powerKey[i] = int.MinValue;
            }
            fallen.Clear(); fallenKey.Clear(); shownFallen.Clear();
            int team = runner.Match != null ? runner.Match.State.TeamSize : 0;
            for (int i = 0; i < team; i++)
            {
                int slot = i;
                var b = NewButton(FallenName + i, () => view.GetUp(slot));
                b.style.display = DisplayStyle.None;
                fallen.Add(b); fallenKey.Add(int.MinValue); shownFallen.Add(false);
            }
            bar.Add(row);
            row.style.display = DisplayStyle.None;

            // On top of the HUD, never taking the pointer.
            reason = new Label { name = ReasonName, pickingMode = PickingMode.Ignore };
            reason.AddToClassList("hand-reason");
            reason.style.display = DisplayStyle.None;
            (root.Q("hud") ?? root).Add(reason);

            shown = false; shownPick = false; shownVersion = -1;
            Refresh();
        }

        void Drop(string name)
        {
            var old = root.Q(name);
            if (old != null) old.RemoveFromHierarchy();
        }

        Button NewButton(string name, System.Action click)
        {
            var b = new Button(click) { name = name, focusable = false };
            b.ClearClassList();
            b.AddToClassList("hand-button");
            b.style.backgroundColor = Plain;
            b.RegisterCallback<PointerEnterEvent>(e => b.style.backgroundColor = Over);
            b.RegisterCallback<PointerLeaveEvent>(e => { b.style.backgroundColor = Plain; for (int k = 0; k < powerKey.Length; k++) powerKey[k] = int.MinValue; }); // the aimed one gets its colour back
            row.Add(b);
            return b;
        }

        bool Playing() { return runner != null && runner.Match != null && SheriffsHand.Plays(runner.Match.State); }

        public void Refresh()
        {
            if (row == null) return;
            bool on = Playing();
            if (on != shown)
            {
                shown = on;
                bar.EnableInClassList(BarClass, on);
                row.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            }
            RefreshReason(on);
            if (!on) return;
            var s = runner.Match.State; var d = runner.Match.Defs; int me = runner.HumanPlayer;
            bool pick = view.Aiming && view.Power == HandPower.LastRound;
            if (pick != shownPick)
            {
                shownPick = pick;
                for (int i = 0; i < powers.Length; i++) powers[i].style.display = pick ? DisplayStyle.None : DisplayStyle.Flex;
                for (int i = 0; i < fallen.Count; i++) { fallen[i].style.display = DisplayStyle.None; shownFallen[i] = false; fallenKey[i] = int.MinValue; }
            }
            if (pick) { RefreshFallen(s, d, me); return; }
            for (int i = 0; i < powers.Length; i++)
            {
                var p = (HandPower)i;
                bool aiming = view.Aiming && view.Power == p;
                int left = HudArt.Seconds(SheriffsHand.CooldownLeft(s, me, p));
                int cost = p == HandPower.LastRound ? CostOf(s, d, me) : p == HandPower.PatchUp ? d.hand.patchUp.costFood : p == HandPower.Dynamite ? d.hand.dynamite.costWood : 0;
                long have = p == HandPower.PatchUp ? s.Players[me].Food : p == HandPower.Dynamite ? s.Players[me].Wood : s.Players[me].Gold;
                bool idle = p == HandPower.LastRound && cost < 0, poor = cost > 0 && have < cost * 1000L;
                int key = ((left * 4096 + cost + 1) * 4 + (aiming ? 2 : 0) + (poor ? 1 : 0));
                if (key == powerKey[i]) continue;
                powerKey[i] = key;
                powers[i].text = HandText.Button(s, d, me, p, aiming);
                powers[i].style.color = left > 0 || idle ? HudArt.Neutral : poor ? Refused : HudArt.Cream;
                powers[i].style.opacity = left > 0 || idle ? 0.7f : 1f;
                powers[i].style.backgroundColor = aiming ? Live : Plain;
            }
        }

        // What Last Round asks for the hero it would offer first, or -1 with nobody down.
        static int CostOf(MatchState s, GameDefs d, int me)
        {
            var h = Teams.At(s, me, SheriffsHand.LongestWait(s, me));
            return h == null ? -1 : SheriffsHand.LastRoundPrice(d, h);
        }

        void RefreshFallen(MatchState s, GameDefs d, int me)
        {
            int first = SheriffsHand.LongestWait(s, me);
            for (int i = 0; i < fallen.Count; i++)
            {
                var h = Teams.At(s, me, i);
                bool down = h != null && h.Mode == HeroMode.Dead && h.RespawnTicks > 0;
                if (down != shownFallen[i]) { shownFallen[i] = down; fallen[i].style.display = down ? DisplayStyle.Flex : DisplayStyle.None; fallenKey[i] = int.MinValue; }
                if (!down) continue;
                int price = SheriffsHand.LastRoundPrice(d, h);
                bool poor = s.Players[me].Gold < price * 1000L;
                int key = ((HudArt.Seconds(h.RespawnTicks) * 4096 + price) * 4 + (i == first ? 2 : 0) + (poor ? 1 : 0));
                if (key == fallenKey[i]) continue;
                fallenKey[i] = key;
                fallen[i].text = HandText.Fallen(d, h, i == first);
                fallen[i].style.color = poor ? Refused : HudArt.Cream;
            }
        }

        // The line by the pointer: what the click will do, or why it cannot.
        void RefreshReason(bool on)
        {
            string text = !on ? "" : view.Said.Length > 0 ? view.Said : view.Aiming && view.Power == HandPower.LastRound ? "Who gets up? Pick on the bar" : view.Aiming && view.HasSpot ? (view.Reason.Length > 0 ? view.Reason : view.Note) : "";
            int version = on ? view.Version : 0;
            if (version != shownVersion || text != LastReason)
            {
                shownVersion = version;
                if (text != LastReason) { LastReason = text; reason.text = text; }
                bool refused = on && (view.Said.Length > 0 || view.Reason.Length > 0);
                reason.style.color = refused ? Refused : HudArt.Cream;
                reason.style.display = text.Length > 0 ? DisplayStyle.Flex : DisplayStyle.None;
                shownPointer = new Vector2(-1f, -1f);
            }
            if (text.Length == 0 || root.panel == null || view.Pointer == shownPointer) return;
            shownPointer = view.Pointer;
            var p = RuntimePanelUtils.ScreenToPanel(root.panel, new Vector2(shownPointer.x, Screen.height - shownPointer.y));
            var size = root.panel.visualTree.layout;
            // Kept on the screen, and above the pointer near the bottom, off the bar it was pressed on.
            reason.style.left = Mathf.Clamp(p.x + 18f, 0f, Mathf.Max(0f, size.width - 430f));
            reason.style.top = p.y > size.height - 190f ? size.height - 220f : p.y + 18f;
        }
    }
}
