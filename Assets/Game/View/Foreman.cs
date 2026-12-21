using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>
    /// Does two routine jobs for the person at this screen, once a second, with the orders they could click: merges
    /// three alike soldiers, and fills the places by the lane towers with the helper they placed first. Each has its
    /// switch in the settings. What to do next is <see cref="TownForeman"/>'s; this class only sends it.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public sealed class Foreman
    {
        const int EveryTicks = 10;

        /// <summary>Tests: false keeps him out of a match whatever the settings say; null for the settings.</summary>
        public static bool? Force;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Force = null; }

        MatchSession session;
        BoardPanel board;
        PlacementController placement;
        int helper;         // the kind the player placed first, or -1 until there is one
        readonly List<int> noSite = new List<int>(); // towers with no ground for it, until the map changes
        int siteVersion;
        bool saidMerge, saidHelper;

        /// <summary>After each live tick of the match.</summary>
        public void Tick(MatchRunner runner)
        {
            var s = runner.Match.State;
            if (s.Tick % EveryTicks != 0) return;
            if (session != runner.Session)
            {
                session = runner.Session;
                helper = siteVersion = -1;
                saidMerge = saidHelper = false;
            }
            if (!MayWork(runner)) return;
            var d = runner.Match.Defs;
            int me = runner.HumanPlayer;
            // Seen even while the switch is off, so the kind is the first one placed and not the first one left.
            if (helper < 0) helper = TownForeman.FirstHelper(s, d, me);

            if (GameSettings.ForemanMerges && !HoldsToken())
            {
                int slot = TownForeman.MergeSlot(s, d, me);
                if (slot >= 0)
                {
                    runner.Enqueue(new FuseTokens { Player = me, Slot = slot });
                    Say(ref saidMerge, me, "Foreman merged 3 alike");
                }
            }
            if (GameSettings.ForemanHelpers && helper >= 0 && !Placing())
            {
                if (siteVersion != s.Occupancy.Version) { noSite.Clear(); siteVersion = s.Occupancy.Version; }
                if (TownForeman.NextHelper(s, d, me, helper, noSite, out var at))
                {
                    runner.Enqueue(new PlaceBuilding { Player = me, Def = helper, Origin = at });
                    Say(ref saidHelper, me, "Foreman adds a helper");
                }
            }
        }

        static bool MayWork(MatchRunner runner)
        {
            if (Force == false || runner.IsLoading || runner.Mission != null || runner.Session.Training != null) return false;
            var s = runner.Match.State;
            int me = runner.HumanPlayer;
            if (s.Winner != Winner.None || me < 0 || me >= s.Players.Length || SeatSystem.IsOut(s, me)) return false;
            return runner.Lan ? FirstOfItsTown() : !runner.Session.BotPlaysHuman;
        }

        // LAN: of the people still in the match who share this town, the first in the list does it.
        static bool FirstOfItsTown()
        {
            if (LanGame.Net == null || LanGame.Local == null) return false;
            for (int i = 0; i < LanGame.Peers.Count; i++)
            {
                var p = LanGame.Peers[i];
                if (p.Side != LanGame.LocalSide || LanGame.Net.IsDropped(i)) continue;
                return p.Id == LanGame.LocalId;
            }
            return false;
        }

        // A token in the player's hand: the board stays as it is until it is put down.
        bool HoldsToken()
        {
            if (board == null) board = Object.FindAnyObjectByType<BoardPanel>();
            return board != null && board.HeldUnit >= 0;
        }

        // The player is choosing a spot for a building of their own.
        bool Placing()
        {
            if (placement == null) placement = Object.FindAnyObjectByType<PlacementController>();
            return placement != null && placement.Active;
        }

        static void Say(ref bool said, int me, string text)
        {
            if (said || MatchEvents.Current == null) return;
            said = true;
            MatchEvents.Current.Post(new MatchEvent { Kind = MatchEventKind.Call, Side = me, HeroDef = -1, AskItem = -1, AskBuilding = -1, AskUnit = -1, Text = text });
        }
    }
}
