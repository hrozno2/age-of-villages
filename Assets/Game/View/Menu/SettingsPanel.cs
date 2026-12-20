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
            Switch(rows, refresh, "settings-audiologs", "Audiologs", () => Audiologs.On, Audiologs.SetOn, "On", "Off");
            Cine.CineSettings.AddRow(rows, refresh); // cine: Cinematics Full / Short / Off

            var foot = MenuUi.Box("menu-row menu-row--end", rows);
            foot.Add(MenuUi.Button("settings-back", "Back", back, true));
            rows.schedule.Execute(() => { foreach (var r in refresh) r(); }).Every(RefreshMs);
        }

        /// <summary>
        /// The main menu's settings: the same rows (same names) in groups (Sound, Controls, Display, Updates), with what
        /// the picked graphics level does spelled out under it and the game's keys listed. Back is "settings-back".
        /// </summary>
        public static void BuildGrouped(VisualElement parent, Action back)
        {
            var fe = FrontendText.Load();
            var rows = MenuUi.Box("settings settings--grouped", parent, "settings");
            var refresh = new List<Action>();
            var cols = MenuUi.Box("fe-settings__cols", rows);
            var left = MenuUi.Box("fe-settings__col", cols);
            var right = MenuUi.Box("fe-settings__col", cols);

            var sound = Group(left, "SOUND");
            Stepper(sound, refresh, "settings-volume", "Master volume", () => Mathf.RoundToInt(GameSettings.Master * 100f) + "%",
                d => GameSettings.SetMaster(GameSettings.Master + d * 0.1f));
            Switch(sound, refresh, "settings-mute", "Sound", () => !GameSettings.Muted, on => GameSettings.SetMuted(!on), "On", "Muted");

            var controls = Group(left, "CONTROLS");
            Switch(controls, refresh, "settings-edgepan", "Edge scroll", () => GameSettings.EdgePan, GameSettings.SetEdgePan, "On", "Off");
            foreach (var key in fe.keys)
            {
                var row = MenuUi.Box("fe-key", controls);
                MenuUi.Text(key.name, "fe-key__cap", row);
                MenuUi.Text(key.line, "fe-key__line", row);
            }

            var display = Group(right, "DISPLAY");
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
                d => GraphicsQuality.Set((GraphicsQuality.Level)Mathf.Clamp((int)GraphicsQuality.Current + d, 0, 2)));
            var levels = MenuUi.Box("fe-levels", display);
            var pips = new List<VisualElement>();
            for (int i = 0; i < 3; i++)
            {
                var pip = MenuUi.Box("fe-levels__pip", levels);
                MenuUi.Text(GraphicsQuality.Names[i], "fe-levels__name", pip);
                pips.Add(pip);
            }
            var explain = MenuUi.Text(fe.Graphics(GraphicsQuality.Current), "fe-explain", display, "settings-quality-explain");
            Action showLevel = () =>
            {
                string t = fe.Graphics(GraphicsQuality.Current);
                if (explain.text != t) explain.text = t;
                for (int i = 0; i < pips.Count; i++) pips[i].EnableInClassList("fe-levels__pip--on", i == (int)GraphicsQuality.Current);
            };
            showLevel();
            refresh.Add(showLevel);

            var updates = Group(right, "UPDATES");
            Switch(updates, refresh, "settings-update", "Update by itself", () => Updates.Updater.Auto, Updates.Updater.SetAuto, "On", "Off");

            var foot = MenuUi.Box("menu-row menu-row--end", rows);
            foot.Add(MenuUi.Button("settings-back", "Back", back, true));
            rows.schedule.Execute(() => { foreach (var r in refresh) r(); }).Every(RefreshMs);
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

        static void Stepper(VisualElement parent, List<Action> refresh, string name, string title, Func<string> value, Action<int> step)
        {
            var row = Row(parent, name, title);
            var shown = MenuUi.Text(value(), "settings__value", null, name + "-value");
            refresh.Add(() => { string v = value(); if (shown.text != v) shown.text = v; });
            row.Add(MenuUi.Button(name + "-down", "<", () => { step(-1); shown.text = value(); }, false, "menu-button--small"));
            row.Add(shown);
            row.Add(MenuUi.Button(name + "-up", ">", () => { step(1); shown.text = value(); }, false, "menu-button--small"));
        }

        static void Switch(VisualElement parent, List<Action> refresh, string name, string title, Func<bool> get, Action<bool> set, string on, string off)
        {
            var row = Row(parent, name, title);
            Button b = null;
            b = MenuUi.Button(name + "-toggle", get() ? on : off, () => { set(!get()); b.text = get() ? on : off; }, false, "settings__switch");
            refresh.Add(() => { string v = get() ? on : off; if (b.text != v) b.text = v; });
            row.Add(b);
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
