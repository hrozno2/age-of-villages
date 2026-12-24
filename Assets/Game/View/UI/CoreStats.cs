using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>One fighting stat as the core game's screens name it. Under: the shown stat whose hover card carries it.</summary>
    public sealed class StatWord
    {
        public string Id, Icon, Name, Unit = "", Help, Under;
        public System.Func<StatLine, int> Now;
        public System.Func<ShopItemDef, int> Item;
    }

    /// <summary>
    /// The core game's stat words (docs/superpowers/specs/2026-12-24-moba-stats-design.md), one list for the hero's card, the
    /// shop and the hover cards. The numbers are the rules' own (<see cref="StreamStats.Of"/> and the defs).
    /// </summary>
    public static class CoreStats
    {
        /// <summary>The hero's card shows the first <see cref="Shown"/>; the rest are in their hover cards and on the items.</summary>
        public const int Shown = 8;

        public static readonly StatWord[] All =
        {
            new StatWord { Id = "ad", Icon = "stat-damage", Name = "Attack Damage", Now = l => l.AttackDamage, Item = i => i.damage, Help = "Physical damage of one shot or blow." },
            new StatWord { Id = "ap", Icon = "stat-power", Name = "Ability Power", Now = l => l.AbilityPower, Item = i => i.abilityPower, Help = "Abilities hit and heal for more." },
            new StatWord { Id = "armor", Icon = "stat-armor", Name = "Armor", Now = l => l.Armor, Item = i => i.armor, Help = "Less physical damage taken: 100 halves it." },
            new StatWord { Id = "mr", Icon = "stat-ward", Name = "Magic Resist", Now = l => l.MagicResist, Item = i => i.magicResist, Help = "Less magic damage taken: 100 halves it." },
            new StatWord { Id = "as", Icon = "stat-aspeed", Name = "Attack Speed", Unit = "%", Now = l => l.AttackSpeed, Item = i => i.attackSpeedPercent, Help = "This much more attacks than without items and levels." },
            new StatWord { Id = "haste", Icon = "stat-haste", Name = "Ability Haste", Now = l => l.AbilityHaste, Item = i => i.abilityHaste, Help = "Abilities are ready sooner: 100 makes them twice as frequent." },
            new StatWord { Id = "ms", Icon = "stat-speed", Name = "Move Speed", Now = l => l.MoveSpeed, Item = i => i.speed, Help = "How fast the hero travels." },
            new StatWord { Id = "range", Icon = "stat-range", Name = "Range", Now = l => l.Range, Item = i => 0, Help = "How far the hero can hit, in tiles." },

            new StatWord { Id = "ls", Icon = "stat-hp", Name = "Life Steal", Unit = "%", Under = "ad", Now = l => l.LifeStealPercent, Item = i => i.lifeStealPercent },
            new StatWord { Id = "armorpen", Icon = "stat-damage", Name = "Armor Penetration", Under = "ad", Now = l => l.ArmorPen, Item = i => i.armorPen },
            new StatWord { Id = "magicpen", Icon = "stat-power", Name = "Magic Penetration", Under = "ap", Now = l => l.MagicPen, Item = i => i.magicPen },
            new StatWord { Id = "hp", Icon = "stat-hp", Name = "Health", Now = l => l.Health, Item = i => i.hp },
            new StatWord { Id = "mana", Icon = "stat-mana", Name = "Mana", Now = l => l.Mana, Item = i => i.mana },
            new StatWord { Id = "hpregen", Icon = "stat-hp", Name = "Health a minute", Unit = "%", Now = l => l.HealthRegen, Item = i => i.regenPercent },
            new StatWord { Id = "manaregen", Icon = "stat-mana", Name = "Mana Regen", Now = l => l.ManaRegen, Item = i => i.manaRegen },
        };

        public static readonly Color ManaBlue = new Color(0.27f, 0.55f, 0.95f);
        static readonly Color Physical = new Color(1f, 0.62f, 0.32f), Magic = new Color(0.74f, 0.6f, 1f), Pure = new Color(1f, 0.98f, 0.92f);

        /// <summary>Wherever a kind of damage shows: physical orange, magic violet, true white.</summary>
        public static Color Colour(DamageKind k) { return k == DamageKind.Magic ? Magic : k == DamageKind.True ? Pure : Physical; }

        /// <summary>A stat's number as the hero's card shows it.</summary>
        public static string Value(StatWord w, StatLine l)
        {
            int v = w.Now(l);
            return w.Id == "range" ? (v / (float)Geo.Tile).ToString("0.#") : v + w.Unit;
        }

        static StatDef Of(List<StatDef> list, string id) { return list != null ? list.Find(x => x.id == id) : null; }

        /// <summary>A hero's, soldier kind's or building's armor and damage kinds, or null.</summary>
        public static StatDef Hero(GameDefs d, int def) { var r = StreamStats.Rules(d); return r != null ? Of(r.heroes, HudArt.HeroId(d, def)) : null; }
        public static StatDef Soldier(GameDefs d, string id) { var r = StreamStats.Rules(d); return r != null ? Of(r.units, id) : null; }
        public static StatDef Building(GameDefs d, string id) { var r = StreamStats.Rules(d); return r != null ? Of(r.buildings, id) : null; }

        /// <summary>"20 Armor, 10 Magic Resist".</summary>
        public static string Resists(StatDef st) { return st.armor + " Armor, " + st.magicResist + " Magic Resist"; }

        /// <summary>A hero's mana now and at most, in whole points (the rules keep it where grit was); false when there is none.</summary>
        public static bool Mana(MatchState s, GameDefs d, HeroState h, out int now, out int max)
        {
            now = max = 0;
            if (!SupportSystem.GritOn(s, d)) return false;
            now = SupportSystem.Of(s, h).Grit / 1000;
            max = SupportSystem.GritMax(s, d, h) / 1000;
            return max > 0;
        }
    }

    /// <summary>The hero card's stats in the core game: eight numbers with their glyphs, each explained under the pointer.</summary>
    public sealed class HeroStatBlock : IHudPart
    {
        public const string BlockName = "hero-statblock";
        const int RefreshTicks = 3;

        readonly Label[] values = new Label[CoreStats.Shown];
        MatchRunner runner;
        HeroPanel panel;
        VisualElement block;
        StatLine line;
        int shownTick, shownHero;

        public void Build(VisualElement root, MatchRunner matchRunner)
        {
            runner = matchRunner;
            block?.RemoveFromHierarchy();
            block = null;
            shownHero = -1;
            if (!CoreScreen.On(runner)) return;
            panel = Object.FindAnyObjectByType<HeroPanel>();
            var ability = root.Q("hero-ability");
            block = HudArt.Box("stat-block", null, BlockName);
            ability.parent.Insert(ability.parent.IndexOf(ability), block);
            for (int i = 0; i < values.Length; i++)
            {
                var w = CoreStats.All[i];
                var cell = HudArt.Box("stat-cell", block, "stat-" + w.Id);
                cell.pickingMode = PickingMode.Position;
                cell.Add(new DrawnIcon(w.Icon, HudArt.Brass));
                values[i] = HudArt.Text("", "stat-cell__value num", cell, "stat-value-" + w.Id);
                HoverCard.Attach(cell, () => Card(w));
            }
        }

        CardInfo Card(StatWord w)
        {
            var c = PanelKit.Words(w.Name + ": " + CoreStats.Value(w, line), w.Icon, w.Help);
            foreach (var x in CoreStats.All) if (x.Under == w.Id) c.Effects.Add(x.Name + ": " + CoreStats.Value(x, line));
            return c;
        }

        public void Refresh()
        {
            if (block == null || runner.Match == null) return;
            var s = runner.Match.State;
            var h = Teams.At(s, runner.HumanPlayer, panel.Slot);
            if (h.Index == shownHero && s.Tick >= shownTick && s.Tick < shownTick + RefreshTicks) return;
            var u = HeroSystem.HeroUnit(s, h);
            if (u == null && h.Index == shownHero) return; // down: its last numbers stay
            shownTick = s.Tick; shownHero = h.Index;
            line = u != null ? StreamStats.Of(s, runner.Match.Defs, u) : default(StatLine);
            for (int i = 0; i < values.Length; i++) PanelKit.Set(values[i], CoreStats.Value(CoreStats.All[i], line));
        }
    }
}
