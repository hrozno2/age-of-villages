using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View.Cine
{
    /// <summary>
    /// The alert chips for big moments (a HUD part): a short column on the right edge, under the wave panel. Each
    /// chip says what happened in a few words, in the side's colour (the enemy's blue for their advances, your
    /// orange for yours), with a play mark and a thin bar for the time it has left. A click plays the moment's short
    /// scene (<see cref="CineDirector.PlayAlert"/>) and retires the chip; a chip nobody clicks fades out by itself.
    /// The newest is on top; at most cine.json's alertMax show. Also forwards the HUD's full-signature events to
    /// <see cref="CineMoments"/>. Elements are made when the HUD is built; a chip is reused for the next moment.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class CineAlertChips : IHudPart
    {
        sealed class Chip
        {
            public VisualElement Box, Fill;
            public Label Text;
            public CineAlert Alert;
            public int Serial;
        }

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
            column.style.width = 236;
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
            c.Box = new VisualElement { name = "cine-alert-" + i, pickingMode = PickingMode.Position };
            var b = c.Box.style;
            b.flexDirection = FlexDirection.Row;
            b.alignItems = Align.Center;
            b.marginBottom = 5;
            b.paddingLeft = 9; b.paddingRight = 11; b.paddingTop = 5; b.paddingBottom = 7;
            b.backgroundColor = new Color(0.13f, 0.08f, 0.05f, 0.92f);
            b.borderLeftWidth = 4;
            b.borderTopWidth = 1; b.borderRightWidth = 1; b.borderBottomWidth = 1;
            b.borderTopColor = b.borderRightColor = b.borderBottomColor = new Color(0.79f, 0.63f, 0.26f, 0.55f);
            b.borderTopLeftRadius = 3; b.borderBottomLeftRadius = 3; b.borderTopRightRadius = 3; b.borderBottomRightRadius = 3;
            b.display = DisplayStyle.None;
            var play = new Label("»") { pickingMode = PickingMode.Ignore };
            play.style.fontSize = 13; play.style.color = new Color(0.96f, 0.9f, 0.78f);
            play.style.marginRight = 7; play.style.paddingLeft = 0; play.style.paddingRight = 0;
            c.Box.Add(play);
            c.Text = new Label("") { pickingMode = PickingMode.Ignore };
            c.Text.style.fontSize = 14; c.Text.style.color = new Color(0.96f, 0.9f, 0.78f);
            c.Text.style.unityFontStyleAndWeight = FontStyle.Bold;
            c.Text.style.letterSpacing = 1;
            c.Text.style.paddingLeft = 0; c.Text.style.paddingRight = 0;
            c.Text.style.flexShrink = 1;
            c.Text.style.whiteSpace = WhiteSpace.Normal;
            c.Box.Add(c.Text);
            c.Fill = new VisualElement { pickingMode = PickingMode.Ignore };
            c.Fill.style.position = Position.Absolute;
            c.Fill.style.left = 0; c.Fill.style.bottom = 0; c.Fill.style.height = 2;
            c.Fill.style.backgroundColor = new Color(0.79f, 0.63f, 0.26f, 0.9f);
            c.Box.Add(c.Fill);
            c.Box.tooltip = "Click: see what happened";
            var chip = c;
            c.Box.RegisterCallback<ClickEvent>(_ => Click(chip));
            column.Add(c.Box);
            return c;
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
            var ink = a.Ours ? HudArt.Ally : HudArt.Enemy;
            slot.Box.style.borderLeftColor = ink;
            slot.Box.style.display = DisplayStyle.Flex;
            slot.Box.style.opacity = 1f;
            // Newest on top.
            column.Insert(0, slot.Box);
        }

        public void Refresh()
        {
            if (column == null) return;
            if (moments != (CineDirector.Current != null ? CineDirector.Current.Moments : null) || events != MatchEvents.Current) Rebind();
            float life = Mathf.Max(1f, CineData.File.settings.alertSeconds);
            float now = Time.unscaledTime;
            for (int i = 0; i < chips.Length; i++)
            {
                var c = chips[i];
                if (c.Alert == null) continue;
                if (!c.Alert.Live || c.Alert.Serial != c.Serial) { Retire(c); continue; }
                float left = 1f - (now - c.Alert.Born) / life;
                if (left <= 0f) { Retire(c); continue; }
                c.Fill.style.width = Length.Percent(left * 100f);
                // The last two seconds fade out quietly.
                c.Box.style.opacity = Mathf.Clamp01(left * life / 2f);
            }
        }
    }
}
