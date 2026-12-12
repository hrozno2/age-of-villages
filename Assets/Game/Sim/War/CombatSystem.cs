namespace AgeOfVillages.Sim
{
    public static class CombatSystem
    {
        public static void Step(MatchState s, GameDefs d)
        {
            RemoveDeadUnits(s);
        }

        // Units at 0 Hp or below leave the field, keeping the others in list order, and free their board slot
        // so the next wave refills it.
        static void RemoveDeadUnits(MatchState s)
        {
            int kept = 0;
            for (int i = 0; i < s.Units.Count; i++)
            {
                var u = s.Units[i];
                if (u.Hp > 0) { s.Units[kept++] = u; continue; }
                if (u.Owner < 0 || u.Owner >= s.Players.Length) continue;
                var slots = s.Players[u.Owner].SlotUnitId;
                if (u.Slot >= 0 && u.Slot < slots.Length && slots[u.Slot] == u.Id) slots[u.Slot] = 0;
            }
            s.Units.RemoveRange(kept, s.Units.Count - kept);
        }
    }
}
