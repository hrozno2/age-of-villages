using System;
using System.Collections.Generic;

namespace AgeOfVillages.Sim
{
    /// <summary>
    /// How the bot plays the Sheriff's Hand. It keeps no memory, reads only what stands on the field, and its level
    /// (defs.json "hand.bots") says how often it looks, how often it takes a good chance, how well it aims and what it
    /// keeps in stock. It asks the same <see cref="SheriffsHand.Check"/> a player does. The dice come from the match's
    /// state, read and not rolled, so a replay without the bot stays the same.
    /// </summary>
    public static class BotHand
    {
        public static HandBotLevel LevelOf(GameDefs d, string id)
        {
            HandBotLevel normal = null;
            foreach (var l in d.hand.bots)
            {
                if (l.id == id) return l;
                if (l.id == BotLevels.Normal) normal = l;
            }
            return normal;
        }

        public static void Think(MatchState s, GameDefs d, int player, string levelId, List<Command> output)
        {
            if (!SheriffsHand.Plays(s)) return;
            var l = LevelOf(d, levelId);
            if (l == null || s.Tick / 10 % Math.Max(1, l.everyTicks / 10) != 0) return;
            if (Takes(s, l, player, 0)) LastRound(s, d, player, l, output);
            if (Takes(s, l, player, 1)) PatchUp(s, d, player, l, output);
            if (Takes(s, l, player, 2)) Dynamite(s, d, player, l, output);
            if (Takes(s, l, player, 3)) Bugle(s, d, player, l, output);
        }

        static bool Takes(MatchState s, HandBotLevel l, int player, int salt) { return Dice(s, player, salt, 100) < l.chancePercent; }

        // 0..sides-1, from the match's generator as it stands, the tick, the seat and a salt; the generator is not moved.
        static int Dice(MatchState s, int player, int salt, int sides)
        {
            uint x = s.Rng.State ^ ((uint)s.Tick * 2654435761u) ^ ((uint)(player * 4 + salt + 1) * 40503u);
            x ^= x << 13; x ^= x >> 17; x ^= x << 5;
            x *= 2246822519u; x ^= x >> 15;
            return (int)(x % (uint)sides);
        }

        static bool Enemy(MatchState s, Unit u, int player) { return u.Hp > 0 && u.Owner >= 0 && u.Owner < s.Players.Length && Sides.Hostile(s, u.Owner, player); }

        static TilePos TileOf(Vec2i p) { return new TilePos(p.X / Geo.Tile, p.Y / Geo.Tile); }

        // The heroes of one side (or of its enemies) within range of the point.
        static int Heroes(MatchState s, int player, Vec2i at, long range, bool enemies)
        {
            int n = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.IsHero && u.Hp > 0 && (enemies ? Enemy(s, u, player) : u.Owner == player) && Geo.DistSq(u.Pos, at) <= range * range) n++;
            }
            return n;
        }

        // The hurt hero in a fight that is worst off.
        static void PatchUp(MatchState s, GameDefs d, int player, HandBotLevel l, List<Command> output)
        {
            if (s.Players[player].Food < (d.hand.patchUp.costFood + l.reserveFood) * 1000L) return;
            Unit worst = null;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (!u.IsHero || u.Owner != player || u.Hp <= 0 || (long)u.Hp * 100 >= (long)l.patchBelowPercent * u.MaxHp) continue;
                if (worst != null && (long)u.Hp * worst.MaxHp >= (long)worst.Hp * u.MaxHp) continue;
                if (Heroes(s, player, u.Pos, d.hand.botSense.fightRange, true) > 0) worst = u;
            }
            if (worst == null) return;
            Send(s, d, player, HandPower.PatchUp, TileOf(worst.Pos), 0, output);
        }

        // The enemy hero whose ground is worth the most: see HandBotLevel.dynamiteScore.
        static void Dynamite(MatchState s, GameDefs d, int player, HandBotLevel l, List<Command> output)
        {
            if (s.Players[player].Wood < (d.hand.dynamite.costWood + l.reserveWood) * 1000L) return;
            if (SheriffsHand.CooldownLeft(s, player, HandPower.Dynamite) > 0) return;
            long r = d.hand.dynamite.radius, rSq = r * r;
            var b = d.hand.botSense;
            int best = l.dynamiteScore - 1;
            var at = default(TilePos);
            bool found = false;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var mark = s.Units[i];
                if (!mark.IsHero || !Enemy(s, mark, player)) continue;
                var tile = TileOf(mark.Pos);
                var c = Geo.TileCenter(tile);
                int score = 0;
                for (int k = 0; k < s.Units.Count; k++)
                {
                    var u = s.Units[k];
                    if (!Enemy(s, u, player) || Geo.DistSq(u.Pos, c) > rSq) continue;
                    if (!u.IsHero) { score += b.fighterWorth; continue; }
                    score += b.heroWorth;
                    if (u.Hp <= SheriffsHand.BlastDamage(d, u)) score += b.finishWorth;
                    if (l.readsStanding && (u.TargetEntityId != 0 || u.StunTicks > 0)) score += b.standingWorth;
                }
                if (score <= best || !SheriffsHand.CanSee(s, d, player, tile)) continue;
                best = score; at = tile; found = true;
            }
            if (!found) return;
            if (l.aimErrorTiles > 0)
            {
                int side = 2 * l.aimErrorTiles + 1;
                at = new TilePos(at.X + Dice(s, player, 4, side) - l.aimErrorTiles, at.Y + Dice(s, player, 5, side) - l.aimErrorTiles);
            }
            Send(s, d, player, HandPower.Dynamite, at, 0, output);
        }

        // An outnumbered hero in a fight, when enough others are in earshot to turn it.
        static void Bugle(MatchState s, GameDefs d, int player, HandBotLevel l, List<Command> output)
        {
            if (l.bugleHelpers <= 0 || SheriffsHand.CooldownLeft(s, player, HandPower.Bugle) > 0) return;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (!u.IsHero || u.Owner != player || u.Hp <= 0) continue;
                int foes = Heroes(s, player, u.Pos, d.hand.botSense.fightRange, true);
                if (foes == 0) continue;
                int here = Heroes(s, player, u.Pos, d.hand.botSense.fightRange, false), all = Heroes(s, player, u.Pos, d.hand.bugle.hearRange, false);
                if (here > foes || all - here < l.bugleHelpers || all < foes) continue;
                Send(s, d, player, HandPower.Bugle, TileOf(u.Pos), 0, output);
                return;
            }
        }

        static void LastRound(MatchState s, GameDefs d, int player, HandBotLevel l, List<Command> output)
        {
            int slot = SheriffsHand.LongestWait(s, player);
            if (slot < 0) return;
            var h = Teams.At(s, player, slot);
            if (h.RespawnTicks < l.lastRoundWaitTicks && !(h.RespawnTicks >= d.hand.botSense.siegeWaitTicks && HeroAi.UnderSiege(s, d, player, out _))) return;
            if (s.Players[player].Gold < (SheriffsHand.LastRoundPrice(d, h) + l.reserveGold) * 1000L) return;
            Send(s, d, player, HandPower.LastRound, s.Map.TownHalls[player], slot, output);
        }

        static void Send(MatchState s, GameDefs d, int player, HandPower power, TilePos at, int hero, List<Command> output)
        {
            if (SheriffsHand.Check(s, d, player, power, at, hero) == HandResult.Ok)
                output.Add(new UseHand { Player = player, Power = power, At = at, Hero = hero });
        }
    }
}
