using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The settings as rows of steppers and switches in four groups, built into a menu card: the same on the title screen
    /// and in the pause menu. Every change is stored at once (<see cref="GameSettings"/>), and what a setting does is in
    /// its hover text. The rows read the stored values again while shown, so a change made elsewhere (the sound keys in
    /// the match) shows at once. Back is "settings-back".
    /// </summary>
    public static class SettingsPanel
    {
        /// <summary>How often the shown rows re-read the settings (ms).</summary>
        const long RefreshMs = 100;

        /// <summary><paramref name="keys"/> opens the page with every key.</summary>
        public static void Build(VisualElement parent, Action back, Action keys)
        {
            var rows = MenuUi.Box("settings", parent, "settings");
            var refresh = new List<Action>();
            var cols = MenuUi.Box("settings__cols", rows);
            var left = MenuUi.Box("settings__col", cols);
            var right = MenuUi.Box("settings__col", cols);

            Volumes(Group(left, "Sound"), refresh);

            var display = Group(left, "Display");
            Switch(display, refresh, "settings-fullscreen", "Window", () => GameSettings.Fullscreen, GameSettings.SetFullscreen, "Fullscreen", "Windowed");
            var sizes = Resolutions();
            Stepper(display, refresh, "settings-resolution", "Resolution", () => { var r = GameSettings.Resolution; return r.x + " x " + r.y; },
                d =>
                {
                    var r = GameSettings.Resolution;
                    int i = sizes.FindIndex(v => v == r);
                    i = i < 0 ? sizes.Count - 1 : Mathf.Clamp(i + d, 0, sizes.Count - 1);
                    GameSettings.SetResolution(sizes[i].x, sizes[i].y);
                });
            Stepper(display, refresh, "settings-quality", "Graphics", () => GraphicsQuality.Names[(int)GraphicsQuality.Current],
                d => GraphicsQuality.Set((GraphicsQuality.Level)Mathf.Clamp((int)GraphicsQuality.Current + d, 0, 2)),
                () => FrontendText.Load().Graphics(GraphicsQuality.Current));
            Choice(display, refresh, "settings-textsize", "Text size", GameSettings.TextSizes, () => GameSettings.TextSize, GameSettings.SetTextSize,
                () => "Makes every text and panel larger, in the menus and in the match.");

            var play = Group(right, "Game");
            Switch(play, refresh, "settings-edgepan", "Edge scroll", () => GameSettings.EdgePan, GameSettings.SetEdgePan, "On", "Off",
                () => "The map scrolls when the pointer touches the edge of the screen.");
            Switch(play, refresh, "settings-tips", "Tips", () => GameSettings.Tips, GameSettings.SetTips, "On", "Off",
                () => "Hints, the next step and your heroes' requests in the message log. Off: only warnings and what happens in the match.");
            Switch(play, refresh, "settings-marks", GroundMarks.Title, () => GroundMarks.Always, GroundMarks.SetAlways, "Always", "When needed",
                () => "The build zone, resource circles, tower ranges and the way to the target. When needed: only while you build, point at them or select them.");
            Switch(play, refresh, "settings-audiologs", "Audiologs", () => Audiologs.On, Audiologs.SetOn, "On", "Off",
                () => "Recordings of the people of Kade, offered between matches and found on the campaign map.");
            Choice(play, refresh, "settings-cine", "Cinematics", Cine.CineSettings.Names, () => (int)Cine.CineSettings.Current, i => Cine.CineSettings.Set((Cine.CineSettings.Mode)i),
                () => "A film opens each match. Short cuts every film down. Off: none starts by itself.");
            Switch(play, refresh, "settings-cine-offers", "Offer replays", () => Cine.CineSettings.OfferReplays, Cine.CineSettings.SetOfferReplays, "On", "Off",
                () => "When something big happens, a card offers the film of it. Click it or press " + GameKeys.Watch.Name + " to watch; it goes away by itself.");
            Switch(play, refresh, "settings-update", "Update by itself", () => Updates.Updater.Auto, Updates.Updater.SetAuto, "On", "Off",
                () => "The game looks for a newer version when the menu opens and installs it by itself.");

            Row(Group(right, "Keys"), "settings-keys", "Every key and mouse action")
                .Add(MenuUi.Button("settings-keys-open", "See and change", keys, false, "settings__switch"));

            var foot = MenuUi.Box("menu-row menu-row--end", rows);
            foot.Add(MenuUi.Button("settings-back", "Back", () => { PlayerPrefs.Save(); back(); }, true));
            rows.schedule.Execute(() => { foreach (var r in refresh) r(); }).Every(RefreshMs);
        }

        /// <summary>The volume of everything, of the music, the effects and the voices each, and the switch for all sound.</summary>
        static void Volumes(VisualElement rows, List<Action> refresh)
        {
            Volume(rows, refresh, "settings-volume", "Volume", () => GameSettings.Master, GameSettings.SetMaster);
            Volume(rows, refresh, "settings-music", "Music", () => SoundSettings.Get(Bus.Music), v => SoundSettings.Set(Bus.Music, v));
            Volume(rows, refresh, "settings-effects", "Effects", () => SoundSettings.Get(Bus.Fx),
                v => { SoundSettings.Set(Bus.Fx, v); SoundSettings.Set(Bus.Ambience, v); SoundSettings.Set(Bus.Ui, v); });
            Volume(rows, refresh, "settings-voices", "Voices", () => SoundSettings.Get(Bus.Voice), v => SoundSettings.Set(Bus.Voice, v));
            Switch(rows, refresh, "settings-mute", "Sound", () => !GameSettings.Muted, on => GameSettings.SetMuted(!on), "On", "Muted");
        }

        static void Volume(VisualElement rows, List<Action> refresh, string name, string title, Func<float> get, Action<float> set)
        {
            Stepper(rows, refresh, name, title, () => Mathf.RoundToInt(get() * 100f) + "%", d => set(get() + d * 0.1f));
        }

        static VisualElement Group(VisualElement parent, string title)
        {
            var g = MenuUi.Box("settings__group", parent);
            MenuUi.Text(title, "settings__title", g);
            return g;
        }

        static List<Vector2Int> Resolutions()
        {
            var list = new List<Vector2Int>();
            foreach (var r in Screen.resolutions)
            {
                var v = new Vector2Int(r.width, r.height);
                if (v.x >= 1024 && !list.Contains(v)) list.Add(v);
            }
            foreach (var v in new[] { new Vector2Int(1366, 768), new Vector2Int(1600, 900), new Vector2Int(1920, 1080) })
                if (!list.Contains(v)) list.Add(v);
            list.Sort((a, b) => a.x != b.x ? a.x.CompareTo(b.x) : a.y.CompareTo(b.y));
            return list;
        }

        static void Stepper(VisualElement parent, List<Action> refresh, string name, string title, Func<string> value, Action<int> step, Func<string> tip = null)
        {
            var row = Row(parent, name, title);
            var shown = MenuUi.Text(value(), "settings__value", null, name + "-value");
            refresh.Add(() => { string v = value(); if (shown.text != v) shown.text = v; });
            var down = MenuUi.Button(name + "-down", "<", () => { step(-1); shown.text = value(); }, false, "menu-button--small");
            var up = MenuUi.Button(name + "-up", ">", () => { step(1); shown.text = value(); }, false, "menu-button--small");
            row.Add(down); row.Add(shown); row.Add(up);
            Explain(title, tip, down, up);
        }

        static void Switch(VisualElement parent, List<Action> refresh, string name, string title, Func<bool> get, Action<bool> set, string on, string off, Func<string> tip = null)
        {
            Choice(parent, refresh, name, title, new[] { on, off }, () => get() ? 0 : 1, i => set(i == 0), tip);
        }

        // One button that goes on to the next of a few choices.
        static void Choice(VisualElement parent, List<Action> refresh, string name, string title, string[] names, Func<int> get, Action<int> set, Func<string> tip)
        {
            var row = Row(parent, name, title);
            Button b = null;
            b = MenuUi.Button(name + "-toggle", names[get()], () => { set((get() + 1) % names.Length); b.text = names[get()]; }, false, "settings__switch");
            refresh.Add(() => { string v = names[get()]; if (b.text != v) b.text = v; });
            row.Add(b);
            Explain(title, tip, b);
        }

        // The menu and the match have a hover card each.
        static void Explain(string title, Func<string> tip, params Button[] on)
        {
            if (tip == null) return;
            foreach (var b in on)
                if (MenuTip.Current != null) MenuTip.On(b, () => new TipText(title, tip()));
                else HoverCard.Attach(b, () => PanelKit.Words(title, "craft", tip()));
        }

        static VisualElement Row(VisualElement parent, string name, string title)
        {
            var row = MenuUi.Box("settings__row", parent, name);
            MenuUi.Text(title, "settings__key", row);
            var gap = MenuUi.Box("settings__gap", row);
            gap.pickingMode = PickingMode.Ignore;
            return row;
        }
    }
}
