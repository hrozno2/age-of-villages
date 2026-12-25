using System;
using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;

namespace AgeOfVillages.View
{
    /// <summary>What an action is being asked about: the match, the player and the selected building.</summary>
    public sealed class ActionContext
    {
        public MatchState S;
        public GameDefs D;
        public int Player;
        public Building B;
        public MatchRunner Runner;
        public PlacementController Placement;

        public BuildingDef Def { get { return D.buildings[B.Def]; } }
        public void Send(Command c) { if (Runner != null) Runner.Enqueue(c); }
    }

    /// <summary>
    /// One square button in the building panel's action row. Name is the button's element name; Icon a
    /// <see cref="DrawnIcon"/> key (or IconClass an icon class from the shared set); Title the full line ("Buy level 2 —
    /// 30 wood · 10 s"); Cost the short price under the icon. Blocked returns why it cannot be done now ("" when it can);
    /// Progress 0..1 while its job runs (below 0 otherwise); Card fills its hover card. Actions sharing a Group are a
    /// pick-one set (a boon choice) and show together under the group's caption.
    /// </summary>
    public sealed class BuildingAction
    {
        public string Name, Icon, IconClass, Group;
        public Func<string> Title, Cost, Blocked;
        public Func<float> Progress;
        public Func<CardInfo> Card;
        public Action Run;
        /// <summary>What Run costs, for the blocked-resource warning when the stock cannot pay ("the hall upgrade").</summary>
        public Func<TechPrice> Price;
        public string What;
    }

    /// <summary>
    /// The registry the building panel reads: every source adds the actions it has for the selected building, in
    /// registration order. To add actions (walls, repair, Fortify, Outpost, escorts) write one source and register it:
    /// <code>
    /// BuildingActions.Register((c, into) => {
    ///     if (c.Def.id != "townhall") return;
    ///     into.Add(new BuildingAction { Name = "buy-town-wall", Icon = "wall", What = "the town wall",
    ///         Title = () => "Buy the town wall", Cost = () => "200w",
    ///         Blocked = () => "", Run = () => c.Send(new BuyTownWall { Player = c.Player }),
    ///         Card = () => new CardInfo { Title = "Town wall", Icon = "wall" } });
    /// });
    /// </code>
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class BuildingActions
    {
        public delegate void Source(ActionContext c, List<BuildingAction> into);

        static readonly List<Source> sources = new List<Source> { HallTier, Level, BoonActions.Source, Research, Upgrades, FortActions.Source, EconActions.Source };

        /// <summary>Adds a source of actions (once; registering the same one again does nothing).</summary>
        public static void Register(Source source)
        {
            if (!sources.Contains(source)) sources.Add(source);
        }

        public static List<BuildingAction> For(ActionContext c)
        {
            var list = new List<BuildingAction>();
            // A planned or unfinished building has only its Cancel; Demolish comes last on a finished one.
            if (c.B != null && !c.B.Complete) { DemolishActions.Source(c, list); return list; }
            foreach (var src in sources) src(c, list);
            DemolishActions.Source(c, list);
            return list;
        }

        // ---------------- The built-in sources (in the core game the town board has these, and a tower its choice: TowerChoice) ----------------

        static void HallTier(ActionContext c, List<BuildingAction> into)
        {
            if (Stream.On(c.S) || c.Def.id != Sim.Placement.TownHallId) return;
            var d = c.D;
            into.Add(new BuildingAction
            {
                Name = "buy-tier", Icon = "tier", What = "the hall upgrade",
                Title = () =>
                {
                    int tier = TownTech.HallTier(c.S, c.Player);
                    return tier >= TownTech.MaxTier(d) ? TownTech.TierName(d, tier) + ", the last one"
                        : "Grow to " + TownTech.TierName(d, tier + 1) + " — " + BuyPanel.Price(BountyBoard.Price(c.S, c.Player, TownTech.TierPrice(d, tier + 1)));
                },
                Cost = () => Short(BountyBoard.Price(c.S, c.Player, TownTech.TierPrice(d, TownTech.HallTier(c.S, c.Player) + 1)), TownTech.HallTier(c.S, c.Player) >= TownTech.MaxTier(d)),
                Price = () => BountyBoard.Price(c.S, c.Player, TownTech.TierPrice(d, TownTech.HallTier(c.S, c.Player) + 1)),
                Blocked = () =>
                {
                    var r = TownTech.CheckTier(c.S, d, c.Player);
                    return BuyPanel.Reason(r, c.S, d, c.Player, c.B.Id, BountyBoard.Price(c.S, c.Player, TownTech.TierPrice(d, TownTech.HallTier(c.S, c.Player) + 1)));
                },
                Progress = () => Job(c, TechJob.Tier, -1),
                Run = () => c.Send(new BuyHallTier { Player = c.Player }),
                Card = () => GameCards.ForTier(c.S, d, c.Player),
            });
        }

        static void Level(ActionContext c, List<BuildingAction> into)
        {
            if (Stream.On(c.S) || !TownTech.Levels(c.D, c.B)) return;
            if (FortSystem.IsTownWallSection(c.S, c.D, c.B)) return; // wall-edge round: the wall's levels are the Town Wall's
            var d = c.D;
            int max = d.tech != null ? d.tech.maxLevel : 1;
            into.Add(new BuildingAction
            {
                Name = "buy-level", Icon = "level", What = "the next level",
                Title = () =>
                {
                    int level = TownTech.Level(c.S, c.B);
                    return level >= max ? "Level " + level + " (top)" : "Buy level " + (level + 1) + " — " + BuyPanel.Price(BountyBoard.Price(c.S, c.Player, TownTech.LevelPrice(d, c.B.Def, level + 1)));
                },
                Cost = () => { int level = TownTech.Level(c.S, c.B); return Short(BountyBoard.Price(c.S, c.Player, TownTech.LevelPrice(d, c.B.Def, level + 1)), level >= max); },
                Price = () => BountyBoard.Price(c.S, c.Player, TownTech.LevelPrice(d, c.B.Def, TownTech.Level(c.S, c.B) + 1)),
                Blocked = () =>
                {
                    int level = TownTech.Level(c.S, c.B);
                    var r = TownTech.CheckLevel(c.S, d, c.Player, c.B.Id);
                    return BuyPanel.Reason(r, c.S, d, c.Player, c.B.Id, BountyBoard.Price(c.S, c.Player, TownTech.LevelPrice(d, c.B.Def, level + 1)), level + 1);
                },
                Progress = () => Job(c, TechJob.Level, -1),
                Run = () => c.Send(new BuyLevel { Player = c.Player, BuildingId = c.B.Id }),
                Card = () => GameCards.ForLevel(c.S, d, c.Player, c.B),
            });
        }

        static void Research(ActionContext c, List<BuildingAction> into)
        {
            var d = c.D;
            if (d.tech == null || d.tech.research == null || Stream.On(c.S)) return;
            var list = new List<int>();
            TownTech.ResearchSoldBy(d, c.B.Def, list);
            foreach (int r0 in list)
            {
                int r = r0;
                var rd = d.tech.research[r];
                if (rd.stat == TownTech.LaneTowerHp && !TownTech.HasLaneTower(c.S, d, c.B.Owner)) continue;
                int req = TownTech.ResearchIndex(d, rd.requires);
                string reqName = req >= 0 ? d.tech.research[req].name : rd.requires;
                into.Add(new BuildingAction
                {
                    Name = "buy-research-" + rd.id, Icon = ResearchIcon(rd.stat), What = rd.name,
                    Title = () => rd.name + " — " + BuyPanel.Price(BountyBoard.Price(c.S, c.Player, TownTech.ResearchPrice(d, r))),
                    Cost = () => TownTech.Done(c.S, c.Player, r) ? "done" : Short(BountyBoard.Price(c.S, c.Player, TownTech.ResearchPrice(d, r)), false),
                    Price = () => BountyBoard.Price(c.S, c.Player, TownTech.ResearchPrice(d, r)),
                    Blocked = () => BuyPanel.Reason(TownTech.CheckResearch(c.S, d, c.Player, c.B.Id, r), c.S, d, c.Player, c.B.Id,
                        BountyBoard.Price(c.S, c.Player, TownTech.ResearchPrice(d, r)), rd.hallTier, reqName),
                    Progress = () => Job(c, TechJob.Research, r),
                    Run = () => c.Send(new StartResearch { Player = c.Player, BuildingId = c.B.Id, Research = r }),
                    Card = () => GameCards.ForResearch(c.S, d, c.Player, c.B.Id, r),
                });
            }
        }

        static void Upgrades(ActionContext c, List<BuildingAction> into)
        {
            if (Stream.On(c.S)) return;
            var d = c.D;
            var list = new List<int>();
            TownTech.UpgradesOf(d, c.B.Def, list);
            foreach (int u0 in list)
            {
                int u = u0;
                var ud = d.buildings[u];
                into.Add(new BuildingAction
                {
                    Name = "buy-upgrade-" + ud.id, Icon = "upgrade", What = "the " + ud.name,
                    Title = () => ud.name + " — " + BuyPanel.Price(BountyBoard.Price(c.S, c.Player, TownTech.UpgradePrice(d, u))),
                    Cost = () => Short(BountyBoard.Price(c.S, c.Player, TownTech.UpgradePrice(d, u)), false),
                    Price = () => BountyBoard.Price(c.S, c.Player, TownTech.UpgradePrice(d, u)),
                    Blocked = () => BuyPanel.Reason(TownTech.CheckUpgrade(c.S, d, c.Player, c.B.Id, u), c.S, d, c.Player, c.B.Id,
                        BountyBoard.Price(c.S, c.Player, TownTech.UpgradePrice(d, u)), ud.hallTier),
                    Progress = () => Job(c, TechJob.Upgrade, u),
                    Run = () => c.Send(new UpgradeTower { Player = c.Player, BuildingId = c.B.Id, Into = u }),
                    Card = () => GameCards.ForUpgrade(c.S, d, c.Player, c.B, u),
                });
            }
        }

        /// <summary>The running job's fraction when it is this kind (and this subject, unless what is below 0); else -1.</summary>
        public static float Job(ActionContext c, TechJob kind, int what)
        {
            var e = TownTech.Entry(c.S, c.B.Id);
            if (e == null || e.Job != kind || (what >= 0 && e.JobWhat != what) || e.JobTotal <= 0) return -1f;
            return Mathf.Clamp01(e.JobTicks / (float)e.JobTotal);
        }

        /// <summary>"120w 80g" under the icon.</summary>
        /// <summary>Playtest 4: the icon of a research by the stat it raises (the flask for one it does not know).</summary>
        public static string ResearchIcon(string stat)
        {
            switch (stat)
            {
                case "CreepDamage": case "Damage": case "UnitDamage": return "stat-damage";
                case "Armor": return "stat-armor";
                case "CreepHp": case "Hp": case "LaneTowerHp": return "stat-hp";
                case "Speed": case "CreepSpeed": case "AttackSpeed": return "stat-speed";
                case "CreepRange": return "stat-range";
                case "Output": return "stat-output";
                case "Growth": return "stat-growth";
                case "TowerDamage": return "stat-tower";
                default: return "research";
            }
        }

        public static string Short(TechPrice p, bool top)
        {
            if (top) return "top";
            string s = "";
            if (p.Wood > 0) s = p.Wood + "w";
            if (p.Gold > 0) s += (s.Length > 0 ? " " : "") + p.Gold + "g";
            return s.Length == 0 ? "free" : s;
        }
    }
}
