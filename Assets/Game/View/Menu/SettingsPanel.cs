using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The basic settings as rows of steppers and switches (volume, mute, window, resolution, quality, edge-scroll),
    /// built into a menu card; every change is stored at once (<see cref="GameSettings"/>). Shared by the main menu and
    /// the in-match pause menu.
    /// </summary>
    public static class SettingsPanel
    {
        public static void Build(VisualElement parent, Action back)
        {
            var rows = MenuUi.Box("settings", parent, "settings");

            Stepper(rows, "settings-volume", "Master volume", () => Mathf.RoundToInt(GameSettings.Master * 100f) + "%",
                d => GameSettings.SetMaster(GameSettings.Master + d * 0.1f));
            Switch(rows, "settings-mute", "Sound", () => !GameSettings.Muted, on => GameSettings.SetMuted(!on), "On", "Muted");
            Switch(rows, "settings-fullscreen", "Window", () => GameSettings.Fullscreen, GameSettings.SetFullscreen, "Fullscreen", "Windowed");

            var sizes = Resolutions();
            Stepper(rows, "settings-resolution", "Resolution", () => { var r = GameSettings.Resolution; return r.x + " x " + r.y; },
                d =>
                {
                    var r = GameSettings.Resolution;
                    int i = sizes.FindIndex(v => v == r);
                    i = i < 0 ? sizes.Count - 1 : Mathf.Clamp(i + d, 0, sizes.Count - 1);
                    GameSettings.SetResolution(sizes[i].x, sizes[i].y);
                });

            Stepper(rows, "settings-quality", "Quality", () =>
                {
                    var names = QualitySettings.names;
                    int q = GameSettings.Quality;
                    return names.Length > 0 && q < names.Length ? names[q] : "Default";
                },
                d => GameSettings.SetQuality(GameSettings.Quality + d));
            Switch(rows, "settings-edgepan", "Edge scroll", () => GameSettings.EdgePan, GameSettings.SetEdgePan, "On", "Off");

            var foot = MenuUi.Box("menu-row menu-row--end", rows);
            foot.Add(MenuUi.Button("settings-back", "Back", back, true));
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

        static void Stepper(VisualElement parent, string name, string title, Func<string> value, Action<int> step)
        {
            var row = Row(parent, name, title);
            var shown = MenuUi.Text(value(), "settings__value", null, name + "-value");
            row.Add(MenuUi.Button(name + "-down", "<", () => { step(-1); shown.text = value(); }, false, "menu-button--small"));
            row.Add(shown);
            row.Add(MenuUi.Button(name + "-up", ">", () => { step(1); shown.text = value(); }, false, "menu-button--small"));
        }

        static void Switch(VisualElement parent, string name, string title, Func<bool> get, Action<bool> set, string on, string off)
        {
            var row = Row(parent, name, title);
            Button b = null;
            b = MenuUi.Button(name + "-toggle", get() ? on : off, () => { set(!get()); b.text = get() ? on : off; }, false, "settings__switch");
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
