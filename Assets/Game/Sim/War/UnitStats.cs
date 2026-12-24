namespace AgeOfVillages.Sim
{
    /// <summary>Which def a unit's stats come from: a hero reads its hero def's unit, every other unit its unit def, with its
    /// owner's range and speed research (see <see cref="TownTech.UnitDefOf"/>).</summary>
    public static class UnitStats
    {
        public static UnitDef Of(MatchState s, GameDefs d, Unit u)
        {
            if (u.Owner == Camps.Neutral) return Camps.DefOf(d, u);
            var own = PaceSystem.DefOf(s, d, u); // pace: the posse and the siege train keep their own stats
            if (own != null) return Signatures.Faster(s, u, own);
            var def = u.IsHero ? SupportSystem.HeroDef(s, d, Teams.Of(s, u), ShopSystem.MovingDef(s, d, Teams.Of(s, u))) : TownTech.UnitDefOf(s, d, u.Owner, u.Def);
            return StreamItemEffects.Slowed(s, u, StreamDeep.March(s, d, u, StreamLate.Hasty(s, d, u, GrovesAndGalleries.Slowed(s, d, u, WeatherSystem.Stats(s, d, u, TerrainRules.Slowed(s, d, u, FactionSystem.Speed(s, d, u, Signatures.Faster(s, u, def)))))))); // the core game: High noon's quicker march; peoples round: thickets, craters, Deep Winter; weather mechanics round: move speed and range; // hero paths round: Speed buffs; factions round; maps round: dunes and fords
        }
    }
}
