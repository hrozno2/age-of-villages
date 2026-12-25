using AgeOfVillages.Sim;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Plain words for what a producer makes and how to get more: "Makes 60 gold a minute now · 90 when fully staffed
    /// · +50% when powered", with one entry per Output modifier in its def.
    /// </summary>
    public static class OutputText
    {
        public static string Explain(MatchState s, GameDefs d, Building b)
        {
            var def = d.buildings[b.Def];
            string resource = def.produces.ToLowerInvariant();
            long now = EconomySystem.BuildingOutputPerMinute(s, d, b) / 1000;
            int levelPercent = TownTech.LevelOutputPercent(s, d, b);
            int percent = 100 + Modifiers.Percent(s, d, b, Stat.Output) + levelPercent + Mills.BoostPercent(s, d, b);
            if (percent < 0) percent = 0;
            long full = (long)def.outputPerMinute * percent / 100;

            string text = "Makes " + now + " " + resource + " a minute now";
            text += b.Complete && b.Workers >= def.workers ? " (fully staffed)" : " · " + full + " when fully staffed";
            if (levelPercent > 0) text += " · " + Signed(levelPercent) + " from level " + TownTech.Level(s, b);
            if (Mills.BoostPercent(s, d, b) > 0) text += " · " + Signed(Mills.BoostPercent(s, d, b)) + " from its " + (Stream.On(s) ? "helper" : "windmill");
            if (def.modifiers == null) return text;
            for (int i = 0; i < def.modifiers.Count; i++)
            {
                var mod = def.modifiers[i];
                if (mod.stat != "Output") continue;
                string part = Bonus(d, mod, b);
                if (part.Length > 0) text += " · " + part;
            }
            return text;
        }

        static string Bonus(GameDefs d, ModifierDef mod, Building b)
        {
            string each = Signed(mod.percentEach);
            string cap = mod.maxPercent != 0 && mod.maxPercent != mod.percentEach ? " (up to " + Signed(mod.maxPercent) + ")" : "";
            switch (mod.source)
            {
                case "Powered":
                    return each + (b.Powered ? " from power (on)" : " when powered");
                case "AdjacentBuilding":
                    return each + " per " + What(d, mod.sourceId) + " beside it" + cap;
                case "BuildingInRadius":
                    return each + " per " + What(d, mod.sourceId) + " within " + mod.radius + " tiles" + cap;
                case "TerrainInRadius":
                    return each + " per " + mod.sourceId.ToLowerInvariant() + " tile within " + mod.radius + cap;
                default:
                    return "";
            }
        }

        static string What(GameDefs d, string id)
        {
            if (id == DefIndex.IndustryTag) return "industry";
            int i = DefIndex.Building(d, id);
            return i >= 0 ? d.buildings[i].name.ToLowerInvariant() : id;
        }

        static string Signed(int pct)
        {
            return pct >= 0 ? "+" + pct + "%" : "−" + (-pct) + "%";
        }
    }
}
