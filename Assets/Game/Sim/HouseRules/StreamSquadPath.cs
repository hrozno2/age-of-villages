using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>One squad path card: its name, the one line under it, and the path each hero rides on it (path ids from
    /// shopLoop.paths; the hero is the path's own).</summary>
    [Serializable]
    public class SquadPathCard
    {
        public string id, name, text;
        /// <summary>The path kind whose colour and picture the card wears (Damage, Survival, Mobility).</summary>
        public string kind;
        public List<string> paths;
    }

    /// <summary>The squad pick's cards and how the bot weighs them: botWeightBase each, botWeightHome for every hero of the
    /// squad whose path's home building the town has standing.</summary>
    [Serializable]
    public class SquadPathRules
    {
        public List<SquadPathCard> cards;
        public int botWeightBase, botWeightHome;
    }

    /// <summary>Picks the squad path card for the player's whole squad (an index into houseRules.stream.squad.cards).</summary>
    public sealed class SetSquadPath : Command
    {
        public int Card;
    }

    /// <summary>
    /// The core game's hero paths: one pick for the whole squad instead of one per hero. Each card is a theme, and every
    /// hero rides its own path of that theme, so the signature it earns fits its role. The squad asks at
    /// shopLoop.pick.askTicks and takes the sensible card by itself after timeoutTicks; the pick can change until a hero
    /// owns lockItems of its path. The per-hero asks of the old game are off while this runs (Signatures.Step).
    /// </summary>
    public static class StreamSquadPath
    {
        static SquadPathRules Rules(GameDefs d) { return d.houseRules != null && d.houseRules.stream != null ? d.houseRules.stream.squad : null; }

        /// <summary>Whether the squad pick runs: the core game with paths, signatures and cards.</summary>
        public static bool Active(MatchState s, GameDefs d)
        {
            var r = Rules(d);
            return Stream.On(s) && Signatures.Active(d) && r != null && r.cards != null && r.cards.Count > 0;
        }

        /// <summary>The cards (null outside the core game).</summary>
        public static List<SquadPathCard> Cards(GameDefs d) { var r = Rules(d); return r != null ? r.cards : null; }

        /// <summary>The index of the card with this id, or -1.</summary>
        internal static int CardOf(GameDefs d, string id)
        {
            var cards = Cards(d);
            for (int c = 0; cards != null && c < cards.Count; c++) if (cards[c].id == id) return c;
            return -1;
        }

        /// <summary>The player's card, or -1 while none is picked.</summary>
        public static int CardOf(MatchState s, int player)
        {
            var a = s.HouseRules.Squad;
            return a != null && player >= 0 && player < a.Length ? a[player] : -1;
        }

        /// <summary>The tick the player's squad asked for its pick, or -1.</summary>
        public static int AskedAt(MatchState s, int player)
        {
            var a = s.HouseRules.SquadAsked;
            return a != null && player >= 0 && player < a.Length ? a[player] : -1;
        }

        /// <summary>The index among the hero def's paths that the card gives it, or -1 when the card has none for it.</summary>
        public static int PathFor(GameDefs d, int card, int heroDef)
        {
            var cards = Cards(d);
            if (cards == null || card < 0 || card >= cards.Count || cards[card].paths == null) return -1;
            int n = BuildPaths.Count(d, heroDef);
            for (int k = 0; k < n; k++) if (cards[card].paths.Contains(BuildPaths.Get(d, heroDef, k).id)) return k;
            return -1;
        }

        /// <summary>Whether the pick can no longer change: a hero of the squad owns lockItems of its path.</summary>
        public static bool Locked(MatchState s, GameDefs d, int player)
        {
            for (int slot = 0; slot < s.TeamSize; slot++) if (Signatures.Locked(s, d, Teams.At(s, player, slot))) return true;
            return false;
        }

        /// <summary>The card the computer takes (and a squad that waited too long): a draw weighted towards the card whose
        /// paths' home buildings the town already has, so it differs from match to match but leans to what is built.</summary>
        public static int Choice(MatchState s, GameDefs d, int player)
        {
            var r = Rules(d);
            int n = r.cards.Count, total = 0;
            var weight = new int[n];
            uint mix = s.Rng.State ^ (uint)(player + 1) * 0x9E3779B9u;
            for (int c = 0; c < n; c++)
            {
                int w = Math.Max(1, r.botWeightBase);
                for (int slot = 0; slot < s.TeamSize; slot++)
                {
                    var h = Teams.At(s, player, slot);
                    if (h == null) continue;
                    if (c == 0) mix = unchecked(mix * 31u + (uint)(h.Def + 1));
                    int k = PathFor(d, c, h.Def);
                    int home = k >= 0 ? Signatures.HomeDef(d, BuildPaths.Get(d, h.Def, k)) : -1;
                    if (home >= 0 && Signatures.HasComplete(s, player, home)) w += r.botWeightHome;
                }
                weight[c] = w; total += w;
            }
            mix ^= mix >> 16; mix = unchecked(mix * 0x7FEB352Du); mix ^= mix >> 15;
            int roll = (int)(mix % (uint)total);
            for (int c = 0; c < n; c++) { if (roll < weight[c]) return c; roll -= weight[c]; }
            return n - 1;
        }

        // Puts every hero of the squad that has a path on this card (how: 1 by command, 2 by itself after the wait).
        static void Pick(MatchState s, GameDefs d, int player, int card, int how)
        {
            var sp = s.Shop != null && player < s.Shop.Players.Length ? s.Shop.Players[player] : null;
            if (sp == null) return;
            s.HouseRules.Squad[player] = card;
            for (int slot = 0; slot < s.TeamSize && slot < sp.Path.Length; slot++)
            {
                var h = Teams.At(s, player, slot);
                int k = h != null ? PathFor(d, card, h.Def) : -1;
                if (k >= 0 && sp.Path[slot] != k) Signatures.Choose(s, d, sp, h, k, how);
            }
        }

        /// <summary>The build board's hero path card: put on the squad as if picked (see BuildBoard).</summary>
        internal static void Set(MatchState s, GameDefs d, int player, int card) { Pick(s, d, player, card, 1); }

        internal static bool Apply(MatchState s, GameDefs d, Command c)
        {
            if (!(c is SetSquadPath q)) return false;
            if (!Active(s, d) || BuildBoard.On(s, d) || q.Player < 0 || q.Player >= s.Players.Length || q.Card < 0 || q.Card >= Cards(d).Count) return true;
            if (CardOf(s, q.Player) == q.Card || Locked(s, d, q.Player)) return true;
            Pick(s, d, q.Player, q.Card, 1);
            return true;
        }

        /// <summary>A pick for one hero (the shop's path rows, a path chosen in the setup) picks the card that holds it.</summary>
        internal static void FromHero(MatchState s, GameDefs d, int player, HeroState h, int path)
        {
            var cards = Cards(d);
            for (int c = 0; c < cards.Count; c++)
                if (PathFor(d, c, h.Def) == path) { Apply(s, d, new SetSquadPath { Player = player, Card = c }); return; }
        }

        /// <summary>Each step: the squad asks once, and takes the sensible card by itself when the wait runs out.</summary>
        internal static void Step(MatchState s, GameDefs d)
        {
            if (!Active(s, d)) return;
            var st = s.HouseRules;
            int n = s.Players.Length;
            if (st.Squad == null || st.Squad.Length != n) st.Squad = Filled(n);
            if (st.SquadAsked == null || st.SquadAsked.Length != n) st.SquadAsked = Filled(n);
            if (BuildBoard.On(s, d)) return; // the build's card replaces the squad's own pick: no ask, no wait
            var r = Signatures.Rules(d);
            for (int p = 0; p < n && p < s.Shop.Players.Length; p++)
            {
                if (st.Squad[p] >= 0) continue;
                var sp = s.Shop.Players[p];
                if (st.SquadAsked[p] < 0 && s.Tick >= r.askTicks)
                {
                    st.SquadAsked[p] = s.Tick;
                    Signatures.Fit(sp, sp.Path.Length);
                    for (int slot = 0; slot < sp.AskedAt.Length; slot++) if (sp.AskedAt[slot] < 0) sp.AskedAt[slot] = s.Tick; // the faces show it asks
                    s.Shop.Add(new ShopEvent { Tick = s.Tick, Kind = ShopEventKind.PathAsked, Player = p, Hero = 0, Item = -1 });
                }
                if (st.SquadAsked[p] >= 0 && s.Tick - st.SquadAsked[p] >= r.timeoutTicks) Pick(s, d, p, Choice(s, d, p), 2);
            }
        }

        static int[] Filled(int n) { var a = new int[n]; for (int i = 0; i < n; i++) a[i] = -1; return a; }

        /// <summary>The bot: its card at shopLoop.pick.botPickTicks.</summary>
        internal static void Bot(MatchState s, GameDefs d, int player, List<Command> output)
        {
            if (!Active(s, d) || BuildBoard.On(s, d) || CardOf(s, player) >= 0 || s.Tick < Signatures.Rules(d).botPickTicks) return;
            output.Add(new SetSquadPath { Player = player, Card = Choice(s, d, player) });
        }

        internal static void Checksum(MatchState s, ref Match.Fnv h)
        {
            var st = s.HouseRules;
            if (st.Squad != null) foreach (int x in st.Squad) h.Add(x);
            if (st.SquadAsked != null) foreach (int x in st.SquadAsked) h.Add(x);
        }
    }
}
