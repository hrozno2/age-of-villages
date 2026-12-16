using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    // Loop-shop round: the bot's build paths and supply wagon, by the same commands a player has.
    public sealed partial class BotController
    {
        bool pathsPicked;
        int repathed; // bit per team slot: moved onto its Survival path once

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
                if (!pathsPicked) want = BuildPaths.DefaultFor(s, d, h);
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
