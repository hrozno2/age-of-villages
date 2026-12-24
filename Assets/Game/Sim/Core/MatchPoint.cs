namespace AgeOfVillages.Sim
{
    /// <summary>How every side stood at one moment: its gold, its towers standing and the heroes it brought down. <see cref="MatchLog.Run"/> keeps one a minute.</summary>
    public sealed class MatchPoint
    {
        public int Tick;
        public int[] Gold, Towers, Kills;

        public static MatchPoint Of(MatchState s, GameDefs d)
        {
            int n = s.Players.Length;
            var at = new MatchPoint { Tick = s.Tick, Gold = new int[n], Towers = new int[n], Kills = new int[n] };
            for (int p = 0; p < n; p++)
            {
                at.Gold[p] = s.Players[p].Gold / 1000;
                for (int q = 0; q < n; q++)
                {
                    var foe = Sides.Hostile(s, p, q) ? MatchStats.Of(s, q) : null;
                    if (foe != null) at.Kills[p] += foe.HeroDeaths;
                }
            }
            foreach (var b in s.Buildings)
                if (b.Owner >= 0 && b.Owner < n && b.Hp > 0 && (d.buildings[b.Def].laneTier == 1 || d.buildings[b.Def].laneTier == 2)) at.Towers[b.Owner]++;
            return at;
        }
    }
}
