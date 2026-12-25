using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>One page of the wiki. Its id says what it is about: "building:saloon", "hero:marshal", or a plain word.</summary>
    [Serializable]
    public sealed class WikiEntry
    {
        /// <summary>A line with a picture; without one it is a small heading.</summary>
        [Serializable] public sealed class Line { public string icon = "", name = "", text = ""; [NonSerialized] public int Wood, Gold; }
        /// <summary>Two pictures of how to place a building: with these friends beside it, and alone.</summary>
        [Serializable] public sealed class Plan { public List<string> friends = new List<string>(); public string good = "", bad = ""; }

        public sealed class Fact { public string Name, Text = ""; public int Wood, Gold; }
        public sealed class Row { public string Title; public List<string> Pages; }

        public string id = "", category = "", group = "", icon = "", name = "", brief = "", text = "", use = "";
        public List<Line> lines = new List<Line>();
        public List<string> links = new List<string>();
        public Plan plan = new Plan();
        /// <summary>The parts of the match screen that this page is about, by name; one that ends with "-" stands for a whole row.</summary>
        public List<string> on = new List<string>();

        [NonSerialized] public Color Tint = HudArt.Cream;
        public readonly List<Fact> Facts = new List<Fact>();
        /// <summary>The buttons at the foot that lead to other pages, a row a title.</summary>
        public readonly List<Row> Rows = new List<Row>();

        /// <summary>"building" of "building:saloon"; empty for a page of words only.</summary>
        public string Kind { get { int at = id.IndexOf(':'); return at < 0 ? "" : id.Substring(0, at); } }
        /// <summary>"saloon" of "building:saloon".</summary>
        public string Of { get { return id.Substring(id.IndexOf(':') + 1); } }

        public void Know(string name, string text) { if (!string.IsNullOrEmpty(text)) Facts.Add(new Fact { Name = name, Text = text }); }
        public void Lead(string title, IEnumerable<string> pages) { var list = pages.Distinct().ToList(); if (list.Count > 0) Rows.Add(new Row { Title = title, Pages = list }); }
        public void Say(string icon, string name, string text = "", int wood = 0, int gold = 0) { lines.Add(new Line { icon = icon, name = name, text = text, Wood = wood, Gold = gold }); }
    }

    /// <summary>
    /// What the wiki says (<see cref="WikiPage"/> shows it). Names, prices, times and what helps what come from the game's
    /// data; a building's two sentences are its own (houseRules.stream.about). Menu/Resources/help.json holds the rest:
    /// the short pages about the game, a sentence a hero, what a soldier is good against, and the everyday words people search for.
    /// </summary>
    public sealed class WikiBook
    {
        [Serializable] public sealed class Category { public string id = "", icon = "", name = "", text = ""; }
        [Serializable] sealed class Soldier { public string id = "", text = "", strong = "", weak = ""; }
        [Serializable] sealed class Word { public string word = "", page = ""; }
        [Serializable] sealed class File { public List<Category> categories; public List<WikiEntry> pages; public List<Soldier> soldiers; public List<Word> words; }

        const string Makes = "Makes food, wood, gold and room", Sends = "Sends soldiers", Defends = "Defends", Helps = "Helps others";
        public const string Keys = "keys";

        readonly GameDefs d;
        readonly StreamRules r;
        readonly File file;
        public readonly List<WikiEntry> Entries = new List<WikiEntry>();
        public List<Category> Categories { get { return file.categories; } }
        /// <summary>The everyday words and the page each leads to (tests).</summary>
        public IEnumerable<KeyValuePair<string, string>> Words { get { return file.words.Select(w => new KeyValuePair<string, string>(w.word, w.page)); } }

        static WikiBook made;

        /// <summary>The book of the match that is on; without one, of the core game as it comes.</summary>
        public static WikiBook For(Sim.Match m)
        {
            if (m != null && Stream.On(m.State)) return made != null && made.d == m.Defs ? made : made = new WikiBook(m.Defs);
            return made ?? (made = new WikiBook(new MatchSession(MapLayout.Badlands, 1, 5, 0, DefsLoader.Load(), houseRules: Stream.Id).Match.Defs));
        }

        WikiBook(GameDefs defs)
        {
            d = defs;
            r = d.houseRules.stream;
            file = JsonUtility.FromJson<File>(Resources.Load<TextAsset>("help").text);
            foreach (var a in r.about) Entries.Add(Building(a.id, a));
            foreach (var k in r.kinds) Entries.Add(OfSoldier(k));
            for (int i = 0; i < d.heroes.Count; i++) Entries.Add(Hero(i));
            foreach (var it in d.shop.items) Entries.Add(Item(it));
            foreach (var b in r.board.builds) Entries.Add(Style(b));
            Entries.Add(Bonuses());
            foreach (var p in d.races.races) Entries.Add(People(p.id, p.name));
            foreach (var page in file.pages) Add(page);
            foreach (var e in Entries) { e.lines.ForEach(l => { l.name = Fill(l.name); l.text = Fill(l.text); }); e.name = Fill(e.name); e.brief = Fill(e.brief); e.text = Fill(e.text); e.use = Fill(e.use); }
            foreach (var c in Categories) c.text = Fill(c.text);
        }

        public WikiEntry Find(string id) { return Entries.Find(e => e.id == id); }
        /// <summary>The page about a part of the match screen, by its name, or null (<see cref="AskButton"/>).</summary>
        public string PageOn(string part)
        {
            if (string.IsNullOrEmpty(part)) return null;
            return Entries.Find(e => e.on.Exists(n => n == part || (n.EndsWith("-") && part.StartsWith(n))))?.id;
        }

        public Category FindCategory(string id) { return Categories.Find(c => c.id == id); }
        public string NameOf(string id) { return Find(id)?.name ?? FindCategory(id)?.name; }

        /// <summary>The pages of a category, a group after the other. What defends stands with the towers too.</summary>
        public IEnumerable<IGrouping<string, WikiEntry>> In(string category)
        {
            return Entries.Where(e => e.category == category || (category == "defence" && e.group == Defends)).GroupBy(e => e.group);
        }

        // A page of the file: one of its own, or more words for a page made from the data.
        void Add(WikiEntry page)
        {
            var e = Find(page.id);
            if (e == null)
            {
                Entries.Insert(page.id == "building:townhall" ? 0 : Entries.Count, e = page); // the hall comes first
                if (page.id == "herostats") foreach (var w in CoreStats.All) if (!string.IsNullOrEmpty(w.Help)) e.Say(w.Icon, w.Name, w.Help);
                if (page.id == "weather") foreach (var w in d.weather.weather) if (w.id != "clear") e.Say("icon-i-sun", w.name, w.blurb);
                if (page.Kind == "building") Facts(e);
                if (page.id == "helps") Pairs(e);
                if (page.id == "townboard")
                    foreach (var same in r.lines.Where(l => l.gains.Count > 0).GroupBy(l => string.Join("|", l.gains)))
                    {
                        var gains = same.First().gains;
                        e.Say(same.First().buildings[0], same.Count() > 3 ? "Every soldier building" : string.Join(", ", same.Select(l => l.name)), gains[0] == gains[1] ? "Each level: " + gains[0] + "." : "Level 2: " + gains[0] + ". Level 3: " + gains[1] + ".");
                    }
            }
            else { if (page.text.Length > 0) e.text = page.text; if (page.plan.good.Length > 0) e.plan = page.plan; }
            e.Lead("See also", page.links);
        }

        // ---------------- Buildings ----------------

        static string PageOf(string building) { return "building:" + building; }

        WikiEntry Building(string id, BuildingAbout a)
        {
            var b = d.buildings[DefIndex.Building(d, id)];
            bool soldiers = !string.IsNullOrEmpty(b.unlocksUnit) || id == r.places.station;
            var e = new WikiEntry
            {
                id = PageOf(id), category = "buildings", icon = BuildingIcons.Key(d, d.buildings.IndexOf(b)), name = b.name, text = a.does, use = a.use, brief = Regex.Match(a.does, @"^[^.:]+").Value,
                group = a.tab == "helps" ? Helps : a.tab == "defends" ? Defends : soldiers ? Sends : Makes,
            };
            Facts(e);
            if (!string.IsNullOrEmpty(b.unlocksUnit)) e.Lead("Sends", new[] { "soldier:" + b.unlocksUnit });
            e.Lead("Play styles with it", r.board.builds.FindAll(s => Options(s).Any(o => o.buildings != null && o.buildings.Contains(id))).Select(s => "style:" + s.id));
            var pairs = r.neighbours.FindAll(p => p.a.Contains(id) || p.b.Contains(id));
            if (pairs.Count > 0) e.Say("", "Good neighbours");
            foreach (var p in pairs) Pair(e, p);
            e.Lead("Goes with", pairs.SelectMany(p => p.a.Contains(id) ? p.b : p.a).Where(x => x != id && r.about.Exists(o => o.id == x)).Select(PageOf));
            return e;
        }

        // Price, time and when it opens. The Town Wall is no building of its own in the data.
        void Facts(WikiEntry e)
        {
            string id = e.Of;
            var wall = d.fort.wallLevels;
            if (id == "wall")
            {
                e.Facts.Add(new WikiEntry.Fact { Name = "Costs", Wood = wall[0].costWood, Gold = wall[0].costGold });
                e.Know("Opens", Hall(r.opens.wallTier));
                for (int i = 1; i < wall.Count; i++) e.Say("wall", "Level " + (i + 1), Hall(wall[i].hallTier), wall[i].costWood, wall[i].costGold);
                return;
            }
            int def = DefIndex.Building(d, id);
            var b = d.buildings[def];
            if (b.costWood + b.costGold > 0) e.Facts.Add(new WikiEntry.Fact { Name = "Costs", Wood = b.costWood, Gold = b.costGold });
            if (b.costWood + b.costGold > 0) e.Know("Takes", CardInfo.Time(b.buildTicks));
            if (b.workers > 0) e.Know("Workers", b.workers.ToString());
            if (b.housing > 0) e.Know("Room for", b.housing + " people");
            if (id == "townhall")
            {
                for (int i = 1; i < d.tech.hallTiers.Count; i++) e.Say("tier", "Level " + (i + 1) + ": " + d.tech.hallTiers[i].name, "", d.tech.hallTiers[i].costWood, d.tech.hallTiers[i].costGold);
                return;
            }
            if (b.laneTier > 0) { e.Know("Opens", "It stands from the start"); return; }
            if (!string.IsNullOrEmpty(b.upgradeOf)) e.Know("How", "Build a " + d.buildings.Find(x => x.id == b.upgradeOf).name + ", click it and choose this one");
            e.Know("Opens", Opens(def));
            if (id == r.groves.building) e.Know("Only for", RaceName(r.groves.race));
            if (r.deep.gallery.without.Contains(id)) e.Know("Not for", RaceName(r.deep.gallery.race));
            var line = r.lines.Find(l => l.buildings.Contains(id) && l.gains.Count > 0);
            if (line != null) e.Know("Better", "On the Town board: " + line.name);
        }

        string Opens(int def)
        {
            string id = d.buildings[def].id;
            var moment = BuildBoard.MomentOf(d, def);
            var holders = r.buildings.Contains(id) ? new List<BoardBuild>() : r.board.builds.FindAll(s => Options(s).Any(o => o.buildings != null && o.buildings.Contains(id)));
            string with = holders.Count > 0 ? ", with a play style" : "";
            // Some play styles have it as soon as the gates open.
            var early = r.board.builds.FindAll(s => s.early != null && s.early.Contains(id));
            if (moment > Moment.Gates && early.Count > 0)
            {
                string names = string.Join(", ", early.Take(early.Count - 1).Select(s => s.name)) + (early.Count > 1 ? " or " : "") + early[early.Count - 1].name;
                string sooner = "Minute " + Minute(r.pace.openingTicks) + " with the play style " + names + ".";
                if (holders.Count > 0 && holders.TrueForAll(early.Contains)) return sooner;
                return sooner + " Otherwise Town Hall level " + (moment == Moment.Town ? r.board.townTier : r.board.boomtownTier) + with + ".";
            }
            switch (moment)
            {
                case Moment.Start: return "From the start";
                case Moment.Basics: return "When your first " + r.opens.start.Count + " buildings stand";
                case Moment.Gates: return "When the gates open, minute " + Minute(r.pace.openingTicks) + with;
                case Moment.Town: return Hall(r.board.townTier) + with;
                default: return Hall(r.board.boomtownTier) + with;
            }
        }

        static string Hall(int level) { return level > 1 ? "With Town Hall level " + level : "From the start"; }

        string RaceName(string id) { return d.races.races.Find(x => x.id == id).name; }

        void Pair(WikiEntry e, NeighbourPair p)
        {
            // On a building's own page: only the other one is named.
            var other = p.b.Contains(e.Of) ? p.a : p.b;
            string icon = other.Count > 3 || other[0] == "@soldiers" ? "icon-c-mil" : other[0];
            e.Say(icon, e.Kind == "building" ? Names(other) : Names(p.a) + " and " + Names(p.b), StreamNeighbours.Says(p) + (string.IsNullOrEmpty(p.race) ? "" : " Only for the " + RaceName(p.race) + "."));
        }

        // The services first: they are the ones that are useless alone.
        void Pairs(WikiEntry e)
        {
            foreach (var p in r.neighbours.OrderBy(p => p.b.Exists(id => r.about.Exists(a => a.id == id && a.tab == "helps")) ? 0 : 1)) Pair(e, p);
        }

        string Names(List<string> ids)
        {
            if (ids.Count > 3 || ids[0] == "@soldiers") return "Soldier buildings";
            return string.Join(" or ", ids.Select(id => d.buildings[DefIndex.Building(d, id)].name));
        }

        // ---------------- Soldiers, heroes, items ----------------

        WikiEntry OfSoldier(StreamKind k)
        {
            var u = d.units[DefIndex.Unit(d, k.unit)];
            var against = file.soldiers.Find(x => x.id == k.unit) ?? new Soldier();
            var from = r.about.Find(a => d.buildings[DefIndex.Building(d, a.id)].unlocksUnit == k.unit);
            string text = against.text != "" ? against.text : k.text;
            var e = new WikiEntry { id = "soldier:" + k.unit, category = "soldiers", icon = "icon-c-mil", name = u.name, text = text, brief = Regex.Match(text, @"(?:^[^.:]+: )?([^.:]+)").Groups[1].Value };
            e.brief = char.ToUpperInvariant(e.brief[0]) + e.brief.Substring(1);
            e.Know("Strong", against.strong);
            e.Know("Weak", against.weak);
            e.Know("Reaches", u.range < 2 * Geo.Tile ? "Only what stands beside it" : (u.range / (float)Geo.Tile).ToString("0.#") + " tiles");
            if (from != null) e.Lead("Comes from", new[] { PageOf(from.id) });
            e.Lead("Play styles with it", r.board.builds.FindAll(s => Options(s).Any(o => o.escort == k.unit || o.stampedeUnit == k.unit || o.roarUnit == k.unit || o.faster == k.unit)).Select(s => "style:" + s.id));
            return e;
        }

        WikiEntry Hero(int i)
        {
            var h = d.heroes[i];
            var e = new WikiEntry { id = "hero:" + h.id, category = "heroes", name = h.name, brief = HudArt.RoleWords(d, i) };
            e.Know("What for", HudArt.RoleWords(d, i));
            e.Know("Orders", "None: fights on its own");
            e.Say(HudArt.Ability(d, i), h.ability.name, Upper(HeroPanel.AbilityText(h.ability, false)));
            var area = StreamHeroes.AreaOf(d, i);
            if (area != null) e.Say(HudArt.Ability(d, i), area.name, Upper(area.blurb));
            if (StreamHeroes.LaysTraps(d, i)) e.Say(HudArt.Ability(d, i), r.heroTrap.name, Upper(r.heroTrap.blurb));
            e.Lead("Big items for this hero", Wishes(h).Where(it => it.tier == 3).Take(5).Select(it => "item:" + it.id));
            return e;
        }

        IEnumerable<ShopItemDef> Wishes(HeroDef h) { return r.itemWishes.Find(w => w.role == h.role).items.Select(id => d.shop.items.Find(it => it.id == id)); }

        WikiEntry Item(ShopItemDef it)
        {
            int k = d.shop.items.IndexOf(it), hall = StreamItems.HallTier(d, it);
            var e = new WikiEntry
            {
                id = "item:" + it.id, category = "items", group = it.tier == 1 ? "Small" : it.tier == 2 ? "Middle" : "Big", icon = CoreShop.Glyph(it), Tint = CoreShop.Tint(it), name = it.name, brief = it.job,
                text = string.Join(". ", ShopPanel.EffectLines(it).Select(l => l.TrimEnd('.'))) + ".",
            };
            e.Facts.Add(new WikiEntry.Fact { Name = "Costs", Gold = StreamItems.Total(d, k) });
            if (hall > 1) e.Know("Opens", Hall(hall));
            e.Lead("Made from", it.parts.Select(p => "item:" + p));
            e.Lead("Becomes", d.shop.items.Where(x => x.parts.Contains(it.id)).Select(x => "item:" + x.id));
            var takers = d.heroes.FindAll(h => Wishes(h).Any(w => Within(w, it.id)));
            if (takers.Count == d.heroes.Count) e.Know("Who takes it", "Every hero");
            else e.Lead("Who takes it", takers.Select(h => "hero:" + h.id));
            return e;
        }

        bool Within(ShopItemDef whole, string part) { return whole.id == part || whole.parts.Exists(p => Within(d.shop.items.Find(x => x.id == p), part)); }

        // ---------------- Play styles and peoples ----------------

        static IEnumerable<BoardOption> Options(BoardBuild b) { return new BoardOption[] { b }.Concat(b.town).Concat(b.boomtown); }

        static string RaceOf(BoardBuild b) { return string.IsNullOrEmpty(b.race) ? "human" : b.race; }

        WikiEntry Style(BoardBuild b)
        {
            var e = new WikiEntry { id = "style:" + b.id, category = "styles", group = RaceName(RaceOf(b)), icon = "gunworks", name = b.name, text = b.text, brief = b.forWhom };
            e.Know("How hard", b.forWhom);
            e.Know("Strong", Upper(b.strong));
            e.Know("Weak", Upper(b.weak));
            if (b.firstBuild != null) e.Know("Build first", string.Join(", then ", b.firstBuild));
            Choices(e, r.board.townTier, b.town);
            Choices(e, r.board.boomtownTier, b.boomtown);
            e.Lead("Opens", Options(b).Where(o => o.buildings != null).SelectMany(o => o.buildings).Select(PageOf));
            e.Lead("People", new[] { "people:" + RaceOf(b) });
            return e;
        }

        static void Choices(WikiEntry e, int hall, List<BoardOption> options)
        {
            e.Say("", "Later, at Town Hall level " + hall + ", you pick one of these");
            foreach (var o in options) e.Say("check", o.name, o.text);
        }

        WikiEntry Bonuses()
        {
            var e = new WikiEntry { id = "bonuses", category = "styles", group = "For every play style", icon = "boon", name = "Small bonuses", brief = "You get two in a match", text = "Every {pointevery} buildings you put up count as one point (Houses do not count). For {perkcost} points you pick one of two small bonuses. You can have {perkmost} in a match." };
            foreach (var o in r.board.perks) e.Say("boon", o.name, o.text);
            return e;
        }

        WikiEntry People(string race, string name)
        {
            var e = new WikiEntry { id = "people:" + race, category = "peoples", name = name, text = FrontendText.Load().Plays(race) };
            e.brief = Regex.Match(e.text, @"^[^.:]+").Value;
            if (race == r.ruckus.race) e.Say("boon", r.ruckus.name, r.ruckus.cardText);
            if (race == r.groves.race) e.Say("grove", r.groves.name, r.groves.cardText);
            if (race == r.deep.gallery.race) e.Say("boon", r.deep.gallery.name, r.deep.gallery.cardText);
            if (race == r.deep.grid.race) e.Say("pair", r.deep.grid.name, r.deep.grid.cardText);
            if (race == r.deep.covens.race)
            {
                e.Say("boon", r.deep.covens.name, r.deep.covens.cardText);
                foreach (var b in r.deep.covens.bargains) e.Say("check", b.name, "Now: " + b.now + " Later: " + b.later);
            }
            foreach (var p in r.neighbours) if (p.race == race) Pair(e, p);
            e.Lead("Play styles", r.board.builds.FindAll(b => RaceOf(b) == race).Select(b => "style:" + b.id));
            if (race == r.groves.race) e.Lead("Own building", new[] { PageOf(r.groves.building) });
            return e;
        }

        static string Upper(string s) { return string.IsNullOrEmpty(s) ? "" : char.ToUpperInvariant(s[0]) + s.Substring(1); }

        // ---------------- Search ----------------

        /// <summary>
        /// The pages for what was typed, best first: the page an everyday word stands for, then names that begin with it,
        /// names that hold it, then sentences. Of several words the short ones count for nothing, and a page that has more of them comes first.
        /// </summary>
        public List<string> Search(string typed)
        {
            var words = Regex.Matches(typed.ToLowerInvariant(), @"[a-z0-9']+").Select(m => m.Value).ToList();
            if (words.Count > 1) words.RemoveAll(w => w.Length < 3 || Array.IndexOf(Small, w) >= 0);
            if (words.Count == 0) return new List<string>();
            var ids = Entries.Select(e => e.id).Concat(Categories.Select(c => c.id));
            return ids.Select(id => (id, score: words.Sum(w => Score(id, w)))).Where(x => x.score > 0).OrderByDescending(x => x.score).Select(x => x.id).Take(8).ToList();
        }

        static readonly string[] Small = { "the", "and", "for", "how", "does", "did", "what", "why", "who", "can", "you", "your", "get", "more", "good", "are", "with" };

        int Score(string id, string word)
        {
            int best = 0;
            foreach (var w in file.words)
                if (w.page == id) best = Math.Max(best, w.word == word || word == w.word + "s" ? 100 : w.word.StartsWith(word, StringComparison.Ordinal) ? 50 : 0);
            string name = NameOf(id).ToLowerInvariant();
            if (name.StartsWith(word, StringComparison.Ordinal) || (word.EndsWith("s") && name == word.Substring(0, word.Length - 1))) return Math.Max(best, 90);
            if (name.Contains(" " + word)) return Math.Max(best, 70);
            var e = Find(id);
            if (e == null || best > 0) return best;
            return word.Length > 2 && Holds(e.text + " " + e.use + " " + string.Join(" ", e.lines.Select(l => l.name + " " + l.text)), word) ? 20 : 0;
        }

        static bool Holds(string text, string word) { return Regex.IsMatch(text, @"\b" + Regex.Escape(word), RegexOptions.IgnoreCase); }

        // ---------------- Words ----------------

        /// <summary>The text with its keys, names and numbers filled in.</summary>
        string Fill(string text) { return Regex.Replace(GameKeys.Fill(text), @"\{(\w+):?(\w*)\}", m => Value(m.Groups[1].Value, m.Groups[2].Value) ?? m.Value); }

        string Value(string what, string id)
        {
            switch (what)
            {
                case "objective": return FrontendText.Load().Map(MapLayout.Badlands, null).objective;
                case "building": return d.buildings.Find(b => b.id == id)?.name;
                case "does": return BuildBoard.About(d, id)?.does;
                case "housing": return d.buildings.Find(b => b.id == id)?.housing.ToString();
                case "eat": return d.rules.foodPerPersonPerMinute.ToString();
                case "start": return r.opens.start.Count.ToString();
                case "setup": return r.board.setupBuildings.ToString();
                case "town": return r.board.townTier.ToString();
                case "boomtown": return r.board.boomtownTier.ToString();
                case "pointevery": return r.board.pointEvery.ToString();
                case "perkcost": return r.board.perkCost.ToString();
                case "perkmost": return r.board.perkMost.ToString();
                case "perbuilding": return r.perBuilding.ToString();
                case "captain": return r.captainPercent.ToString();
                case "bounty": return d.rules.towerBountyGold.ToString();
                case "gates": return Minute(r.pace.openingTicks);
                case "noon": return Minute(r.noonTicks);
                case "noonstep": return (d.lane.highNoonStepTicks / 10).ToString();
                case "noondamage": return d.lane.highNoonCreepDamageStepPercent.ToString();
                case "allsoldiers": return CardInfo.Time(r.allTicks);
                case "refund": return d.demolish.demolishRefundPercent.ToString();
                case "copy": return r.copyPercent.ToString();
                case "most": return r.kindCap.ToString();
                case "sundown": return Minute(d.lane.sundownTicks);
                default: return null;
            }
        }

        static string Minute(int ticks) { return (ticks / 600).ToString(); }
    }
}
