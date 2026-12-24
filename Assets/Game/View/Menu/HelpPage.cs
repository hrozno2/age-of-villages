using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// How to play: the chapters at the left, the picked one at the right; the same page on the title screen and in the
    /// pause menu. The words are Menu/Resources/help.json. Every number and name in them is read from the game's data
    /// (<see cref="Fill"/>), and the last chapter is the list of keys (<see cref="GameKeys"/>), where they are changed too.
    /// </summary>
    public static class HelpPage
    {
        [Serializable] public sealed class Line { public string icon = "", name = "", text = ""; }
        [Serializable] public sealed class Chapter { public string id = "", title = "", text = ""; public List<Line> lines = new List<Line>(); }
        [Serializable] sealed class Book { public List<Chapter> chapters = new List<Chapter>(); }

        /// <summary>The chapter with the keys.</summary>
        public const string Keys = "keys";
        const string KeyNote = "Click a key to change it. The ones without a frame are fixed.";

        public static List<Chapter> Chapters() { return JsonUtility.FromJson<Book>(Resources.Load<TextAsset>("help").text).chapters; }

        /// <summary>The page, open at <paramref name="chapter"/> (null: the first).</summary>
        public static void Build(VisualElement parent, GameDefs defs, string chapter, Action back)
        {
            var help = MenuUi.Box("help", parent, "help");
            var side = MenuUi.Box("help__side", help);
            var page = new ScrollView(ScrollViewMode.Vertical) { name = "help-page" };
            page.AddToClassList("help__page");
            help.Add(page);
            help.RegisterCallback<DetachFromPanelEvent>(_ => GameKeys.StopListening());
            var chapters = Chapters();
            foreach (var c in chapters)
                side.Add(MenuUi.Button("help-" + c.id, c.title, () => Show(side, page, c, defs), false, "help__tab"));
            MenuUi.Box("menu-grow", side);
            side.Add(MenuUi.Button("help-back", "Back", () => { PlayerPrefs.Save(); back(); }, true));
            Show(side, page, chapters.Find(c => c.id == chapter) ?? chapters[0], defs);
        }

        static void Show(VisualElement side, ScrollView page, Chapter c, GameDefs d)
        {
            GameKeys.StopListening();
            side.Query<Button>(className: "help__tab").ForEach(b => b.EnableInClassList("help__tab--on", b.name == "help-" + c.id));
            page.Clear();
            page.scrollOffset = Vector2.zero;
            MenuUi.Text(c.title, "help__title", page);
            if (c.id == Keys) { KeyList(page); return; }
            MenuUi.Text(Fill(c.text, d), "help__text", page);
            var rows = MenuUi.Box("help__rows", page);
            if (c.id == "win") Map(rows);
            foreach (var l in c.lines) Row(rows, Icon(l.icon), Fill(l.name, d), Fill(l.text, d));
            if (c.id == "heroes") for (int i = 0; i < d.heroes.Count; i++) Row(rows, Face(d.heroes[i].id), d.heroes[i].name, HudArt.RoleWords(d, i), "help__row help__row--half");
            if (c.id == "peoples") foreach (var r in d.races.races) Row(rows, PeoplePortraits.Face(r.id), r.name, FrontendText.Load().Plays(r.id));
        }

        // ---------------- Pictures: the ones the game has ----------------

        static void Row(VisualElement rows, VisualElement picture, string name, string text, string cls = "help__row")
        {
            var row = MenuUi.Box(cls, rows);
            row.Add(picture);
            var words = MenuUi.Box("help__words", row);
            MenuUi.Text(name, "help__name", words);
            if (text.Length > 0) MenuUi.Text(text, "help__line", words);
        }

        static VisualElement Icon(string id)
        {
            var e = id.StartsWith("icon-") ? HudArt.Icon(id) : new DrawnIcon(id);
            e.AddToClassList("help__icon");
            return e;
        }

        static VisualElement Face(string hero)
        {
            var face = MenuUi.Box("help__face");
            PortraitStudio.Ask(hero, 0, "", PortraitStudio.Small, photo => face.style.backgroundImage = new StyleBackground(photo));
            return face;
        }

        static void Map(VisualElement rows)
        {
            var photo = MapPreview.Make(MapLayout.Badlands, 1, 360);
            var map = MenuUi.Box("help__map", rows);
            map.style.backgroundImage = new StyleBackground(photo);
            map.RegisterCallback<DetachFromPanelEvent>(_ => UnityEngine.Object.Destroy(photo));
        }

        // ---------------- Words ----------------

        /// <summary>The text with its keys, names and numbers filled in.</summary>
        public static string Fill(string text, GameDefs d)
        {
            return Regex.Replace(GameKeys.Fill(text), @"\{(\w+):?(\w*)\}", m => Word(m.Groups[1].Value, m.Groups[2].Value, d) ?? m.Value);
        }

        static string Word(string what, string id, GameDefs d)
        {
            var r = d.houseRules.stream;
            switch (what)
            {
                case "objective": return FrontendText.Load().Map(MapLayout.Badlands, null).objective;
                case "tip": return GuideHud.TextOf(id);
                case "building": return d.buildings.Find(b => b.id == id)?.name;
                case "kind": return r.kinds.Find(k => k.unit == id)?.text;
                case "place": return r.places.list.Find(p => p.id == id)?.text;
                case "style": return r.board.builds.Find(b => b.id == id)?.name;
                case "monster": return r.monsterUnits.Find(u => u.id == id)?.name;
                case "brew": return r.brews.Find(b => b.from.Contains(id))?.name;
                case "town": return r.board.townTier.ToString();
                case "boomtown": return r.board.boomtownTier.ToString();
                case "pointevery": return r.board.pointEvery.ToString();
                case "perkcost": return r.board.perkCost.ToString();
                case "flyer": return Minute(r.monsters.Find(k => k.id == r.dragon).firstSpawnTicks);
                case "ghost": return Minute(r.ghostTick);
                case "noon": return Minute(r.noonTicks);
                case "noonstep": return (d.lane.highNoonStepTicks / 10).ToString();
                case "noondamage": return d.lane.highNoonCreepDamageStepPercent.ToString();
                case "noonspeed": return r.noonSpeedPercent.ToString();
                case "noonmost": return r.noonSpeedMost.ToString();
                case "sundown": return Minute(d.lane.sundownTicks);
                default: return null;
            }
        }

        static string Minute(int ticks) { return (ticks / 600).ToString(); }

        // ---------------- Keys ----------------

        static void KeyList(VisualElement page)
        {
            var head = MenuUi.Box("help__keyhead", page);
            var note = MenuUi.Text(KeyNote, "help__text", head, "help-key-note");
            var caps = new List<Button>();
            var changeable = GameKeys.All.FindAll(k => k.Action != null);
            void Say(string news)
            {
                note.text = news.Length > 0 ? news : KeyNote;
                for (int i = 0; i < caps.Count; i++) caps[i].text = changeable[i].Name;
            }
            head.Add(MenuUi.Button("help-keys-reset", "Reset the keys", () => { GameKeys.StopListening(); GameKeys.Reset(); Say(""); }, false, "menu-button--small"));
            string group = "";
            foreach (var key in GameKeys.All)
            {
                if (key.Group != group) MenuUi.Text(group = key.Group, "help__name help__group", page);
                var row = MenuUi.Box("help__key", page);
                if (key.Action == null) MenuUi.Text(key.Shown, "help__cap", row);
                else
                {
                    Button cap = null;
                    cap = MenuUi.Button("help-key-" + key.Id, key.Name, () =>
                    {
                        Say("Press the new key, or Esc to keep the old one.");
                        cap.text = "?";
                        GameKeys.Change(key, Say);
                    }, false, "help__cap");
                    caps.Add(cap);
                    row.Add(cap);
                }
                MenuUi.Text(key.Words, "help__line", row);
            }
        }
    }
}
