using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The core game's Glacians and Hag Covens, in the bottom bar beside the Build button. Glacians: one button a trail
    /// opens a gallery there, with a word on how it stands. Hag Covens: a Bargain button that glows while an offer waits
    /// and opens the two cards; it never opens by itself.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class DeepRacesHud : IHudPart
    {
        public const string GalleryName = "gallery-block", BargainName = "bargain-block", ButtonName = "bargain-button", WindowName = "bargain-window";

        /// <summary>Whether the two cards show; only a click opens them.</summary>
        public static bool Open { get; private set; }
        public static void Toggle() { Open = !Open; }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Open = false; }

        /// <summary>Esc on this frame: closes the cards and says whether it did.</summary>
        public static bool CloseOnEscape() { bool was = Open; Open = false; return was; }

        MatchRunner runner;
        VisualElement gallery, bargain, window;
        Label galleryText, bargainText, runningText;
        Button button;
        readonly Button[] trails = new Button[3], cards = new Button[2];
        readonly Label[] names = new Label[2], now = new Label[2], later = new Label[2];
        Match boundTo;
        int shownTick;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            boundTo = null;
            Open = false;
            foreach (var n in new[] { GalleryName, BargainName, WindowName }) { var old = root.Q(n); if (old != null) old.RemoveFromHierarchy(); }
            var hud = root.Q("hud") ?? root;

            gallery = HudArt.Box("console-section bb-block", null, GalleryName);
            gallery.pickingMode = PickingMode.Position;
            gallery.style.width = 104;
            HudArt.Text("Gallery", "build-board__caption", gallery);
            galleryText = HudArt.Text("", "bb-button__sub", gallery, "gallery-text");
            var row = StreamControls.Row(gallery);
            for (int i = 0; i < trails.Length; i++)
            {
                int lane = i;
                trails[i] = StreamControls.Small(row, "gallery-trail-" + i, "", () => runner.Enqueue(new OpenGallery { Player = runner.HumanPlayer, Lane = lane }));
                trails[i].style.flexGrow = 1;
            }

            bargain = HudArt.Box("console-section bb-block", null, BargainName);
            bargain.pickingMode = PickingMode.Position;
            button = new Button(Toggle) { name = ButtonName, focusable = false };
            button.ClearClassList();
            button.AddToClassList("bb-button");
            HudArt.Text("Bargain", "bb-button__title", button).style.fontSize = 16; // or the word touches both edges
            bargainText = HudArt.Text("", "bb-button__sub", button, "bargain-text");
            bargain.Add(button);
            HoverCard.Attach(gallery, () => new CardInfo { Title = Rules.gallery.name, Icon = "boon", Hint = Rules.gallery.cardText });
            HoverCard.Attach(button, () => new CardInfo { Title = Rules.covens.name, Icon = "boon", Hint = Rules.covens.cardText });

            var block = root.Q(BuildBoardHud.BlockName);
            foreach (var e in new[] { bargain, gallery })
            {
                e.style.display = DisplayStyle.None;
                if (block != null && block.parent != null) block.parent.Insert(block.parent.IndexOf(block) + 1, e); else hud.Add(e);
            }

            window = StreamControls.Panel(WindowName);
            var w = window.style;
            w.position = Position.Absolute; w.right = 8; w.bottom = 236; w.width = 440; w.display = DisplayStyle.None;
            var head = StreamControls.Row(window);
            runningText = StreamControls.Word("", 16, head, "bargain-title");
            runningText.style.flexGrow = 1; runningText.style.flexBasis = 0; runningText.style.whiteSpace = WhiteSpace.Normal; // a running bargain has a long sentence
            StreamControls.Small(head, "bargain-close", "Close (Esc)", () => Open = false);
            var pair = StreamControls.Row(window);
            pair.style.alignItems = Align.Stretch;
            for (int i = 0; i < 2; i++)
            {
                int place = i;
                cards[i] = new Button(() => { runner.Enqueue(new StrikeBargain { Player = runner.HumanPlayer, Place = place }); Open = false; runner.GetComponent<PlacementController>().RestEscape(); }) { name = "bargain-card-" + i, focusable = false };
                cards[i].ClearClassList();
                cards[i].AddToClassList("bb-option");
                cards[i].AddToClassList("bb-option--open");
                cards[i].style.flexGrow = 1; cards[i].style.flexBasis = 0; cards[i].style.marginRight = 4;
                names[i] = HudArt.Text("", "bb-option__name", cards[i]);
                now[i] = HudArt.Text("", "bb-option__text", cards[i]);
                later[i] = HudArt.Text("", "bb-option__text", cards[i]);
                foreach (var l in new[] { now[i], later[i] }) { l.style.fontSize = 13; l.style.marginTop = 4; }
                now[i].style.color = new Color(0.62f, 0.86f, 0.5f);
                later[i].style.color = new Color(0.96f, 0.6f, 0.48f);
                pair.Add(cards[i]);
            }
            hud.Add(window);
        }

        DeepRules Rules { get { return StreamDeep.Rules(runner.Match.Defs); } }

        static void Show(VisualElement e, bool on) { e.style.display = on ? DisplayStyle.Flex : DisplayStyle.None; }

        static void Say(Label l, string text) { if (l.text != text) l.text = text; }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || window == null) return;
            var s = m.State; var d = m.Defs;
            int me = runner.HumanPlayer;
            if (boundTo != m) { boundTo = m; shownTick = -1; Open = false; }
            bool hag = StreamHags.Of(s, d, me) != null && s.Winner == Winner.None;
            Show(window, hag && Open);
            bool waits = hag && StreamHags.Waits(s, d, me);
            button.EnableInClassList(BuildBoardHud.ReadyClass, waits);
            button.EnableInClassList(BuildBoardHud.BrightClass, waits && ((int)(Time.unscaledTime / 0.55f) & 1) == 0);
            if (shownTick >= 0 && s.Tick >= shownTick && s.Tick < shownTick + 5) return; // the words, twice a second
            shownTick = s.Tick;
            var side = StreamGlacians.Of(s, d, me);
            Show(gallery, side != null && s.Winner == Winner.None);
            Show(bargain, hag);
            if (side != null) Gallery(s, d, me, side);
            if (hag) Bargains(s, d, me, waits);
        }

        void Gallery(MatchState s, GameDefs d, int me, DeepSide side)
        {
            int warn = StreamGlacians.WarnLeft(s, d, me);
            Say(galleryText, side.Mouth == 0 ? side.Wait > 0 ? "Ready in " + HudArt.Clock(HudArt.Seconds(side.Wait)) : "Pick a trail"
                : warn > 0 ? side.Under.Count + " coming up" : side.OpenLeft > 0 ? "Open " + HudArt.Clock(HudArt.Seconds(side.OpenLeft)) : "Closing");
            int lanes = Lanes.Count(s.Map);
            for (int i = 0; i < trails.Length; i++)
            {
                Show(trails[i], i < lanes);
                if (i >= lanes) continue;
                Say(trails[i].Q<Label>(), StreamControls.TrailWord(i, lanes).Substring(0, 1));
                bool open = side.Mouth != 0 && side.Lane == i;
                trails[i].EnableInClassList("current", open);
                StreamControls.SetOn(trails[i], StreamGlacians.CanOpen(s, d, me, i));
                if (open) trails[i].style.backgroundColor = HudArt.Brass;
            }
        }

        void Bargains(MatchState s, GameDefs d, int me, bool waits)
        {
            var r = d.houseRules.stream.deep.covens;
            var x = StreamHags.Of(s, d, me);
            var running = StreamHags.Running(s, d, me);
            int since = s.Tick - r.firstTick, next = since < 0 ? -since : r.everyTicks - since % r.everyTicks;
            int due = running == null ? 0 : x.DealTick + running.laterTicks - s.Tick;
            Say(bargainText, waits ? "Two on offer" : running == null ? "Next in " + HudArt.Clock(HudArt.Seconds(next)) : due > 0 ? "Price in " + HudArt.Clock(HudArt.Seconds(due)) : "Paying");
            Say(runningText, waits ? "Take one, or leave them" : running == null ? "The next offer comes in " + HudArt.Clock(HudArt.Seconds(next)) : running.name + ": " + running.later);
            for (int i = 0; i < 2; i++)
            {
                var b = StreamHags.Offered(s, d, me, i);
                Show(cards[i], b != null);
                cards[i].SetEnabled(waits);
                if (b == null) continue;
                Say(names[i], b.name);
                Say(now[i], "Now: " + b.now);
                Say(later[i], "The price: " + b.later);
            }
        }
    }
}
