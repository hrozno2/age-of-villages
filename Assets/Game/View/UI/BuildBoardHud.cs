using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The play style as one path (owner, 24 Dec): a Play Style button on the bottom bar that glows while a choice is due
    /// (<see cref="BuildBoard.Due"/>) and never opens anything by itself, and the board it opens, a trail across the desert.
    /// First three cards and nothing else; a click on one opens its trail with the other two folded, a second click takes
    /// it. The later choices are two cards on the own trail, taken the same way; between them the board shows only the own
    /// path. A due small bonus is a window of its own with two cards, taken with one click. It reads the match only; every
    /// change is a <see cref="PickBuild"/>, <see cref="PickBranch"/> or <see cref="PickPerk"/>. P opens and closes it,
    /// 1 to 3 choose a card, Enter takes it, Esc goes back. Hidden in every match without a board.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class BuildBoardHud : IHudPart
    {
        public const string ButtonName = "build-board-button", WindowName = "build-board", BlockName = "build-board-block";
        public const string ReadyClass = "bb-button--ready", BrightClass = "bb-button--bright";
        static string Tip { get { return "How your town fights: one path for the whole match, and one of two each time your Town Hall grows"; } }
        const float PulseSeconds = 0.55f;

        /// <summary>Whether the board shows; only a click (the button, a tip's button) or P opens it.</summary>
        public static bool Open { get; private set; }
        public static void SetOpen(bool on) { Open = on; if (Current != null) Current.picked = -1; }
        public static void Toggle() { SetOpen(!Open); }

        /// <summary>The part built last (tests).</summary>
        public static BuildBoardHud Current { get; private set; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Open = false; Current = null; }

        /// <summary>Esc on this frame: back to the cards, or closes the board; says whether it did either.</summary>
        public static bool CloseOnEscape(int frame)
        {
            if (!Open || Current == null || !Current.shows) return false;
            if (Current.picked >= 0) Current.picked = -1; else Open = false;
            return true;
        }

        MatchRunner runner;
        PlacementController placement;
        VisualElement block, window, page;
        StyleTrail land;
        Button button;
        Label buttonSub;
        readonly List<int> builds = new List<int>(); // this people's three
        Match boundTo;
        bool shows, ready, wasOpen;
        int picked = -1, cards; // the card clicked once, and how many there are
        BoardChoice choice;
        long shownKey = long.MinValue; // what the page was made from

        /// <summary>Whether the button glows now (tests).</summary>
        public bool Ready { get { return ready; } }

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            Current = this;
            runner = matchRunner;
            placement = Object.FindAnyObjectByType<PlacementController>();
            foreach (var n in new[] { BlockName, WindowName }) { var old = root.Q(n); if (old != null) old.RemoveFromHierarchy(); }
            boundTo = null;

            // The button: its own block in the bottom bar, before the trail block.
            block = HudArt.Box("console-section bb-block", null, BlockName);
            block.pickingMode = PickingMode.Position;
            button = NewButton(block, "bb-button", ButtonName, Toggle);
            HudArt.Text("Play\nStyle", "bb-button__title", button);
            buttonSub = HudArt.Text("", "bb-button__sub", button, "build-board-button-sub");
            HoverCard.Tooltips(block);
            block.style.display = DisplayStyle.None;
            var hud = root.Q("hud") ?? root;
            var dock = root.Q("build-dock");
            var strip = dock != null ? dock.Q(StreamControls.StripName) : null;
            if (dock == null) hud.Add(block);
            else if (strip != null) dock.Insert(dock.IndexOf(strip), block);
            else dock.Add(block);

            window = HudArt.Box("build-board", hud, WindowName);
            window.pickingMode = PickingMode.Position;
            land = new StyleTrail();
            window.Add(land);
            page = HudArt.Box("build-board__page", window);
            var close = NewButton(window, "bb-close", "build-board-close", () => SetOpen(false));
            close.text = "x";
            window.style.display = DisplayStyle.None;

            builds.Clear();
            var m = runner != null ? runner.Match : null;
            for (int i = 0; m != null && BuildBoard.On(m.State, m.Defs) && i < BuildBoard.Rules(m.Defs).builds.Count; i++)
                if (BuildBoard.Offers(m.State, m.Defs, runner.HumanPlayer, i)) builds.Add(i);
        }

        void Send(Command c)
        {
            if (placement != null && placement.InputBlocked) return;
            c.Player = runner.HumanPlayer;
            runner.Enqueue(c);
            SetOpen(false); // the button shows the name, the town its new look
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (window == null || m == null) return;
            if (placement == null) placement = Object.FindAnyObjectByType<PlacementController>();
            var s = m.State; var d = m.Defs;
            bool on = BuildBoard.On(s, d) && s.Winner == Winner.None && builds.Count > 0;
            if (boundTo != m) { boundTo = m; SetOpen(false); shownKey = long.MinValue; }
            if (on) ReadKeys(s, d);
            // One board at a time where the town board stands: the one opened last stays.
            if (Open && !wasOpen) { StreamBoard.SetOpen(false); HoverCard.Hide(); }
            else if (Open && StreamBoard.Open) SetOpen(false);
            wasOpen = Open;
            shows = on && Open;
            block.style.display = on ? DisplayStyle.Flex : DisplayStyle.None;
            window.style.display = shows ? DisplayStyle.Flex : DisplayStyle.None;
            button.tooltip = shows ? "" : Tip; // the bubble would lie over the cards
            if (!on) { ready = false; return; }

            int me = runner.HumanPlayer, build = BuildBoard.BuildOf(s, me);
            var due = BuildBoard.Due(s, d, me);
            choice = BuildBoard.Open(s, d, me);
            // Nobody is asked to read while a tower or the town is being hit; the first choice comes before any attack.
            ready = due != BoardChoice.None && !(build >= 0 && MatchNews.Attacked(s));
            string sub = due == BoardChoice.Build ? "Choose one" : due == BoardChoice.Perk ? "Small bonus" : due != BoardChoice.None ? "Choose 1 of 2"
                : build >= 0 ? BuildBoard.Rules(d).builds[build].name : "No hurry";
            if (buttonSub.text != sub) buttonSub.text = sub;
            // The glow: a slow pulse while a choice is due; one class flip a beat, nothing made.
            button.EnableInClassList(ReadyClass, ready);
            button.EnableInClassList(BrightClass, ready && ((int)(Time.unscaledTime / PulseSeconds) & 1) == 0);
            button.EnableInClassList("bb-button--open", shows);
            if (!shows) return;
            long key = (((build + 1L) * 4 + BuildBoard.BranchOf(s, me, 0) + 1) * 4 + BuildBoard.BranchOf(s, me, 1) + 1) * 8 + (int)choice;
            key = (key * 8 + BuildBoard.PerkCount(s, me)) * 8 + picked + 1;
            if (key == shownKey) return;
            shownKey = key;
            Show(s, d, me, build);
        }

        void ReadKeys(MatchState s, GameDefs d)
        {
            var k = Keyboard.current;
            if (k == null || (placement != null && placement.InputBlocked) || (block.panel != null && block.panel.focusController.focusedElement is TextField)) return;
            if (!shows) return;
            for (int i = 0; i < cards; i++) if (k[Key.Digit1 + i].wasPressedThisFrame) Choose(s, d, i);
            if (picked >= 0 && (k.enterKey.wasPressedThisFrame || k.numpadEnterKey.wasPressedThisFrame)) Take();
        }

        // A card clicked: a small bonus is taken at once, a path opens first.
        void Choose(MatchState s, GameDefs d, int card)
        {
            if (choice == BoardChoice.Perk) Send(new PickPerk { Perk = BuildBoard.PerkPair(s, d, runner.HumanPlayer)[card] });
            else picked = card;
        }

        void Take()
        {
            if (choice == BoardChoice.Build) Send(new PickBuild { Build = builds[picked] });
            else Send(new PickBranch { Step = choice == BoardChoice.Town ? 0 : 1, Option = picked });
        }

        // ---------------- The pages, laid out in the board's own 960 by 520 ----------------

        void Show(MatchState s, GameDefs d, int me, int build)
        {
            page.Clear();
            land.Wipe();
            cards = 0;
            window.EnableInClassList("build-board--bonus", choice == BoardChoice.Perk);
            var all = BuildBoard.Rules(d).builds;
            if (choice == BoardChoice.Perk) Bonus(s, d, me);
            else if (choice == BoardChoice.Build && picked < 0) ThreeCards(s, d, all);
            else if (choice == BoardChoice.Build) OnePath(s, d, all);
            else if (choice != BoardChoice.None) TwoCards(s, d, me, all[build]);
            else OwnPath(s, d, me, all[build]);
        }

        void ThreeCards(MatchState s, GameDefs d, List<BoardBuild> all)
        {
            Title("Choose one path for this match", "The other two close. No hurry: your town works on meanwhile.");
            var town = new Vector2(480, 474);
            for (int i = 0; i < builds.Count; i++)
            {
                float x = 24 + i * 312;
                var b = all[builds[i]];
                var card = Card(s, d, b, "build-board-build-" + builds[i], x, 84, 288, 336, 154, Sentence(b));
                StrongWeak(card, b);
                land.Way(false, town, new Vector2(480 + (i - 1) * 170, 452), new Vector2(x + 144, 410));
            }
            land.Mark(town, StyleTrail.Stop.Now);
            HudArt.Text("Your town", "bb-stop bb-stop--under", At(page, "", 420, 496, 120, 20));
            Plant(60, 452, 46); Plant(880, 446, 54);
        }

        void OnePath(MatchState s, GameDefs d, List<BoardBuild> all)
        {
            var b = all[builds[picked]];
            Title(b.name, "One path for the whole match. Here is where it leads.");
            var card = Card(s, d, b, null, 24, 84, 240, 292, 134, null);
            StrongWeak(card, b);
            for (int i = 0, y = 388; i < builds.Count; i++)
            {
                int k = i;
                cards++;
                if (i == picked) continue;
                var fold = NewButton(page, "bb-fold", "build-board-build-" + builds[i], () => picked = k);
                Place(fold, 24, y, 240, 38);
                y += 46;
                KeyCap(fold, (i + 1).ToString());
                HudArt.Text(all[builds[i]].name, "bb-fold__name", fold);
            }
            var r = BuildBoard.Rules(d);
            land.Way(false, new Vector2(256, 140), new Vector2(390, 122), new Vector2(606, 142), new Vector2(822, 122), new Vector2(970, 136));
            for (int i = 0; i < 3; i++)
            {
                land.Mark(new Vector2(390 + i * 216, i == 1 ? 142 : 122), i == 0 ? StyleTrail.Stop.Now : StyleTrail.Stop.Ahead);
                var note = At(page, "bb-note", 288 + i * 216, 170, 204, i == 0 ? 186 : 96);
                HudArt.Text(i == 0 ? "From the start" : "Town Hall level " + (i == 1 ? r.townTier : r.boomtownTier), "bb-note__head", note);
                var pair = i == 1 ? b.town : b.boomtown;
                HudArt.Text(i == 0 ? b.text : "You choose one of two:\n" + pair[0].name + "\nor " + pair[1].name, "bb-note__text", note);
            }
            Plant(604, 290, 46); Plant(846, 278, 60);
            var first = At(page, "bb-note bb-first", 288, 362, 636, 74);
            HudArt.Text("Build first with it", "bb-note__head", first);
            var row = HudArt.Box("bb-first__row", first);
            for (int i = 0; i < b.firstBuild.Count; i++)
            {
                KeyCap(row, (i + 1).ToString()).AddToClassList("bb-first__number");
                HudArt.Text(b.firstBuild[i], "bb-first__text", row);
            }
            Decide("Play " + b.name, 512, 444, 412);
            var back = NewButton(page, "bb-back", "build-board-back", () => picked = -1);
            Place(back, 288, 444, 208, 52);
            HudArt.Text("Back to all three", "bb-back__text", back);
            KeyCap(back, "Esc");
        }

        void TwoCards(MatchState s, GameDefs d, int me, BoardBuild b)
        {
            int step = choice == BoardChoice.Town ? 0 : 1;
            var r = BuildBoard.Rules(d);
            Title("Town Hall level " + (step == 0 ? r.townTier : r.boomtownTier) + ": choose one of two", "Your path goes on. The other one closes. No hurry.");
            Stops(s, me, b, step + 1);
            for (int i = 0; i < 2; i++)
            {
                var o = (step == 0 ? b.town : b.boomtown)[i];
                Card(s, d, o, "build-board-option-" + i, 88 + i * 412, 190, 372, 236, 132, o.text).EnableInClassList("bb-card--picked", i == picked);
            }
            if (picked >= 0) Decide("Take " + (step == 0 ? b.town : b.boomtown)[picked].name, 274, 440, 412);
            Plant(30, 440, 50); Plant(892, 432, 44);
        }

        void OwnPath(MatchState s, GameDefs d, int me, BoardBuild b)
        {
            int town = BuildBoard.BranchOf(s, me, 0), boom = BuildBoard.BranchOf(s, me, 1);
            Title("Your path: " + b.name, "Yours for the whole match.");
            int next = town < 0 ? 1 : boom < 0 ? 2 : 3;
            Stops(s, me, b, next);
            for (int i = 0; i < next; i++)
            {
                BoardOption o = i == 0 ? b : i == 1 ? b.town[town] : b.boomtown[boom];
                Card(s, d, o, null, 30 + i * 310, 184, 280, 300, 130, o.text);
            }
            if (next == 3) return;
            var r = BuildBoard.Rules(d);
            var note = At(page, "bb-note", 30 + next * 310, 184, 280, 96);
            HudArt.Text("Next: Town Hall level " + (next == 1 ? r.townTier : r.boomtownTier), "bb-note__head", note);
            HudArt.Text("You choose one of two. The Play Style button glows then.", "bb-note__text", note);
            Plant(140 + next * 310, 400, 60);
        }

        // The own trail with its three stops, the names of the passed ones over them.
        void Stops(MatchState s, int me, BoardBuild b, int now)
        {
            var at = new[] { new Vector2(170, 132), new Vector2(480, 146), new Vector2(790, 132) };
            land.Way(true, new Vector2(-10, 146), at[0]);
            for (int i = 0; i < 2; i++) land.Way(i < now, at[i], new Vector2(325 + i * 310, i == 0 ? 130 : 150), at[i + 1]);
            for (int i = 0; i < 3; i++) land.Mark(at[i], i < now ? StyleTrail.Stop.Passed : i == now ? StyleTrail.Stop.Now : StyleTrail.Stop.Ahead);
            if (choice == BoardChoice.None) return; // the cards under the stops say it
            for (int i = 0; i < now; i++)
                HudArt.Text(i == 0 ? b.name : b.town[BuildBoard.BranchOf(s, me, 0)].name, "bb-stop bb-stop--under", At(page, "", 70 + i * 310, 158, 200, 22));
        }

        void Bonus(MatchState s, GameDefs d, int me)
        {
            Title("A small bonus", "Your town has grown. Take one of these two, on top of your play style.");
            var pair = BuildBoard.PerkPair(s, d, me);
            for (int i = 0; i < pair.Count; i++)
            {
                var o = BuildBoard.Rules(d).perks[pair[i]];
                Card(s, d, o, "build-board-perk-" + pair[i], 16 + i * 262, 74, 250, 172, 92, o.text);
            }
        }

        // ---------------- Their parts ----------------

        void Title(string title, string under)
        {
            HudArt.Text(title, "build-board__title", page, "build-board-title");
            HudArt.Text(under, "build-board__under", page, "build-board-under");
        }

        // A poster: the picture with the key over it, the name, and the words; without a name it only shows.
        Button Card(MatchState s, GameDefs d, BoardOption o, string name, float x, float y, float w, float h, float picture, string text)
        {
            int k = cards;
            var card = NewButton(page, "bb-card", name, () => { if (name != null) Choose(s, d, k); });
            Place(card, x, y, w, h);
            card.EnableInClassList("bb-card--open", name != null);
            string wiki = choice == BoardChoice.Perk ? "bonuses" : "style:" + (o as BoardBuild ?? BuildBoard.Rules(d).builds[BuildBoard.BuildOf(s, runner.HumanPlayer)]).id;
            AskButton.Mark(card, () => wiki);
            var sky = HudArt.Box("bb-card__sky", card);
            sky.style.height = picture;
            sky.style.backgroundImage = new StyleBackground(PortraitStudio.Homeland(PlaceholderModels.RaceOf(runner.HumanPlayer)));
            var figures = HudArt.Box("bb-card__figures", sky);
            PortraitStudio.AskGroup(Cast(d, o), runner.HumanPlayer, 2 * (int)w, 2 * (int)picture, t => figures.style.backgroundImage = new StyleBackground(t));
            if (name != null) { KeyCap(sky, (k + 1).ToString()).AddToClassList("bb-key--corner"); cards++; }
            var b = o as BoardBuild;
            if (b != null && choice == BoardChoice.Build) HudArt.Text(b.forWhom + (b.firstPick ? ": fine for a first match" : ""), "bb-card__whom" + (b.firstPick ? " bb-card__whom--easy" : ""), sky);
            HudArt.Text(o.name, "bb-card__name", card);
            if (text != null) HudArt.Text(text, "bb-card__text", card);
            return card;
        }

        static void StrongWeak(VisualElement card, BoardBuild b)
        {
            foreach (var (head, text, cls) in new[] { ("Strong", b.strong, "bb-fact--strong"), ("Weak", b.weak, "bb-fact--weak") })
            {
                var row = HudArt.Box("bb-fact " + cls, card);
                HudArt.Text(head, "bb-fact__head", row);
                HudArt.Text(text, "bb-fact__text", row);
            }
        }

        void Decide(string text, float x, float y, float w)
        {
            var go = NewButton(page, "bb-go", "build-board-confirm", Take);
            Place(go, x, y, w, 52);
            HudArt.Text(text, "bb-go__text", go);
            KeyCap(go, "Enter");
        }

        void Plant(float x, float y, float size) { var p = StyleTrail.Plant(size); Place(p, x, y, size, size); page.Insert(0, p); }

        static Label KeyCap(VisualElement parent, string key) { return HudArt.Text(key, "bb-key", parent); }

        static VisualElement At(VisualElement parent, string cls, float x, float y, float w, float h) { var e = HudArt.Box(cls, parent); Place(e, x, y, w, h); return e; }

        static void Place(VisualElement e, float x, float y, float w, float h)
        {
            e.style.position = Position.Absolute;
            e.style.left = x; e.style.top = y; e.style.width = w; e.style.height = h;
        }

        static Button NewButton(VisualElement parent, string cls, string name, System.Action click)
        {
            var b = new Button(click) { name = name, focusable = false };
            b.ClearClassList();
            b.AddToClassList(cls);
            parent.Add(b);
            return b;
        }

        static string Sentence(BoardOption o) { int end = o.text.IndexOf(". "); return end < 0 ? o.text : o.text.Substring(0, end + 1); }

        // Who stands in an option's picture, from what it does: see PortraitStudio.AskGroup for the signs before an id.
        static string[] Cast(GameDefs d, BoardOption o)
        {
            if (o.stationFree) return new[] { "#railstation" };
            if (o.towerChill > 0) return new[] { "#watchtower" };
            if (o.mendTicks > 0) return new[] { "#townhall" };
            if (o.groveMore > 0) return new[] { "deputy", "#grove", "deputy" };
            if (o.galleryWaitLess + o.galleryTravelLess + o.galleryDaze > 0) return new[] { "deputy", "#gallerymouth", "gunslinger" };
            if (!string.IsNullOrEmpty(o.hunter)) return new[] { o.hunter, "!marshal" };
            if (o.turnPoints > 0 || o.strikeTurns) return new[] { "!deputy", "deputy", "!gunslinger" };
            if (o.strikeTicks + o.chill > 0) return new[] { "!gunslinger", "!deputy", "!gunslinger" };
            if (!string.IsNullOrEmpty(o.escort)) return new[] { string.IsNullOrEmpty(o.faster) ? "deputy" : o.faster, o.escort, string.IsNullOrEmpty(o.faster) ? "gunslinger" : o.faster };
            if (o.shieldPercent > 0) return new[] { "deputy", "ironwagon", "deputy" };
            if (o.jumpTiles + o.sparkMore + o.marchPercent > 0) return new[] { "deputy", "gunslinger", "deputy" };
            if (o.seeHeroes || o.heroGold > 0) return new[] { "!marshal" };
            if (o.towerSightPercent > 0) return new[] { "#watchtower" };

            var cast = new List<string>();
            void Add(string unit) { if (!string.IsNullOrEmpty(unit) && !cast.Contains(unit) && cast.Count < 3) cast.Add(unit); }
            void Homes(List<string> ids) { if (ids != null) foreach (var id in ids) { int at = DefIndex.Building(d, id); if (at >= 0) Add(d.buildings[at].unlocksUnit); } }
            Add(o.faster); Add(o.stampedeUnit); Add(o.roarUnit);
            if (cast.Count == 0) { Homes(o.early); Homes(o.buildings); }
            if (cast.Count == 0) cast.Add("deputy");
            while (cast.Count < 3) cast.Add(cast[0]);
            return cast.ToArray();
        }
    }
}
