using System;
using System.Collections.Generic;
using System.Linq;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The wiki, over the whole screen: a search field at the top, the categories at the left, one page at the right. The
    /// title screen, the pause menu and the i button of the match (<see cref="AskButton"/>) open it (<see cref="Open"/>); closing it leads back
    /// to exactly where the player was. What it says is <see cref="WikiBook"/>'s.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class WikiPage : VisualElement
    {
        /// <summary>Opens the wiki at a page (null: the start). The screen that is on sets it.</summary>
        public static Action<string> Open;

        /// <summary>The player reads, or asks with the i button (<see cref="AskButton"/>): the match takes no keys and no clicks, and everything stays as it is.
        /// Until the end of the frame that ends it: the click or Esc that did so does nothing else.</summary>
        public static bool Reading
        {
            get { return reading || endedAt == Time.frameCount; }
            set { if (reading && !value) endedAt = Time.frameCount; reading = value; }
        }
        static bool reading;
        static int endedAt = -1;

        const int PhotoWidth = 420, PhotoHeight = 280;
        const string KeyNote = "Click a key to change it. The ones without a frame are fixed.";

        readonly WikiBook book;
        readonly TextField search;
        readonly VisualElement side, hits;
        readonly ScrollView page;
        readonly Button back, forward;
        readonly List<string> visited = new List<string>();
        int at = -1, pickedHit;

        public string Showing { get { return visited[at]; } }

        public WikiPage(Match match, string id, Action close)
        {
            book = WikiBook.For(match);
            name = "wiki";
            AddToClassList("wiki");
            AddToClassList("fe-modal"); // the menu's focus ring stays inside
            Wood.Nail(this, false);

            var head = MenuUi.Box("wiki__head", this);
            MenuUi.Text("Wiki", "wiki__title", head);
            back = Arrow(head, "wiki-back", "<", -1);
            forward = Arrow(head, "wiki-forward", ">", 1);
            search = new TextField { name = "wiki-search" };
            search.AddToClassList("wiki__search");
            search.textEdition.placeholder = "Search: a building, a hero, a word";
            search.RegisterValueChangedCallback(e => ShowHits(e.newValue));
            search.RegisterCallback<KeyDownEvent>(Typed, TrickleDown.TrickleDown);
            head.Add(search);
            var shut = MenuUi.Button("wiki-close", "", close, false, "wiki__close");
            MenuUi.Text("Close", "wiki__cat-name", shut);
            MenuUi.Text("Esc", "wiki__cap", shut);
            head.Add(shut);

            var body = MenuUi.Box("wiki__body", this);
            side = MenuUi.Box("wiki__side wood-well", body);
            foreach (var c in book.Categories)
            {
                var b = MenuUi.Button("wiki-cat-" + c.id, "", () => Go(c.id), false, "wiki__cat");
                b.Add(Icon(c.icon));
                MenuUi.Text(c.name, "wiki__cat-name", b);
                side.Add(b);
            }
            page = new ScrollView(ScrollViewMode.Vertical) { name = "wiki-page" };
            page.AddToClassList("wiki__page");
            page.AddToClassList("wood-well");
            body.Add(page);
            hits = MenuUi.Box("wiki__hits hidden", this, "wiki-hits");

            RegisterCallback<AttachToPanelEvent>(_ => { Reading = GameKeys.Quiet = true; schedule.Execute(() => search.Focus()); });
            RegisterCallback<DetachFromPanelEvent>(_ => { GameKeys.StopListening(); Reading = GameKeys.Quiet = false; PlayerPrefs.Save(); });
            Go(id != null && book.NameOf(id) != null ? id : "start");
        }

        Button Arrow(VisualElement parent, string name, string sign, int by)
        {
            var b = MenuUi.Button(name, sign, () => { at += by; Show(); }, false, "wiki__arrow");
            parent.Add(b);
            return b;
        }

        /// <summary>To a page or a category; what was ahead in the history is gone.</summary>
        public void Go(string id)
        {
            visited.RemoveRange(at + 1, visited.Count - at - 1);
            visited.Add(id);
            at++;
            search.SetValueWithoutNotify("");
            Show();
        }

        void Show()
        {
            GameKeys.StopListening();
            hits.AddToClassList("hidden");
            back.SetEnabled(at > 0);
            forward.SetEnabled(at < visited.Count - 1);
            page.Clear();
            page.scrollOffset = Vector2.zero;
            var entry = book.Find(Showing);
            string category = entry != null ? entry.category : Showing;
            side.Query<Button>(className: "wiki__cat").ForEach(b =>
            {
                bool on = b.name == "wiki-cat-" + category;
                b.EnableInClassList("wiki__cat--on", on);
                b.Q<DrawnIcon>()?.Set(book.FindCategory(b.name.Substring("wiki-cat-".Length)).icon, on ? new Color32(0x23, 0x14, 0x05, 255) : HudArt.Cream);
            });
            if (Showing == WikiBook.Keys) KeyList();
            else if (entry != null) ShowEntry(entry);
            else ShowCategory(Showing);
        }

        // ---------------- Search ----------------

        void Typed(KeyDownEvent e)
        {
            var found = hits.Query<Button>().ToList();
            if (hits.ClassListContains("hidden") || found.Count == 0) return;
            if (e.keyCode == KeyCode.Return || e.keyCode == KeyCode.KeypadEnter) Go(found[pickedHit].userData as string);
            else if (e.keyCode == KeyCode.DownArrow || e.keyCode == KeyCode.UpArrow) Pick(found, pickedHit + (e.keyCode == KeyCode.DownArrow ? 1 : -1));
            else return;
            e.StopPropagation();
        }

        void Pick(List<Button> found, int hit)
        {
            pickedHit = Mathf.Clamp(hit, 0, found.Count - 1);
            for (int i = 0; i < found.Count; i++) found[i].EnableInClassList("wiki__hit--on", i == pickedHit);
        }

        void ShowHits(string typed)
        {
            hits.Clear();
            hits.EnableInClassList("hidden", typed.Trim().Length == 0);
            var ids = book.Search(typed);
            if (ids.Count == 0)
            {
                MenuUi.Text("Nothing found. Try a shorter word.", "wiki__line", hits, "wiki-nothing");
                ids = new List<string> { "win", "town", "round" };
            }
            foreach (var id in ids.Take(5))
            {
                var e = book.Find(id);
                var c = book.FindCategory(id);
                var hit = MenuUi.Button("wiki-hit-" + id, "", () => Go(id), false, "wiki__hit");
                hit.userData = id;
                hit.Add(e != null ? Picture(e, "wiki__hit-picture") : IconBox(c.icon, "wiki__hit-picture"));
                var words = MenuUi.Box("wiki__words", hit);
                MenuUi.Text(book.NameOf(id), "wiki__name", words);
                MenuUi.Text(e == null ? "Category" : e.text.Length > 0 ? e.text : e.brief, "wiki__line wiki__line--one", words);
                hits.Add(hit);
            }
            Pick(hits.Query<Button>().ToList(), 0);
        }

        // ---------------- A category: its pages as cards ----------------

        void ShowCategory(string id)
        {
            var c = book.FindCategory(id);
            if (c.text.Length > 0) MenuUi.Text(c.text, "wiki__text wiki__intro", page);
            foreach (var group in book.In(id))
            {
                if (group.Key.Length > 0) MenuUi.Text(group.Key, "wiki__group", page);
                var row = MenuUi.Box("wiki__cards", page);
                foreach (var e in group)
                {
                    var card = MenuUi.Button("wiki-card-" + e.id, "", () => Go(e.id), false, "wiki__card");
                    card.Add(Picture(e, "wiki__card-picture"));
                    MenuUi.Text(e.name, "wiki__name", card);
                    MenuUi.Text(e.brief, "wiki__line", card);
                    row.Add(card);
                }
            }
        }

        // ---------------- One page ----------------

        void ShowEntry(WikiEntry e)
        {
            var crumbs = MenuUi.Button("wiki-crumb", book.FindCategory(e.category).name + (e.group.Length > 0 ? "  ›  " + e.group : ""), () => Go(e.category), false, "wiki__crumb");
            page.Add(crumbs);
            var columns = MenuUi.Box("wiki__columns", page);
            var left = MenuUi.Box("wiki__left", columns);
            left.Add(e.id == "win" || e.id == "trails-three" ? Map() : Picture(e, "wiki__photo"));
            foreach (var f in e.Facts)
            {
                var row = MenuUi.Box("wiki__fact", left);
                MenuUi.Text(f.Name, "wiki__fact-name", row);
                if (f.Wood + f.Gold > 0) row.Add(Price(f.Wood, f.Gold));
                else MenuUi.Text(f.Text, "wiki__fact-text", row);
            }
            var right = MenuUi.Box("wiki__right", columns);
            MenuUi.Text(e.name, "wiki__heading", right, "wiki-heading");
            if (e.text.Length > 0) MenuUi.Text(e.text, "wiki__text", right);
            if (e.use.Length > 0) { MenuUi.Text("How to use it", "wiki__group", right); MenuUi.Text(e.use, "wiki__text", right); }
            if (e.plan.good.Length > 0) Plan(right, e);
            foreach (var l in e.lines) Line(right, l);
            foreach (var r in e.Rows)
            {
                var row = MenuUi.Box("wiki__links", right);
                MenuUi.Text(r.Title, "wiki__fact-name", row);
                var buttons = MenuUi.Box("wiki__link-buttons", row);
                foreach (var id in r.Pages) buttons.Add(MenuUi.Button("wiki-link-" + id, book.NameOf(id), () => Go(id), false, "wiki__link"));
            }
        }

        static void Line(VisualElement parent, WikiEntry.Line l)
        {
            if (l.icon.Length == 0) { MenuUi.Text(l.name, "wiki__group", parent); return; }
            var row = MenuUi.Box("wiki__row", parent);
            row.Add(IconBox(l.icon, "wiki__icon"));
            var words = MenuUi.Box("wiki__words", row);
            MenuUi.Text(l.name, "wiki__name", words);
            if (l.text.Length > 0) MenuUi.Text(l.text, "wiki__line", words);
            if (l.Wood + l.Gold > 0) row.Add(Price(l.Wood, l.Gold));
        }

        static PriceTag Price(int wood, int gold)
        {
            var tag = new PriceTag();
            tag.Set(wood, gold, 0, true, true, true);
            return tag;
        }

        static void Plan(VisualElement parent, WikiEntry e)
        {
            var row = MenuUi.Box("wiki__plans", parent);
            for (int k = 0; k < 2; k++)
            {
                var side = MenuUi.Box("wiki__plan", row);
                var photo = MenuUi.Box("wiki__plan-photo", side);
                PortraitStudio.AskPlace(e.Of, k == 0 ? e.plan.friends : null, true, PhotoWidth, PhotoHeight, t => photo.style.backgroundImage = new StyleBackground(t));
                var line = MenuUi.Box(k == 0 ? "wiki__verdict wiki__verdict--good" : "wiki__verdict wiki__verdict--bad", side);
                line.Add(Icon(k == 0 ? "icon-i-check" : "icon-i-x"));
                MenuUi.Text(k == 0 ? e.plan.good : e.plan.bad, "wiki__name", line);
            }
        }

        // ---------------- Pictures: the game's own figures and buildings, photographed when they are asked for ----------------

        VisualElement Picture(WikiEntry e, string cls)
        {
            var box = IconBox(e.icon, cls);
            Action<Texture2D> develop = t => { box.Clear(); box.style.backgroundImage = new StyleBackground(t); };
            switch (e.Kind)
            {
                case "building": PortraitStudio.AskPlace(e.Of, null, false, PhotoWidth, PhotoHeight, develop); break;
                case "soldier": PortraitStudio.AskSoldier(e.Of, PhotoWidth, PhotoHeight, develop); break;
                case "hero": Portrait(box, e.Of, "human"); break;
                case "people": Portrait(box, PeoplePortraits.Lead(e.Of), e.Of); break;
                case "style":
                    var opens = e.Rows.Find(r => r.Title == "Opens");
                    if (opens != null) PortraitStudio.AskPlace(book.Find(opens.Pages[0]).Of, null, false, PhotoWidth, PhotoHeight, develop);
                    break;
                case "item": box.Q<DrawnIcon>().Set(e.icon, e.Tint); break;
            }
            return box;
        }

        static void Portrait(VisualElement box, string hero, string race)
        {
            string look = race == "human" ? "" : race;
            box.Clear();
            box.style.backgroundImage = new StyleBackground(PortraitStudio.Homeland(look));
            var photo = MenuUi.Box("wiki__portrait", box);
            PortraitStudio.Ask(hero, 0, look, PortraitStudio.PlateWidth, PortraitStudio.PlateHeight, t => photo.style.backgroundImage = new StyleBackground(t));
        }

        static VisualElement IconBox(string icon, string cls)
        {
            var box = MenuUi.Box("wiki__picture " + cls);
            box.pickingMode = PickingMode.Ignore;
            box.Add(Icon(icon));
            return box;
        }

        static VisualElement Icon(string id)
        {
            var e = id.StartsWith("icon-") ? HudArt.Icon(id) : new DrawnIcon(id);
            e.AddToClassList("wiki__glyph");
            return e;
        }

        static VisualElement Map()
        {
            var photo = MapPreview.Make(MapLayout.Badlands, 1, 360);
            var map = MenuUi.Box("wiki__map");
            map.style.backgroundImage = new StyleBackground(photo);
            map.RegisterCallback<DetachFromPanelEvent>(_ => UnityEngine.Object.Destroy(photo));
            return map;
        }

        // ---------------- Keys ----------------

        void KeyList()
        {
            var head = MenuUi.Box("wiki__keyhead", page);
            var note = MenuUi.Text(KeyNote, "wiki__text", head, "help-key-note");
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
                if (key.Group != group) MenuUi.Text(group = key.Group, "wiki__group", page);
                var row = MenuUi.Box("wiki__key", page);
                if (key.Action == null) MenuUi.Text(key.Shown, "wiki__keycap", row);
                else
                {
                    Button cap = null;
                    cap = MenuUi.Button("help-key-" + key.Id, key.Name, () =>
                    {
                        Say("Press the new key, or Esc to keep the old one.");
                        cap.text = "?";
                        search.Blur(); // the key is for the list, not for the search
                        GameKeys.Change(key, Say);
                    }, false, "wiki__keycap");
                    caps.Add(cap);
                    row.Add(cap);
                }
                MenuUi.Text(key.Words, "wiki__line", row);
            }
        }
    }
}
