using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The basic settings as rows of steppers and switches (volume, mute, window, resolution, graphics level, edge-scroll),
    /// built into a menu card; every change is stored at once (<see cref="GameSettings"/>). Shared by the main menu and
    /// the in-match pause menu. The rows read the stored values again while shown, so a change made elsewhere (the M, -
    /// and = keys in the match) shows at once.
    /// </summary>
    public static class SettingsPanel
    {
        /// <summary>How often the shown rows re-read the settings (ms).</summary>
        const long RefreshMs = 100;

        public static void Build(VisualElement parent, Action back)
        {
            var rows = MenuUi.Box("settings", parent, "settings");
            var refresh = new List<Action>();

            Stepper(rows, refresh, "settings-volume", "Master volume", () => Mathf.RoundToInt(GameSettings.Master * 100f) + "%",
                d => GameSettings.SetMaster(GameSettings.Master + d * 0.1f));
            Switch(rows, refresh, "settings-mute", "Sound", () => !GameSettings.Muted, on => GameSettings.SetMuted(!on), "On", "Muted");
            Switch(rows, refresh, "settings-fullscreen", "Window", () => GameSettings.Fullscreen, GameSettings.SetFullscreen, "Fullscreen", "Windowed");

            var sizes = Resolutions();
            Stepper(rows, refresh, "settings-resolution", "Resolution", () => { var r = GameSettings.Resolution; return r.x + " x " + r.y; },
                d =>
                {
                    var r = GameSettings.Resolution;
                    int i = sizes.FindIndex(v => v == r);
                    i = i < 0 ? sizes.Count - 1 : Mathf.Clamp(i + d, 0, sizes.Count - 1);
                    GameSettings.SetResolution(sizes[i].x, sizes[i].y);
                });

            Stepper(rows, refresh, "settings-quality", "Graphics", () => GraphicsQuality.Names[(int)GraphicsQuality.Current],
                d => GraphicsQuality.Set((GraphicsQuality.Level)Mathf.Clamp((int)GraphicsQuality.Current + d, 0, 2)));
            Switch(rows, refresh, "settings-edgepan", "Edge scroll", () => GameSettings.EdgePan, GameSettings.SetEdgePan, "On", "Off");
            if (!SkirmishSetup.CoreFirst) Switch(rows, refresh, "settings-wasd", "Move the view with WASD", () => GameSettings.Wasd, GameSettings.SetWasd, "On", "Off");
            Switch(rows, refresh, "settings-tips", "Tips", () => GameSettings.Tips, GameSettings.SetTips, "On", "Off");
            Switch(rows, refresh, "settings-marks", GroundMarks.Title, () => GroundMarks.Always, GroundMarks.SetAlways, "Always", "When needed");
            Switch(rows, refresh, "settings-audiologs", "Audiologs", () => Audiologs.On, Audiologs.SetOn, "On", "Off");
            ForemanRows(rows, refresh);
            Cine.CineSettings.AddRow(rows, refresh); // cine: Cinematics Full / Short / Off

            var foot = MenuUi.Box("menu-row menu-row--end", rows);
            foot.Add(MenuUi.Button("settings-back", "Back", () => { PlayerPrefs.Save(); back(); }, true));
            rows.schedule.Execute(() => { foreach (var r in refresh) r(); }).Every(RefreshMs);
        }

        /// <summary>
        /// The main menu's settings: the same rows (same names) in four groups, Sound, Game (updates too), Display and Keys; what a
        /// setting does is in its hover text. Back is "settings-back".
        /// </summary>
        public static void BuildGrouped(VisualElement parent, Action back)
        {
            var fe = FrontendText.Load();
            var rows = MenuUi.Box("settings settings--grouped", parent, "settings");
            var refresh = new List<Action>();
            var cols = MenuUi.Box("fe-settings__cols", rows);
            var left = MenuUi.Box("fe-settings__col", cols);
            var right = MenuUi.Box("fe-settings__col", cols);

            var sound = Group(left, "Sound");
            Stepper(sound, refresh, "settings-volume", "Volume", () => Mathf.RoundToInt(GameSettings.Master * 100f) + "%",
                d => GameSettings.SetMaster(GameSettings.Master + d * 0.1f));
            Switch(sound, refresh, "settings-mute", "Sound", () => !GameSettings.Muted, on => GameSettings.SetMuted(!on), "On", "Muted");

            // The game's own switches: one more (updates, say) is one more Switch line here.
            var play = Group(left, "Game");
            Switch(play, refresh, "settings-edgepan", "Edge scroll", () => GameSettings.EdgePan, GameSettings.SetEdgePan, "On", "Off",
                () => "The map scrolls when the pointer touches the edge of the screen.");
            if (!SkirmishSetup.CoreFirst) Switch(play, refresh, "settings-wasd", "Move the view with WASD", () => GameSettings.Wasd, GameSettings.SetWasd, "On", "Off",
                () => "W, A, S and D move the view, as the arrow keys do.");
            Switch(play, refresh, "settings-tips", "Tips", () => GameSettings.Tips, GameSettings.SetTips, "On", "Off",
                () => "Hints, the next step and your heroes' requests in the message log. Off: only warnings and what happens in the match.");
            Switch(play, refresh, "settings-marks", GroundMarks.Title, () => GroundMarks.Always, GroundMarks.SetAlways, "Always", "When needed",
                () => "The build zone, resource circles, tower ranges and the way to the target. When needed: only while you build, point at them or select them.");
            Switch(play, refresh, "settings-audiologs", "Audiologs", () => Audiologs.On, Audiologs.SetOn, "On", "Off",
                () => "Recordings of the people of Kade, offered between matches and found on the campaign map.");
            ForemanRows(play, refresh);
            Cine.CineSettings.AddRow(play, refresh);
            Switch(play, refresh, "settings-update", "Update by itself", () => Updates.Updater.Auto, Updates.Updater.SetAuto, "On", "Off",
                () => "The game looks for a newer version when the menu opens and installs it by itself.");

            var display = Group(right, "Display");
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
                () => fe.Graphics(GraphicsQuality.Current));

            var controls = Group(right, "Keys");
            foreach (var key in fe.keys)
            {
                var row = MenuUi.Box("fe-key", controls);
                MenuUi.Text(key.name, "fe-key__cap", row);
                MenuUi.Text(key.line, "fe-key__line", row);
            }

            var foot = MenuUi.Box("menu-row menu-row--end", rows);
            foot.Add(MenuUi.Button("settings-back", "Back", () => { PlayerPrefs.Save(); back(); }, true));
            rows.schedule.Execute(() => { foreach (var r in refresh) r(); }).Every(RefreshMs);
        }

        // The town foreman's two jobs, in both panels.
        static void ForemanRows(VisualElement parent, List<Action> refresh)
        {
            if (SkirmishSetup.CoreFirst) return; // the core game has no soldiers to merge and no tower helpers
            Switch(parent, refresh, "settings-foreman-merge", "Merge three alike soldiers for me", () => GameSettings.ForemanMerges, GameSettings.SetForemanMerges, "On", "Off",
                () => "When your Smithy can do it. Merging is free.");
            Switch(parent, refresh, "settings-foreman-helpers", "Keep tower helpers built for me", () => GameSettings.ForemanHelpers, GameSettings.SetForemanHelpers, "On", "Off",
                () => "Place one Water Wagon, Ammunition Crate or Hitching Post by a lane tower. Your builder then adds the same kind by your other towers when wood and gold are spare.");
        }

        static VisualElement Group(VisualElement parent, string title)
        {
            var g = MenuUi.Box("fe-group", parent);
            MenuUi.Text(title, "fe-group__title", g);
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
            var row = Row(parent, name, title);
            Button b = null;
            b = MenuUi.Button(name + "-toggle", get() ? on : off, () => { set(!get()); b.text = get() ? on : off; }, false, "settings__switch");
            refresh.Add(() => { string v = get() ? on : off; if (b.text != v) b.text = v; });
            row.Add(b);
            Explain(title, tip, b);
        }

        static void Explain(string title, Func<string> tip, params Button[] on)
        {
            if (tip != null) foreach (var b in on) MenuTip.On(b, () => new TipText(title, tip()));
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
