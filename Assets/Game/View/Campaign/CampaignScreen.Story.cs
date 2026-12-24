using System.Collections.Generic;
using AgeOfVillages.Sim.Campaign;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    // "The Race for Kade" on the campaign screen: the story's popups, the Banner card (each rival's standing, its
    // demand and the oath), the Dread meter, the relics, and the words for all of it.
    public sealed partial class CampaignScreen
    {
        readonly Queue<int> storyQueue = new Queue<int>();
        int storySeen;

        static readonly string[] BeatKeys = { "race", "elves", "hags", "glacians", "pact", "truth", "banner" };

        static string BeatKey(int beat) { return beat >= 0 && beat < BeatKeys.Length ? BeatKeys[beat] : ""; }

        static string EndingKey(Ending e)
        {
            switch (e)
            {
                case Ending.OpenHand: return "openHand";
                case Ending.IronRoad: return "ironRoad";
                case Ending.LongTable: return "longTable";
                case Ending.Dread: return "dread";
                case Ending.LastMarch: return "lastMarch";
                default: return "fallen";
            }
        }

        // "ACT III - ONE BANNER", as the story text has it, in the menus' normal letters: "Act III, One banner".
        static string ActLine(string act)
        {
            int dash = string.IsNullOrEmpty(act) ? -1 : act.IndexOf(" - ", System.StringComparison.Ordinal);
            if (dash < 0 || !act.StartsWith("ACT ", System.StringComparison.Ordinal)) return act;
            return "Act " + act.Substring(4, dash - 4).Trim() + ", " + Wood.Plain(act.Substring(dash + 3).Trim());
        }

        string ActName()
        {
            int act = game.Act;
            return act == 1 ? "Act I: The Race" : act == 2 ? "Act II: What Sleeps" : "Act III: One Banner";
        }

        // ---------------- The ledger's story rows ----------------

        void StoryLedger(VisualElement ledger)
        {
            if (!game.Story) return;
            int p = game.Player;
            Stat("relics", "Relics", game.Treasures(p) + " of " + defs.Treasures.Count, "campaign-relics-count");
            Row(ledger, "The Banner", BannerWords(), "campaign-banner-state", "banner");
            if (!game.ElderEntered) return;
            var row = MenuUi.Box("campaign-row campaign-dread-row", ledger, "campaign-dread-row");
            row.Add(new CampaignIcon("dread"));
            MenuUi.Text("Dread", "campaign-row__label", row);
            var meter = new CampaignMeter { name = "campaign-dread-meter", Value = game.Rules.DreadCap > 0 ? game.Dread / (float)game.Rules.DreadCap : 0f };
            row.Add(meter);
            MenuUi.Text(game.Dread + " of " + game.Rules.DreadCap, "campaign-row__value", row, "campaign-dread");
        }

        string BannerWords()
        {
            if (!game.ElderEntered) return "not yet called";
            if (game.BannerFlying) return "flying";
            int rivals = game.RivalCount;
            return (rivals - game.UnityCount(UnityState.Apart)) + " of " + rivals + " nations";
        }

        // ---------------- Relics ----------------

        string RelicName(int territory)
        {
            var tr = defs.TreasureAt(territory);
            return tr == null ? "" : text.Treasure(tr.Id).Name;
        }

        static string Boon(TreasureDef tr)
        {
            var parts = new List<string>();
            if (tr.StartGold > 0) parts.Add("+" + tr.StartGold + " gold at the start of every battle");
            if (tr.WavePercent > 0) parts.Add("first soldiers " + tr.WavePercent + "% stronger");
            if (!string.IsNullOrEmpty(tr.FreeBuilding)) parts.Add("a " + tr.FreeBuilding + " standing ready");
            string s = string.Join(", ", parts);
            return s.Length > 0 ? char.ToUpperInvariant(s[0]) + s.Substring(1) : s;
        }

        static string Boon(BonusDef b)
        {
            var parts = new List<string>();
            if (b.StartGold > 0) parts.Add("+" + b.StartGold + " gold");
            if (b.WavePercent > 0) parts.Add("first soldiers +" + b.WavePercent + "%");
            foreach (var id in b.FreeBuildings) parts.Add("a " + id);
            return parts.Count == 0 ? "nothing" : string.Join(", ", parts);
        }

        // The relics the player carries, for the Supplies card: each a standing boon in every battle.
        void RelicsList(VisualElement card)
        {
            if (!game.Story) return;
            int p = game.Player;
            MenuUi.Text("Relics: " + game.Treasures(p) + " of " + defs.Treasures.Count + " carried, in every battle", "fe-label", card, "campaign-relics-title");
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "campaign-relics" };
            scroll.AddToClassList("campaign-journal");
            scroll.AddToClassList("campaign-relics");
            card.Add(scroll);
            int shown = 0;
            foreach (var tr in defs.Treasures)
            {
                if (game.TreasureHolder(tr.Index) != p) continue;
                var row = MenuUi.Box("campaign-leader campaign-relic", scroll.contentContainer, "campaign-relic-" + tr.Id);
                MenuUi.Text(text.Treasure(tr.Id).Name + ", " + T(tr.Index), "campaign-leader__name", row);
                MenuUi.Text(Boon(tr) + ".", "fe-sub", row);
                shown++;
            }
            if (shown == 0)
                MenuUi.Text("None yet. Every unknown region hides one, and the first flag to hold the region carries it off.", "fe-body fe-body--small", scroll.contentContainer, "campaign-relics-empty");
        }

        // ---------------- Story popups ----------------

        void StoryCard(VisualElement card)
        {
            int beat = storyQueue.Peek();
            var words = text.StoryBeat(BeatKey(beat));
            Head(card, Wood.Plain(words.Title), ActLine(words.Act));
            if (!string.IsNullOrEmpty(words.Text)) MenuUi.Text(words.Text, "fe-body campaign-discovery__text", card, "campaign-story-text");
            if (!string.IsNullOrEmpty(words.UnlocksRace)) MenuUi.Text(UnlockLine(words.UnlocksRace, words.UnlocksRaceName), "fe-faction__bonus", card, "campaign-story-unlock");
            if (beat == (int)StoryBeat.Pact)
                MenuUi.Text("The Banner card shows what each nation asks for its oath, and the Dread.", "fe-sub", card, "campaign-story-hint");
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("campaign-story-ok", "Ride on", ReadStory, true));
        }

        readonly HashSet<string> newlyUnlocked = new HashSet<string>();
        bool winterNew;

        // Everything the campaign has earned so far is unlocked after every action, before any card is drawn: a card
        // that is never read (Esc, a closed game) takes nothing away, and a campaign loaded later catches up.
        void GrantUnlocks()
        {
            foreach (int beat in game.Beats) Grant(text.StoryBeat(BeatKey(beat)).UnlocksRace);
            foreach (int t in game.Discoveries) if (game.DiscoveredBy(t) == game.Player) Grant(text.Discovery(defs.Territories[t].Id).UnlocksRace);
            if (game.Story && game.PlayerWon && CampaignUnlocks.UnlockLongWinter()) winterNew = true;
        }

        void Grant(string raceId)
        {
            if (!string.IsNullOrEmpty(raceId) && RaceUnlocks.Unlock(raceId)) newlyUnlocked.Add(raceId);
        }

        // Says what GrantUnlocks has opened. A people whose rules are not in this build yet is
        // unlocked all the same (the flag is kept), and the line says it is still to come.
        string UnlockLine(string raceId, string name)
        {
            Grant(raceId);
            bool first = newlyUnlocked.Contains(raceId);
            AgeOfVillages.Sim.RaceDef race = null;
            try { race = RaceUnlocks.Find(DefsLoader.Load(), raceId); } catch (System.Exception) { }
            if (string.IsNullOrEmpty(name)) name = race != null ? race.name : raceId;
            if (race == null) return name + " unlocked. They join the skirmish list in a coming update.";
            return name + (first ? " unlocked: you can now play them in a skirmish." : " are already yours to play in a skirmish.");
        }

        /// <summary>Tests and shots: shows this story beat as if it had just been reached.</summary>
        public void ShowStory(StoryBeat beat)
        {
            storyQueue.Enqueue((int)beat);
            OpenCard(Card.Story);
        }

        /// <summary>Puts the shown story beat away and opens whatever waits next.</summary>
        public void ReadStory()
        {
            if (storyQueue.Count > 0) newlyUnlocked.Remove(text.StoryBeat(BeatKey(storyQueue.Dequeue())).UnlocksRace ?? "");
            CardShown = Card.None;
            NextCard();
        }

        // ---------------- The Banner ----------------

        void BannerCard(VisualElement card)
        {
            int p = game.Player, rivals = game.RivalCount, under = rivals - game.UnityCount(UnityState.Apart);
            string sub = !game.ElderEntered ? "The nations race alone. No one marches under one banner until there is something to fear."
                : game.BannerFlying ? "The Banner flies. The Black Spire can be attacked: that is the final battle."
                : "Every rival sworn or taken, and the Banner flies.  " + under + " of " + rivals + " so far.";
            Head(card, "One Banner", sub);
            if (leadersNote.Length > 0) MenuUi.Text(leadersNote, "fe-note campaign-leaders__note", card, "campaign-banner-note");
            if (game.ElderEntered)
            {
                var row = MenuUi.Box("campaign-row campaign-dread-row campaign-dread-row--card", card, "campaign-banner-dread");
                row.Add(new CampaignIcon("dread"));
            MenuUi.Text("Dread", "campaign-row__label", row);
                row.Add(new CampaignMeter { Value = game.Rules.DreadCap > 0 ? game.Dread / (float)game.Rules.DreadCap : 0f });
                int taken = game.UnityCount(UnityState.Taken);
                MenuUi.Text(game.Dread + " of " + game.Rules.DreadCap + "   +" + (game.Rules.DreadPerTurn + game.Rules.DreadPerTaken * taken) + " a turn", "campaign-row__value", row, "campaign-banner-dread-value");
                MenuUi.Text(game.BannerFlying ? "Under the Banner a full Dread no longer ends the campaign, but the Pact fights harder the higher it stands."
                    : game.LastMarch ? "The Dread is full, and the road to the Spire lies open. March with whoever came, or keep gathering the rest."
                    : !game.Strict ? "At " + game.Rules.DreadCap + " the road to the Spire opens for a last march, with whichever nations have joined you by then. The Pact is at its strongest there."
                    : "At " + game.Rules.DreadCap + " with the nations still apart, the campaign is lost. Each nation held by force adds " + game.Rules.DreadPerTaken + " a turn.",
                    "fe-sub", card, "campaign-banner-dread-note");
            }
            var scroll = new ScrollView(ScrollViewMode.Vertical) { name = "campaign-banner-list" };
            scroll.AddToClassList("campaign-journal");
            card.Add(scroll);
            for (int f = 0; f < defs.Factions.Count; f++) if (game.IsRival(f)) UnityRow(scroll.contentContainer, f);
            var foot = MenuUi.Box("menu-row menu-row--end", card);
            foot.Add(FrontendUi.Button("campaign-card-close", "Close", CloseByButton, true, null, true));
        }

        void UnityRow(VisualElement list, int f)
        {
            int p = game.Player, who = f;
            var def = defs.Factions[f];
            var info = text.Faction(def.Id);
            var unity = game.UnityOf(f);
            var row = MenuUi.Box("campaign-leader campaign-unity campaign-unity--" + unity.ToString().ToLowerInvariant(), list, "campaign-unity-" + def.Id);
            var top = MenuUi.Box("campaign-leader__top", row);
            MenuUi.Box("campaign-leader__swatch", top).style.backgroundColor = FactionArt.Of(def.Id).Primary;
            MenuUi.Text(info.Name, "campaign-leader__name", top);
            MenuUi.Box("menu-grow", top).pickingMode = PickingMode.Ignore;
            MenuUi.Text(unity == UnityState.Sworn ? "Sworn" : unity == UnityState.Taken ? "Taken" : "Apart", "campaign-unity__state", top, "campaign-unity-state-" + def.Id);

            if (unity == UnityState.Taken)
            {
                int homes = 0;
                foreach (int h in game.Homes(f)) if (game.Owner(h) == p) homes++;
                MenuUi.Text("Held by force: your garrison sits in " + T(game.Capital(f)) + ". Unrest there costs " + homes * game.Rules.UnrestFood + " food a turn.", "fe-sub", row);
                MenuUi.Text("Brings to battles with the Pact: " + Boon(def.Taken) + ".", "fe-body fe-body--small", row, "campaign-unity-brings-" + def.Id);
                return;
            }
            if (!game.Alive(f))
            {
                MenuUi.Text("Driven off the map by another flag. Only holding " + T(game.Capital(f)) + " brings its people under the Banner now.", "fe-sub", row);
                return;
            }
            if (unity == UnityState.Sworn)
            {
                MenuUi.Text("Sworn to your Banner while the pact holds. They keep their lands and will not turn on you.", "fe-sub", row);
                MenuUi.Text("Brings to battles with the Pact: " + Boon(def.Sworn) + ".", "fe-body fe-body--small", row, "campaign-unity-brings-" + def.Id);
                return;
            }
            var blocks = game.SwearBlocks(f);
            string flavour = text.Demand(def.Id);
            if (flavour.Length > 0) MenuUi.Text(flavour, "fe-sub", row);
            MenuUi.Text("For their oath: " + string.Join(", ", DemandParts(f)) + ".", "fe-body fe-body--small", row, "campaign-unity-asks-" + def.Id);
            MenuUi.Text("Sworn they bring " + Boon(def.Sworn) + " to battles with the Pact; taken, " + Boon(def.Taken) + ".", "fe-body fe-body--small", row, "campaign-unity-brings-" + def.Id);
            if (blocks.Count > 0)
            {
                var why = new List<string>();
                foreach (var b in blocks) { string w = BlockWords(b, f); if (w.Length > 0) why.Add(w); }
                MenuUi.Text("In the way: " + string.Join("; ", why) + ".", "campaign-reason", row, "campaign-unity-reason-" + def.Id);
            }
            var buttons = MenuUi.Box("menu-row campaign-leader__buttons", row);
            Add(buttons, "campaign-swear-" + who, "Swear the oath", () => Swear(who), blocks.Count == 0);
        }

        // What a rival asks, in the order the rules check it; the numbers come from the data.
        List<string> DemandParts(int f)
        {
            var d = defs.Factions[f].Demand;
            var parts = new List<string> { "a pact, and standing of " + game.Rules.SwornRelation + " or better (now " + game.Relation(game.Player, f) + ")" };
            if (d.NoBrokenFaith) parts.Add("no pact with them ever broken");
            if (d.PeaceTurns > 0) parts.Add("no march on their land for " + d.PeaceTurns + " turns");
            if (d.Unfortified.Length > 0) parts.Add("no fort on any " + d.Unfortified + " you hold");
            if (d.Gold > 0) parts.Add(d.Gold + " gold");
            if (d.Food > 0) parts.Add(d.Food + " food");
            if (d.Treasures > 0)
            {
                int give = game.TreasureToGive();
                parts.Add((d.Treasures == 1 ? "a relic" : d.Treasures + " relics") + " handed over" + (give >= 0 ? " (" + RelicName(give) + ")" : ""));
            }
            if (d.Regions > 0)
            {
                int cede = game.CedeRegion(f);
                parts.Add((d.Regions == 1 ? "a region" : d.Regions + " regions") + " handed over" + (cede >= 0 ? " (" + T(cede) + ")" : ""));
            }
            return parts;
        }

        string BlockWords(SwearBlock b, int f)
        {
            var d = defs.Factions[f].Demand;
            switch (b)
            {
                case SwearBlock.NotYourTurn: return "a battle is waiting";
                case SwearBlock.TooEarly: return "the Elder Pact has not shown itself";
                case SwearBlock.NoPact: return "you have no pact with them (see Leaders)";
                case SwearBlock.Relation: return "they do not trust you enough yet";
                case SwearBlock.BrokenFaith: return "you broke faith with them once, and it is on record for good";
                case SwearBlock.PeaceTurns: return game.PeaceTurnsLeft(f) + " more turns of quiet on their border";
                case SwearBlock.Fortified: return game.FortsOn(d.Unfortified) + " of your forts to pull down";
                case SwearBlock.Gold: return "you have " + game.Gold(game.Player) + " gold";
                case SwearBlock.Food: return "you have " + game.Food(game.Player) + " food";
                case SwearBlock.Treasure: return "you carry no relic to give";
                case SwearBlock.Region: return "you have no region to spare";
                default: return "";
            }
        }

        /// <summary>Takes a rival's oath to the Banner (the Banner card's button).</summary>
        public ActionResult Swear(int faction)
        {
            var r = game.Swear(faction);
            leadersNote = F(faction) + ": " + (r == ActionResult.Ok ? "sworn to your Banner." : Words(r));
            AfterAction();
            return r;
        }

        /// <summary>Pulls down the fort on a region of the player's.</summary>
        public ActionResult Unfortify(int territory)
        {
            var r = game.Unfortify(territory);
            if (r != ActionResult.Ok) AddNews("Not done: " + Words(r));
            AfterAction();
            return r;
        }

        // ---------------- Words for the story's events ----------------

        string StoryLine(CampaignEvent e)
        {
            int p = game.Player;
            switch (e.Kind)
            {
                case EventKind.Treasure:
                    return e.Faction == p ? "You carried off a relic from " + T(e.Territory) + ": " + RelicName(e.Territory) + "."
                        : F(e.Faction) + " got to " + T(e.Territory) + " first and carried off " + RelicName(e.Territory) + ".";
                case EventKind.Story:
                {
                    var words = text.StoryBeat(BeatKey(e.Amount));
                    return (words.Act.Length > 0 ? ActLine(words.Act) + ". " : "") + Wood.Plain(words.Title) + ". The Journal has it.";
                }
                case EventKind.ElderRose:
                    return F(e.Faction) + " rose over " + T(e.Territory) + (e.Other >= 0 ? ", driving out " + F(e.Other) : "") + ".";
                case EventKind.Unity:
                    return e.Amount == (int)UnityState.Sworn ? F(e.Faction) + " swore to your Banner."
                        : e.Amount == (int)UnityState.Taken ? F(e.Faction) + " is under your Banner by force: its capital is yours."
                        : F(e.Faction) + " stands apart again.";
                case EventKind.Banner:
                    return e.Amount != 0 ? "The Banner flies. The Black Spire can be attacked." : "The Banner is down: a nation stands apart again.";
                case EventKind.Unrest: return "Unrest in the lands you hold by force cost " + e.Amount + " food.";
                case EventKind.Ceded: return "You handed " + T(e.Territory) + " to " + F(e.Other) + ".";
                case EventKind.TreasureGiven: return "You handed " + RelicName(e.Territory) + " to " + F(e.Other) + ".";
                case EventKind.Dread: return "The Dread stands at " + e.Amount + " of " + game.Rules.DreadCap + ".";
                case EventKind.LossPaid: return "The lost battle at " + T(e.Territory) + " cost you " + e.Amount + " gold.";
                case EventKind.Spared: return F(e.Faction) + " took a toll at " + T(e.Territory) + " and went home. It is still yours.";
                default: return null;
            }
        }
    }

    /// <summary>
    /// A meter drawn in code (no child elements): a dark track, a fill that goes from brass to oxblood as it fills,
    /// and quarter ticks. Used for the Elder Pact's Dread.
    /// </summary>
    public sealed class CampaignMeter : VisualElement
    {
        float value;

        public float Value
        {
            get { return value; }
            set { this.value = Mathf.Clamp01(value); MarkDirtyRepaint(); }
        }

        public CampaignMeter()
        {
            AddToClassList("campaign-meter");
            pickingMode = PickingMode.Ignore;
            generateVisualContent += Paint;
        }

        void Paint(MeshGenerationContext ctx)
        {
            var r = contentRect;
            if (float.IsNaN(r.width) || r.width < 4f || r.height < 4f) return;
            var p = ctx.painter2D;
            Bar(p, new Rect(0f, 0f, r.width, r.height), new Color(0.07f, 0.04f, 0.02f, 0.9f));
            float w = (r.width - 4f) * value;
            if (w > 0.5f) Bar(p, new Rect(2f, 2f, w, r.height - 4f), Color.Lerp(new Color(0.78f, 0.6f, 0.26f), new Color(0.72f, 0.16f, 0.12f), value));
            p.strokeColor = new Color(0.94f, 0.86f, 0.66f, 0.55f);
            p.lineWidth = 1f;
            for (int k = 1; k < 4; k++)
            {
                float x = Mathf.Round(r.width * k / 4f);
                p.BeginPath(); p.MoveTo(new Vector2(x, 2f)); p.LineTo(new Vector2(x, r.height - 2f)); p.Stroke();
            }
            p.strokeColor = new Color(0.55f, 0.4f, 0.18f, 1f);
            p.lineWidth = 1.5f;
            p.BeginPath();
            p.MoveTo(new Vector2(0.75f, 0.75f)); p.LineTo(new Vector2(r.width - 0.75f, 0.75f));
            p.LineTo(new Vector2(r.width - 0.75f, r.height - 0.75f)); p.LineTo(new Vector2(0.75f, r.height - 0.75f));
            p.ClosePath(); p.Stroke();
        }

        static void Bar(Painter2D p, Rect r, Color c)
        {
            p.fillColor = c;
            p.BeginPath();
            p.MoveTo(new Vector2(r.xMin, r.yMin)); p.LineTo(new Vector2(r.xMax, r.yMin));
            p.LineTo(new Vector2(r.xMax, r.yMax)); p.LineTo(new Vector2(r.xMin, r.yMax));
            p.ClosePath(); p.Fill();
        }
    }
}
