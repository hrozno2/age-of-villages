using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Cine
{
    /// <summary>
    /// The Watch cards (a HUD part): when something worth seeing happens (a hero kill, a tower, the Thunderbird, High
    /// noon, a break-in) the match goes on and a small card comes up on the right edge, under the wave
    /// panel: a swatch in the colour of the side whose news it is with the hero's initial (a play mark when no hero
    /// is in it), "WATCH" and the key, what happened in a few words, the hero's name, and a thin bar for the time it
    /// has left (cine.json's alertSeconds). A click, or R for the newest, plays the moment
    /// (<see cref="CineDirector.PlayAlert"/>) and retires the card; a card nobody clicks fades out by itself and
    /// nothing else happens. The newest is on top; at most cine.json's alertMax show. Off with the Offer replays
    /// setting. Anchored to the right edge by a fixed margin and a share of the height, so it sits the same from
    /// 1280x720 to an ultrawide screen, and it is the first child of the HUD, so every panel of the HUD draws over
    /// it. Also forwards the HUD's full-signature events to <see cref="CineMoments"/>. Elements are made when the
    /// HUD is built; a card is reused for the next moment.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class CineAlertChips : IHudPart
    {
        sealed class Chip
        {
            public VisualElement Box, Fill, Swatch;
            public Label Text, Initial, Kicker, Key, Hero;
            public CineAlert Alert;
            public int Serial;
        }

        /// <summary>The key that plays the newest card (R is the Sheriff's Hand's Last Round).</summary>
        public static string KeyName { get { return GameKeys.Watch.Name; } }

        const int Slots = 6;
        MatchRunner runner;
        VisualElement column;
        readonly Chip[] chips = new Chip[Slots];
        CineMoments moments;
        MatchEvents events;

        /// <summary>The chips showing now (for tests).</summary>
        public int Showing
        {
            get
            {
                int n = 0;
                for (int i = 0; i < chips.Length; i++) if (chips[i] != null && chips[i].Alert != null) n++;
                return n;
            }
        }

        public static CineAlertChips Current { get; private set; }

        /// <summary>Tests: clicks the newest chip, as the player would. False if none shows.</summary>
        public bool ClickNewest()
        {
            Chip best = null;
            for (int i = 0; i < chips.Length; i++)
                if (chips[i] != null && chips[i].Alert != null && (best == null || chips[i].Serial > best.Serial)) best = chips[i];
            if (best == null) return false;
            Click(best);
            return true;
        }

        /// <summary>The words on the newest chip ("" when none), for tests.</summary>
        public string NewestText
        {
            get
            {
                Chip best = null;
                for (int i = 0; i < chips.Length; i++)
                    if (chips[i] != null && chips[i].Alert != null && (best == null || chips[i].Serial > best.Serial)) best = chips[i];
                return best != null ? best.Text.text : "";
            }
        }

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.runner = runner;
            Current = this;
            var old = root.Q("cine-alerts");
            if (old != null) old.RemoveFromHierarchy();
            var hud = root.Q("hud") ?? root;
            column = new VisualElement { name = "cine-alerts", pickingMode = PickingMode.Ignore };
            column.style.position = Position.Absolute;
            column.style.right = 10;
            column.style.top = Length.Percent(17);
            column.style.width = 240;
            column.style.alignItems = Align.FlexEnd;
            // Playtest 4: under the HUD's own panels, so an open panel (Formation, a building card) is never written over.
            hud.Insert(0, column);
            for (int i = 0; i < Slots; i++) chips[i] = MakeChip(i);
            Rebind();
        }

        void Rebind()
        {
            var d = CineDirector.Current;
            var m = d != null ? d.Moments : null;
            if (m != moments)
            {
                if (moments != null) moments.Raised -= OnMoment;
                moments = m;
                if (moments != null) moments.Raised += OnMoment;
            }
            if (events != MatchEvents.Current)
            {
                if (events != null) events.Raised -= OnEvent;
                events = MatchEvents.Current;
                if (events != null) events.Raised += OnEvent;
            }
        }

        Chip MakeChip(int i)
        {
            var c = new Chip();
            var cream = new Color(0.96f, 0.9f, 0.78f);
            var brass = new Color(0.79f, 0.63f, 0.26f);
            c.Box = new VisualElement { name = "cine-alert-" + i, pickingMode = PickingMode.Position };
            var b = c.Box.style;
            b.flexDirection = FlexDirection.Row;
            b.alignItems = Align.Center;
            b.width = 236;
            b.marginBottom = 5;
            b.paddingLeft = 6; b.paddingRight = 9; b.paddingTop = 5; b.paddingBottom = 7;
            b.backgroundColor = new Color(0.13f, 0.08f, 0.05f, 0.94f);
            b.borderLeftWidth = 1; b.borderTopWidth = 1; b.borderRightWidth = 1; b.borderBottomWidth = 1;
            b.borderLeftColor = b.borderTopColor = b.borderRightColor = b.borderBottomColor = new Color(brass.r, brass.g, brass.b, 0.6f);
            b.borderTopLeftRadius = 4; b.borderBottomLeftRadius = 4; b.borderTopRightRadius = 4; b.borderBottomRightRadius = 4;
            b.display = DisplayStyle.None;

            // The swatch: the side's colour with the hero's initial, or a play mark.
            c.Swatch = new VisualElement { pickingMode = PickingMode.Ignore };
            var sw = c.Swatch.style;
            sw.width = 36; sw.height = 36; sw.flexShrink = 0; sw.marginRight = 8;
            sw.alignItems = Align.Center; sw.justifyContent = Justify.Center;
            sw.borderLeftWidth = 2; sw.borderTopWidth = 2; sw.borderRightWidth = 2; sw.borderBottomWidth = 2;
            sw.borderLeftColor = sw.borderTopColor = sw.borderRightColor = sw.borderBottomColor = cream;
            sw.borderTopLeftRadius = 3; sw.borderBottomLeftRadius = 3; sw.borderTopRightRadius = 3; sw.borderBottomRightRadius = 3;
            c.Initial = new Label("") { pickingMode = PickingMode.Ignore };
            c.Initial.style.fontSize = 20; c.Initial.style.color = cream;
            c.Initial.style.unityFontStyleAndWeight = FontStyle.Bold;
            c.Initial.style.unityTextAlign = TextAnchor.MiddleCenter;
            c.Initial.style.paddingLeft = 0; c.Initial.style.paddingRight = 0; c.Initial.style.paddingTop = 0; c.Initial.style.paddingBottom = 0;
            c.Initial.style.marginLeft = 0; c.Initial.style.marginRight = 0; c.Initial.style.marginTop = 0; c.Initial.style.marginBottom = 0;
            c.Swatch.Add(c.Initial);
            c.Box.Add(c.Swatch);

            var words = new VisualElement { pickingMode = PickingMode.Ignore };
            words.style.flexGrow = 1; words.style.flexShrink = 1;
            var top = new VisualElement { pickingMode = PickingMode.Ignore };
            top.style.flexDirection = FlexDirection.Row; top.style.alignItems = Align.Center;
            c.Kicker = Small("", brass);
            c.Kicker.style.letterSpacing = 2;
            c.Kicker.style.flexGrow = 1;
            top.Add(c.Kicker);
            // The key cap (only on the newest card, the one the key plays).
            c.Key = Small(KeyName, cream);
            c.Key.style.paddingLeft = 5; c.Key.style.paddingRight = 5;
            c.Key.style.borderLeftWidth = 1; c.Key.style.borderTopWidth = 1; c.Key.style.borderRightWidth = 1; c.Key.style.borderBottomWidth = 2;
            c.Key.style.borderLeftColor = c.Key.style.borderTopColor = c.Key.style.borderRightColor = c.Key.style.borderBottomColor = new Color(cream.r, cream.g, cream.b, 0.55f);
            c.Key.style.borderTopLeftRadius = 3; c.Key.style.borderBottomLeftRadius = 3; c.Key.style.borderTopRightRadius = 3; c.Key.style.borderBottomRightRadius = 3;
            top.Add(c.Key);
            words.Add(top);
            c.Text = new Label("") { pickingMode = PickingMode.Ignore };
            c.Text.style.fontSize = 14; c.Text.style.color = cream;
            c.Text.style.unityFontStyleAndWeight = FontStyle.Bold;
            c.Text.style.letterSpacing = 1;
            c.Text.style.paddingLeft = 0; c.Text.style.paddingRight = 0; c.Text.style.paddingTop = 0; c.Text.style.paddingBottom = 0;
            c.Text.style.marginLeft = 0; c.Text.style.marginTop = 1;
            c.Text.style.whiteSpace = WhiteSpace.Normal;
            words.Add(c.Text);
            c.Hero = Small("", new Color(cream.r, cream.g, cream.b, 0.75f));
            words.Add(c.Hero);
            c.Box.Add(words);

            c.Fill = new VisualElement { pickingMode = PickingMode.Ignore };
            c.Fill.style.position = Position.Absolute;
            c.Fill.style.left = 0; c.Fill.style.bottom = 0; c.Fill.style.height = 2;
            c.Fill.style.backgroundColor = new Color(brass.r, brass.g, brass.b, 0.9f);
            c.Box.Add(c.Fill);
            c.Box.tooltip = "Click (or " + KeyName + ") to watch what happened. The match goes on if you do not.";
            var chip = c;
            c.Box.RegisterCallback<ClickEvent>(_ => Click(chip));
            c.Box.RegisterCallback<PointerEnterEvent>(_ => chip.Box.style.backgroundColor = new Color(0.22f, 0.14f, 0.08f, 0.97f));
            c.Box.RegisterCallback<PointerLeaveEvent>(_ => chip.Box.style.backgroundColor = new Color(0.13f, 0.08f, 0.05f, 0.94f));
            column.Add(c.Box);
            return c;
        }

        static Label Small(string text, Color color)
        {
            var l = new Label(text) { pickingMode = PickingMode.Ignore };
            l.style.fontSize = 10; l.style.color = color;
            l.style.unityFontStyleAndWeight = FontStyle.Bold;
            l.style.paddingLeft = 0; l.style.paddingRight = 0; l.style.paddingTop = 0; l.style.paddingBottom = 0;
            l.style.marginLeft = 0; l.style.marginRight = 0; l.style.marginTop = 0; l.style.marginBottom = 0;
            return l;
        }

        void Click(Chip c)
        {
            var a = c.Alert;
            if (a == null) return;
            var d = CineDirector.Current;
            if (d == null || d.Playing) return;
            Retire(c);
            d.PlayAlert(a);
        }

        void Retire(Chip c)
        {
            if (moments != null && c.Alert != null) moments.Drop(c.Alert);
            c.Alert = null;
            c.Box.style.display = DisplayStyle.None;
        }

        void OnEvent(MatchEvent e)
        {
            // Hero paths round: only a full signature is a big moment ("Full signature: ..." in the sub line).
            if (e.Kind != MatchEventKind.Signature || moments == null || e.Sub == null || !e.Sub.StartsWith("Full")) return;
            string name = e.Text;
            int colon = name != null ? name.LastIndexOf(": ") : -1;
            if (colon >= 0) name = name.Substring(colon + 2);
            moments.Signature(e.Side, e.HeroDef, name);
        }

        void OnMoment(CineAlert a)
        {
            if (column == null) return;
            // Offer replays off: the moment passes unoffered.
            if (!CineSettings.OfferReplays) { if (moments != null) moments.Drop(a); return; }
            var set = CineData.File.settings;
            // Reuse a free chip, else the oldest.
            Chip slot = null, oldest = null;
            int shown = 0;
            for (int i = 0; i < chips.Length; i++)
            {
                var c = chips[i];
                if (c.Alert == null) { if (slot == null) slot = c; continue; }
                shown++;
                if (oldest == null || c.Serial < oldest.Serial) oldest = c;
            }
            if (slot == null || shown >= Mathf.Max(1, set.alertMax)) { slot = oldest; Retire(slot); }
            slot.Alert = a;
            slot.Serial = a.Serial;
            slot.Text.text = a.Chip.ToUpperInvariant();
            var text = CineData.File.text;
            slot.Kicker.text = (text.watch ?? "Watch").ToUpperInvariant();
            bool noon = a.Side < 0;
            bool hero = a.HeroDef >= 0 && !string.IsNullOrEmpty(a.Hero);
            // The swatch is the colour of the hero in it (who may be the one that fell), else of whose news it is.
            int viewer = runner != null ? runner.HumanPlayer : 0;
            slot.Swatch.style.backgroundColor = noon ? HudArt.Noon : hero ? HudArt.Side(a.HeroSide, viewer) : a.Ours ? HudArt.Ally : HudArt.Enemy;
            slot.Initial.text = hero ? Initial(a.Hero) : ">";
            slot.Hero.text = hero ? a.Hero : "";
            slot.Hero.style.display = hero ? DisplayStyle.Flex : DisplayStyle.None;
            slot.Box.style.borderLeftColor = noon ? HudArt.Noon : a.Ours ? HudArt.Ally : HudArt.Enemy;
            slot.Box.style.borderLeftWidth = 4;
            slot.Box.style.display = DisplayStyle.Flex;
            slot.Box.style.opacity = 1f;
            // Newest on top, and the only one with the key cap.
            column.Insert(0, slot.Box);
            for (int i = 0; i < chips.Length; i++) chips[i].Key.style.display = chips[i] == slot ? DisplayStyle.Flex : DisplayStyle.None;
        }

        // One capital for the swatch, kept per letter so a card makes no new string.
        static readonly string[] Letters = MakeLetters();

        static string[] MakeLetters()
        {
            var l = new string[26];
            for (int i = 0; i < 26; i++) l[i] = ((char)('A' + i)).ToString();
            return l;
        }

        static string Initial(string name)
        {
            // "Doc Holliday" shows D; a leading "The " is passed over.
            int at = name.StartsWith("The ") && name.Length > 4 ? 4 : 0;
            char ch = char.ToUpperInvariant(name[at]);
            return ch >= 'A' && ch <= 'Z' ? Letters[ch - 'A'] : "\u2605";
        }

        public void Refresh()
        {
            if (column == null) return;
            if (moments != (CineDirector.Current != null ? CineDirector.Current.Moments : null) || events != MatchEvents.Current) Rebind();
            float life = Mathf.Max(1f, CineData.File.settings.alertSeconds);
            float now = Time.unscaledTime;
            // The key plays the newest card (not while a scene plays, the pause menu is up or the match is over).
            var kb = UnityEngine.InputSystem.Keyboard.current;
            if (kb != null && GameKeys.Watch.Pressed && !kb.ctrlKey.isPressed && !kb.leftCommandKey.isPressed
                && runner != null && runner.Match != null && runner.Match.State.Winner == AgeOfVillages.Sim.Winner.None && !runner.Paused && !runner.MenuUp)
                ClickNewest();
            for (int i = 0; i < chips.Length; i++)
            {
                var c = chips[i];
                if (c.Alert == null) continue;
                if (!c.Alert.Live || c.Alert.Serial != c.Serial) { Retire(c); continue; }
                if (runner != null && runner.Paused) c.Alert.Born += Time.unscaledDeltaTime; // the card waits with the match
                float left = 1f - (now - c.Alert.Born) / life;
                if (left <= 0f) { Retire(c); continue; }
                c.Fill.style.width = Length.Percent(left * 100f);
                // The last two seconds fade out quietly.
                c.Box.style.opacity = Mathf.Clamp01(left * life / 2f);
            }
        }
    }
}
