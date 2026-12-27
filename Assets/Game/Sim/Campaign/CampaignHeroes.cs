using System.Collections.Generic;

namespace AgeOfVillages.Sim.Campaign
{
    /// <summary>A hero who joins the player for good once they win this land. Its place in the list is its place among the five.</summary>
    public sealed class HeroGift
    {
        public string Territory = "", Hero = "";
        public int Index = -1;
    }

    // What stays from the lands the player fought for: heroes who join, and the ruins of the battles.
    public sealed partial class CampaignGame
    {
        /// <summary>Whether this hero rides with the player.</summary>
        public bool HasHero(HeroGift g)
        {
            return State.Owner[g.Index] == State.Player || (State.Heroes != null && State.Heroes[g.Index] != 0);
        }

        // The player takes a land: its hero comes along, and stays even if the land is lost again.
        void HeroJoins(int territory)
        {
            var g = Defs.HeroAt(territory);
            if (g == null || (State.Heroes != null && State.Heroes[territory] != 0)) return;
            if (State.Heroes == null) State.Heroes = new int[TerritoryCount];
            State.Heroes[territory] = 1;
            Add(EventKind.HeroJoined, State.Player, -1, territory, 0, "", -1);
        }

        /// <summary>Whether the player has fought a battle on this land.</summary>
        public bool Scarred(int territory) { return State.Scars != null && State.Scars[territory] != 0; }

        void Scar(int territory)
        {
            if (Lesson) return;
            if (State.Scars == null) State.Scars = new int[TerritoryCount];
            State.Scars[territory] = 1;
        }

        // The heroes who joined ride in the player's five; those who have not yet are left out of it.
        void AddHeroes(BattleSetup b, BattleMission m)
        {
            if (Lesson) return;
            m.HeroSide = b.PlayerAttacks ? 0 : 1;
            foreach (var g in Defs.Heroes) m.Heroes.Add((HasHero(g) ? "" : "-") + g.Hero);
        }
    }
}
