using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The Sheriff's Hand in words: the buttons, their hover cards, the line by the pointer and the reason a power is
    /// refused, all from defs.json's "hand" block, so a changed number changes the text.
    /// </summary>
    public static class HandText
    {
        static readonly string[] keys = { "Q", "W", "E", "R" };
        /// <summary>The key of a power: the dynamite leaves W to the camera when WASD moves the view.</summary>
        public static string Key(int power) { return power == 1 && GameSettings.Wasd ? "X" : keys[power]; }

        public static string Name(GameDefs d, HandPower p)
        {
            switch (p)
            {
                case HandPower.PatchUp: return d.hand.patchUp.name;
                case HandPower.Dynamite: return d.hand.dynamite.name;
                case HandPower.Bugle: return d.hand.bugle.name;
                default: return d.hand.lastRound.name;
            }
        }

        /// <summary>What the power costs now, in words; "" when it is free or (Last Round) nobody is down.</summary>
        public static string Price(MatchState s, GameDefs d, int me, HandPower p)
        {
            switch (p)
            {
                case HandPower.PatchUp: return d.hand.patchUp.costFood + " food";
                case HandPower.Dynamite: return d.hand.dynamite.costWood + " wood";
                case HandPower.LastRound:
                    var h = Teams.At(s, me, SheriffsHand.LongestWait(s, me));
                    return h == null ? "" : SheriffsHand.LastRoundPrice(d, h) + " gold";
                default: return "";
            }
        }

        public static string HeroName(GameDefs d, HeroState h)
        {
            return d.heroes != null && h.Def >= 0 && h.Def < d.heroes.Count ? d.heroes[h.Def].name : "A hero";
        }

        static string Clock(int ticks) { return HudArt.Clock(HudArt.Seconds(ticks)); }
        static string Tiles(int milli) { return milli % 1000 == 0 ? (milli / 1000).ToString() : (milli / 1000) + "." + milli % 1000 / 100; }
        static string Heroes(int n) { return n == 1 ? "1 hero" : n + " heroes"; }

        // ---------------- The buttons ----------------

        /// <summary>The button's one line: its key, its name, and the price, or the time until it is ready.</summary>
        public static string Button(MatchState s, GameDefs d, int me, HandPower p, bool aiming)
        {
            string head = Key((int)p) + "   " + Name(d, p) + "   ";
            if (aiming) return head + "pick the ground";
            int left = SheriffsHand.CooldownLeft(s, me, p);
            if (left > 0) return head + Clock(left);
            string price = Price(s, d, me, p);
            return price.Length > 0 ? head + price : p == HandPower.LastRound ? head + "nobody down" : head + "ready";
        }

        /// <summary>What stands under a power's picture: the price, the time until it is ready, or what it waits for.</summary>
        public static string Status(MatchState s, GameDefs d, int me, HandPower p, bool aiming)
        {
            if (aiming) return "aim";
            int left = SheriffsHand.CooldownLeft(s, me, p);
            if (left > 0) return Clock(left);
            string price = Price(s, d, me, p);
            return price.Length > 0 ? price : p == HandPower.LastRound ? "all up" : "ready";
        }

        /// <summary>One fallen hero in the Last Round row: the name and the price (the wait is under its face).</summary>
        public static string Fallen(GameDefs d, HeroState h, bool first)
        {
            return (first ? Key((int)HandPower.LastRound) + ": " : "") + HudArt.ShortName(HeroName(d, h)) + ", " + SheriffsHand.LastRoundPrice(d, h) + " gold";
        }

        public static CardInfo Card(MatchState s, GameDefs d, int me, HandPower p)
        {
            var info = new CardInfo { Title = Name(d, p) };
            var r = d.hand;
            switch (p)
            {
                case HandPower.PatchUp:
                    info.Food = r.patchUp.costFood;
                    info.Effects.Add(r.patchUp.text);
                    info.Effects.Add("+" + r.patchUp.healFlat + " health and " + r.patchUp.healPercent + "% of the hero's full health");
                    break;
                case HandPower.Dynamite:
                    info.Wood = r.dynamite.costWood;
                    info.Effects.Add(r.dynamite.text);
                    info.Effects.Add(r.dynamite.heroFlat + " + " + r.dynamite.heroPercent + "% of full health to a hero, " + r.dynamite.fighterFlat + " + " + r.dynamite.fighterPercent + "% to a fighter");
                    info.Effects.Add("Lands " + r.dynamite.fuseTicks / 10 + "." + r.dynamite.fuseTicks % 10 + " s after you throw it");
                    break;
                case HandPower.Bugle:
                    info.CostNote = "Free";
                    info.Effects.Add(r.bugle.text);
                    info.Effects.Add("Heard " + Tiles(r.bugle.hearRange) + " tiles round the mark; they ride for up to " + HudArt.Seconds(r.bugle.rideTicks) + " s. A hero that is running for its life does not turn.");
                    break;
                default:
                    var h = Teams.At(s, me, SheriffsHand.LongestWait(s, me));
                    if (h != null) info.Gold = SheriffsHand.LastRoundPrice(d, h);
                    info.Effects.Add(r.lastRound.text);
                    info.Effects.Add("Its next wait is " + HudArt.Seconds(r.lastRound.nextWaitTicks) + " s longer");
                    break;
            }
            info.Hint = "Ready again after " + CardInfo.Time(SheriffsHand.CooldownOf(d, p)) + ". Press " + Key((int)p) + (p == HandPower.LastRound ? ", then pick who gets up." : " to aim, click to use, right click to drop it.");
            int left = SheriffsHand.CooldownLeft(s, me, p);
            if (left > 0) info.Blocked = "Ready in " + Clock(left);
            else if (p == HandPower.LastRound && SheriffsHand.LongestWait(s, me) < 0) info.Blocked = "None of your heroes is down";
            return info;
        }

        // ---------------- By the pointer ----------------

        /// <summary>Why not, in words; "" when it can be done.</summary>
        public static string Reason(MatchState s, GameDefs d, int me, HandPower p, HandResult r, int hero)
        {
            switch (r)
            {
                case HandResult.Ok: return "";
                case HandResult.Cooling: return Name(d, p) + " is ready in " + Clock(SheriffsHand.CooldownLeft(s, me, p));
                case HandResult.NoHero: return "None of your heroes is down";
                case HandResult.NotDead: return "This hero is already up";
                case HandResult.OutOfMap: return "Off the edge of the map";
                case HandResult.OutOfSight: return "Nobody of yours can see this ground";
                case HandResult.NobodyHurt: return "No hurt hero of yours here";
                case HandResult.NobodyHears: return "None of your heroes is near enough to hear it";
                case HandResult.CannotAfford: return Short(s, d, me, p, hero);
                default: return "Not in this match";
            }
        }

        static string Short(MatchState s, GameDefs d, int me, HandPower p, int hero)
        {
            var pl = s.Players[me];
            if (p == HandPower.PatchUp) return Missing(d.hand.patchUp.costFood, pl.Food, "food");
            if (p == HandPower.Dynamite) return Missing(d.hand.dynamite.costWood, pl.Wood, "wood");
            var h = Teams.At(s, me, hero);
            return h == null ? "Not enough gold" : Missing(SheriffsHand.LastRoundPrice(d, h), pl.Gold, "gold");
        }

        static string Missing(int cost, long haveMilli, string what)
        {
            long need = (cost * 1000L - haveMilli + 999) / 1000;
            return "You need " + need + " more " + what + " (" + cost + " " + what + ")";
        }

        /// <summary>What the click will do here, and its price.</summary>
        public static string Note(MatchState s, GameDefs d, int me, HandPower p, TilePos tile)
        {
            var at = Geo.TileCenter(tile);
            long r = SheriffsHand.RadiusOf(d, p), rSq = r * r;
            int heroes = 0, fighters = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp <= 0 || Geo.DistSq(u.Pos, at) > rSq) continue;
                if (p == HandPower.Dynamite)
                {
                    if (u.Owner < 0 || u.Owner >= s.Players.Length || !Sides.Hostile(s, u.Owner, me)) continue;
                    if (u.IsHero) heroes++; else fighters++;
                }
                else if (u.IsHero && u.Owner == me && (p != HandPower.PatchUp || u.Hp < u.MaxHp)) heroes++;
            }
            switch (p)
            {
                case HandPower.PatchUp: return "Heals " + Heroes(heroes) + ", " + d.hand.patchUp.costFood + " food";
                case HandPower.Dynamite: return (heroes + fighters == 0 ? "Nobody in the mark now" : Heroes(heroes) + " and " + (fighters == 1 ? "1 fighter" : fighters + " fighters") + " in the mark") + ", " + d.hand.dynamite.costWood + " wood";
                default: return Heroes(heroes) + (heroes == 1 ? " rides here" : " ride here") + ", free";
            }
        }
    }
}
