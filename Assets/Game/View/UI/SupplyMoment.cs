using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Loop-shop round, the power spike: when the human's shelf hands out a batch (heroes at home, or a supply wagon
    /// stop), the banner says "Supplies delivered: N items" with who geared up, the comparison strip's ITEMS cell
    /// flashes, the heroes' roster tiles glow and a gold pillar rises on each of them in the world. A lost wagon gets a
    /// line of its own. Reads the shop's events (ShopState.Events) after each tick.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class SupplyMoment : IHudPart
    {
        const float FlashSeconds = 1.8f;

        MatchRunner runner;
        VisualElement root, items;
        Match boundTo;
        int seen;
        Wagon cart; // ours, as it was at the last look
        float flashUntil = -1f;
        readonly float[] glowUntil = new float[Teams.MaxSize];
        CombatEffects effects;
        readonly RosterTiles tiles = new RosterTiles();

        /// <summary>Batches the human's side was handed since the HUD started (tests).</summary>
        public static int Batches { get; private set; }

        /// <summary>The words of the last banner posted (tests).</summary>
        public static string LastBanner { get; private set; }

        public void Build(VisualElement root, MatchRunner runner)
        {
            this.root = root;
            this.runner = runner;
            items = root.Q("compare-items");
            boundTo = null;
            tiles.Bind(root);
            if (runner != null && runner.GetComponent<WagonView>() == null) runner.gameObject.AddComponent<WagonView>();
            Batches = 0; LastBanner = ""; LastSignature = "";
        }

        public void Refresh()
        {
            var m = runner != null ? runner.Match : null;
            if (m == null || m.State.Shop == null) return;
            var sh = m.State.Shop;
            if (boundTo != m || seen > sh.Total) { boundTo = m; seen = sh.Total; }
            if (seen < sh.Dropped) seen = sh.Dropped;
            if (items == null) items = root.Q("compare-items");
            int me = runner.HumanPlayer;
            for (; seen < sh.Total; seen++)
            {
                var e = sh.Events[seen - sh.Dropped];
                if (e.Kind == ShopEventKind.SignatureMark || e.Kind == ShopEventKind.SignatureFull) { Signature(m, e, me); continue; } // hero paths round
                if (e.Player != me) continue;
                if (e.Kind == ShopEventKind.Delivered && e.Count > 0) Spike(m, e);
                else if (e.Kind == ShopEventKind.WagonLost && Stream.On(m.State)) Robbed(m, me);
                else if (e.Kind == ShopEventKind.Scrapped && Stream.On(m.State)) // the core game: no gold is lost without a word
                    EventFeed.Post(NewsKind.Grey, e.Tick + ":thrown:" + e.Item, "Thrown out, no hero needed it: " + m.Defs.shop.items[e.Item].name + ". " + e.Gold + " gold came back", null, null, "icon-i-gold");
                else if (e.Kind == ShopEventKind.WagonLost && MatchEvents.Current != null)
                    MatchEvents.Current.Post(new MatchEvent { Kind = MatchEventKind.TownAttack, Side = me, HeroDef = -1, Text = "Supply wagon lost", Sub = "Its items are back on the shelf" });
            }
            cart = me < sh.Players.Length ? sh.Players[me].Wagon.Cart : null;
            float now = ViewClock.Time;
            if (items != null) items.EnableInClassList("compare-cell--flash", now < flashUntil);
            for (int slot = 0; slot < m.State.TeamSize && slot < glowUntil.Length; slot++)
            {
                var tile = tiles.Get(slot);
                if (tile != null) tile.EnableInClassList("roster-tile--geared", now < glowUntil[slot]);
            }
        }

        // The core game: what was on the lost wagon and whose it was. The hero still lacks it, so the shop makes it again.
        void Robbed(Match m, int me)
        {
            if (cart == null || cart.Items.Count == 0 || MatchEvents.Current == null) return;
            var h = Teams.At(m.State, me, cart.For[0] < 0 ? -2 - cart.For[0] : cart.For[0]);
            string load = "the " + m.Defs.shop.items[cart.Items[0]].name + " for your " + HudArt.ShortName(MatchEvents.HeroName(m.Defs, h.Def));
            if (cart.Items.Count > 1) load += " and " + (cart.Items.Count - 1) + " more";
            MatchEvents.Current.Post(new MatchEvent { Kind = MatchEventKind.WagonLost, Side = me, HeroDef = -1, Text = load });
        }

        /// <summary>Hero paths round: the words of the last signature banner (tests).</summary>
        public static string LastSignature { get; private set; }

        /// <summary>
        /// Hero paths round: "The Wrangler: Lasso Hand" with "First mark: ..." or "Full signature: ..." under it, for
        /// either side ("Enemy" in front for theirs), and a brass ring on the hero.
        /// </summary>
        void Signature(Match m, ShopEvent e, int me)
        {
            var s = m.State; var d = m.Defs;
            var h = Teams.At(s, e.Player, e.Hero);
            if (h == null || FogOfWar.HidesHero(s, h)) return; // fog of war: an enemy's choice is not told from out of sight
            var p = BuildPaths.Get(d, h.Def, e.Count);
            if (p == null || p.signature == null) return;
            bool full = e.Kind == ShopEventKind.SignatureFull;
            string text = (e.Player == me ? "" : HudArt.Friend(e.Player, me) ? "Allied " : "Enemy ") + MatchEvents.HeroName(d, h.Def) + ": " + p.signature.name;
            string sub = (full ? "Full signature: " : "First mark: ") + p.signature.text;
            LastSignature = text;
            if (effects == null) effects = Object.FindAnyObjectByType<CombatEffects>();
            var u = HeroSystem.HeroUnit(s, h);
            if (u != null && effects != null)
            {
                var at = WorldGround.On(WorldSpace.FromMilli(u.Pos));
                effects.Ring(at, full ? 2.6f : 1.8f, HudArt.Brass, 1.0f);
                if (full) effects.Pillar(at, 4f, HudArt.Brass, 1.4f);
            }
            if (MatchEvents.Current != null)
                MatchEvents.Current.Post(new MatchEvent { Kind = MatchEventKind.Signature, Side = e.Player, HeroDef = h.Def, Text = text, Sub = sub });
        }

        void Spike(Match m, ShopEvent e)
        {
            var s = m.State; var d = m.Defs;
            Batches++;
            float now = ViewClock.Time;
            flashUntil = now + FlashSeconds;
            var names = new List<string>();
            if (effects == null) effects = Object.FindAnyObjectByType<CombatEffects>();
            for (int slot = 0; slot < s.TeamSize && slot < glowUntil.Length; slot++)
            {
                if ((e.HeroMask & (1 << slot)) == 0) continue;
                glowUntil[slot] = now + FlashSeconds + 0.6f;
                var h = Teams.At(s, e.Player, slot);
                names.Add(HudArt.ShortName(MatchEvents.HeroName(d, h.Def)));
                var u = HeroSystem.HeroUnit(s, h);
                if (u != null && effects != null)
                {
                    var at = WorldGround.On(WorldSpace.FromMilli(u.Pos));
                    effects.Pillar(at, 3f, HudArt.Brass, 1.2f);
                    effects.Ring(at, 1.4f, HudArt.Brass, 0.8f);
                }
            }
            string text = "Supplies delivered: " + e.Count + (e.Count == 1 ? " item" : " items");
            string sub = (e.ByWagon ? "The wagon reached " : "Geared up at home: ") + string.Join(", ", names);
            LastBanner = text;
            if (MatchEvents.Current != null)
                MatchEvents.Current.Post(new MatchEvent { Kind = MatchEventKind.Supplies, Side = e.Player, HeroDef = -1, Text = text, Sub = sub });
        }
    }
}
