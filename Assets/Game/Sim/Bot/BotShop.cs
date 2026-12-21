using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    // Loop-shop round: the bot's build paths and supply wagon, by the same commands a player has.
    public sealed partial class BotController
    {
        bool pathsPicked;
        int repathed; // bit per team slot: moved onto its Survival path once

        int pickRoll;

        // Hero paths round: the path the bot picks for a hero, a weighted draw (deterministic: the bot's seed, the slot
        // and the hero) so every path comes up: a base weight each, more per item shared with its comp's list, more for a
        // home the town has or a teammate's path already needs (cheaper town). Weights in shopLoop.pick.
        int Pick(MatchState s, GameDefs d, ShopPlayer sp, HeroState h)
        {
            int n = BuildPaths.Count(d, h.Def);
            if (n == 0) return -1;
            var r = Signatures.Rules(d);
            var comp = TeamComps.CompOf(s, d, player);
            var weight = new int[n];
            int total = 0;
            for (int k = 0; k < n; k++)
            {
                var p = BuildPaths.Get(d, h.Def, k);
                int score = System.Math.Max(1, r.botWeightBase);
                if (comp != null && comp.items != null && p.items != null) foreach (var x in comp.items) if (p.items.Contains(x)) score += r.botWeightCompItem;
                int home = Signatures.HomeDef(d, p);
                bool shared = home >= 0 && Signatures.HasComplete(s, player, home);
                for (int slot = 0; slot < sp.Path.Length && !shared; slot++)
                {
                    var o = Teams.At(s, player, slot);
                    if (o == null || o == h || sp.Path[slot] < 0) continue;
                    shared = Signatures.HomeDef(d, BuildPaths.Get(d, o.Def, sp.Path[slot])) == home;
                }
                if (shared) score += r.botWeightHome;
                weight[k] = score; total += score;
            }
            uint x0 = unchecked((uint)pickRoll * 2654435761u ^ (uint)(h.Slot + 1) * 0x85EBCA6Bu ^ (uint)(h.Def + 7) * 0xC2B2AE35u);
            x0 ^= x0 >> 16; x0 = unchecked(x0 * 0x7FEB352Du); x0 ^= x0 >> 15;
            int roll = (int)(x0 % (uint)total);
            for (int k = 0; k < n; k++) { if (roll < weight[k]) return k; roll -= weight[k]; }
            return n - 1;
        }

        // Hero builds: while a hero with the gold for it waits only for the town's stock to start an item of tier
        // shop.botSaveCraftTier or above, the town keeps its wood for it: nothing else that costs wood is ordered but
        // camps (they bring wood in). Without this the walls, levels and buildings take every load as it comes.
        void SaveForCraft(MatchState s, GameDefs d, List<Command> output, int from)
        {
            if (d.shop == null || d.shop.botSaveCraftTier <= 0 || output.Count == from) return;
            int item = ShopSystem.AutoNext(s, d, player, out _, out bool saving);
            if (item < 0 || !saving || d.shop.items[item].tier < d.shop.botSaveCraftTier) return;
            for (int i = output.Count - 1; i >= from; i--)
            {
                var c = output[i];
                bool spends = c is BuyLevel || c is StartResearch || c is UpgradeTower || c is BuyTownWall || c is UpgradeTownWall || c is RepairTownWall
                    || c is FortifyBuilding || c is RepairLaneTower || (c is Trade t && t.Give == Resource.Wood)
                    || (c is PlaceBuilding pb && !Gathering.IsGatherBuilding(d, pb.Def));
                if (spends) output.RemoveAt(i);
            }
        }

        // Paths: each hero on the path that fits the comp (the one it starts on, so normally no command); a hero that
        // keeps dying while still early on its path moves to its Survival path, once. Wagon: sent once enough items
        // (or one old enough) wait for heroes in the field and the town keeps its reserve after paying.
        void ShopLoop(MatchState s, GameDefs d, ShopPlayer sp, List<Command> output)
        {
            var r = d.shopLoop;
            if (!BuildPaths.Active(d)) return;
            for (int slot = 0; slot < sp.Path.Length; slot++)
            {
                var h = Teams.At(s, player, slot);
                if (h == null) continue;
                int want = sp.Path[slot];
                bool picks = Signatures.Active(d);
                if (!pathsPicked && !picks) want = BuildPaths.DefaultFor(s, d, h);
                // Hero paths round: no path until botPickTicks, then the bot's pick (by comp, then a shared home).
                if (picks && want < 0 && PaceSystem.On(s) && (sp.AskedAt == null || slot >= sp.AskedAt.Length || sp.AskedAt[slot] < 0)) continue; // pace: the hero asks first
                if (picks && want < 0) { if (s.Tick < r.pick.botPickTicks + (level != null ? level.pickDelayTicks : 0)) continue; want = Pick(s, d, sp, h); }
                if (picks && Signatures.Locked(s, d, h)) continue;
                if ((repathed & (1 << slot)) == 0 && r.botSurvivalDeaths > 0 && KillCredit.Deaths(s, h) >= r.botSurvivalDeaths && h.Items.Count <= 2)
                {
                    repathed |= 1 << slot;
                    int n = BuildPaths.Count(d, h.Def);
                    for (int k = 0; k < n; k++) if (BuildPaths.Get(d, h.Def, k).kind == "Survival") want = k;
                }
                if (want != sp.Path[slot] && want >= 0) output.Add(new SetBuildPath { Player = player, Hero = slot, Path = want });
            }
            pathsPicked = true;

            if (SupplyWagons.Check(s, d, player) != WagonResult.Ok) return;
            if (s.Players[player].Gold < (r.wagon.costGold + r.botWagonReserveGold) * 1000L) return;
            int items = SupplyWagons.Loadable(s, d, player, sp), oldest = int.MaxValue;
            for (int i = 0; i < sp.Shelf.Count && i < sp.ShelfFor.Count; i++)
            {
                if (sp.ShelfFor[i] < 0) continue;
                var u = HeroSystem.HeroUnit(s, Teams.At(s, player, sp.ShelfFor[i]));
                if (u != null && !Defence.InZone(s, d, player, u.Pos) && sp.ShelfAt[i] < oldest) oldest = sp.ShelfAt[i];
            }
            if (items >= r.botWagonMinItems || (items > 0 && s.Tick - oldest >= r.botWagonWaitTicks))
                output.Add(new SendSupplyWagon { Player = player });
        }
    }
}
