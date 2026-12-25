namespace AgeOfVillages.Sim
{
    /// <summary>What a hero is doing now. The view puts each into words.</summary>
    public enum HeroTask { Down, GoesHome, Rests, Guards, Fights, WaitsForSoldiers, WithSoldiers, WithFriend, Helps, Hunts, Walks }

    /// <summary>The rules' own answer to "what is this hero doing?", so that a hero standing still can say why.</summary>
    public static class HeroNow
    {
        public static HeroTask Of(MatchState s, GameDefs d, HeroState h)
        {
            var hero = HeroSystem.HeroUnit(s, h);
            var t = TeamSystem.Of(s, h);
            if (hero == null || t == null) return HeroTask.Down;
            switch (h.Mode)
            {
                case HeroMode.Dead: return HeroTask.Down;
                case HeroMode.Recall:
                case HeroMode.Retreat: return HeroTask.GoesHome;
                case HeroMode.Heal: return HeroTask.Rests;
                case HeroMode.Defend: return HeroTask.Guards;
                case HeroMode.Fight: return HeroTask.Fights;
                case HeroMode.Rotate: return HeroTask.Helps;
                case HeroMode.Jungle: return HeroTask.Hunts;
                case HeroMode.Group:
                    if (t.FollowId != 0) return Friend(s, h, t.FollowId) ? HeroTask.WithFriend : HeroTask.WithSoldiers;
                    if (HeroAi.NearTower(s, d, hero, t.BlockedBy)) return HeroTask.WaitsForSoldiers; // outside a tower that is too strong alone
                    return HeroAi.UnderSiege(s, d, h.Owner, out _) ? HeroTask.Guards : HeroTask.Walks;
            }
            return HeroTask.Walks;
        }

        static bool Friend(MatchState s, HeroState h, int unit)
        {
            foreach (var o in s.Heroes) if (o != h && o.UnitId == unit) return true;
            return false;
        }
    }
}
