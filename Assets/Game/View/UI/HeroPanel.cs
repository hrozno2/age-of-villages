using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// HUD v2: the panel fills the bottom-right selection slot and adds the portrait, role and lane, health ticks,
    /// damage, range and deaths, the ability with its cooldown sweep, six item slots and the next item wanted.
    /// The hero panel (Hud.uxml "hero-panel"): the human's hero by name, level, health, purse and
    /// what it is doing in words, with a button per stance and per focus. A click only enqueues
    /// <see cref="SetHeroStance"/> / <see cref="SetHeroFocus"/>; the hero is never ordered directly. Space jumps the
    /// camera to the hero. A short toast says when the hero dies or reaches a level (Hud.uxml "hero-toast").
    /// </summary>
    [DefaultExecutionOrder(106)]
    [RequireComponent(typeof(UIDocument))]
    public sealed class HeroPanel : MonoBehaviour
    {
        const float ToastSeconds = 4f;
        const int TicksPerSecond = 10;
        static readonly string[] StanceNames = { "Bold", "Steady", "Careful" };
        static readonly string[] FocusNames = { "Push", "Hunt", "Take points", "Guard" };
        static readonly string[] StanceKeys = { "bold", "steady", "careful" };
        static readonly string[] FocusKeys = { "push", "hunt", "points", "guard" };

        MatchRunner runner;
        PlacementController placement;
        UIDocument document;
        RtsCamera rtsCamera;
        VisualElement root, panel, hpFill;
        Label nameLabel, levelLabel, hpLabel, purseLabel, intentLabel, toast;
        readonly Button[] stanceButtons = new Button[3];
        readonly Button[] focusButtons = new Button[4];
        int shownStance = -1, shownFocus = -1, shownLevel = -1, shownHp = int.MinValue, shownMax = -1, shownPurse = -1;
        string shownIntent = "", shownName = "";
        bool shownPointsButton = true;
        int lastLevel = -1, lastMaxHp = 1;
        bool lastAlive = true, toastReady;
        float toastUntil;
        bool shownLaneWord;
        HeroPortrait portrait;
        Label roleLabel, damageLabel, rangeLabel, deathsLabel, nextLabel, abilityName, abilityState;
        Label signatureLabel; // hero paths round
        Label abilityCost, doingLabel;
        int shownWait = -1;
        string shownSignature = "";
        VisualElement hpTicks, abilityIcon;
        RadialCooldown abilitySweep;
        readonly VisualElement[] itemSlots = new VisualElement[6];
        readonly int[] itemShown = new int[6];
        string shownAbilityClass, shownRole = "", shownNext = "";
        int shownTicksMax = -1, shownDamage = -1, shownRange = -1, shownDeaths = -1, shownAbilityDef = -1;

        /// <summary>The team slot of the hero the panel shows and the buttons command (stream B).</summary>
        public int Slot { get; private set; }

        /// <summary>Shows and commands the human's hero in this slot; a slot outside the team is ignored.</summary>
        public void Select(int slot)
        {
            if (runner == null || runner.Match == null || slot < 0 || slot >= runner.Match.State.TeamSize || slot == Slot) return;
            Slot = slot;
            lastMaxHp = 0;
            toastReady = false;
        }

        /// <summary>
        /// Selects the next slot (wrapping) whose hero is alive and moves the camera to it; with the whole team dead,
        /// selects the next slot and leaves the camera.
        /// </summary>
        public void CycleNext()
        {
            if (runner == null || runner.Match == null) return;
            var s = runner.Match.State;
            int n = s.TeamSize;
            if (n < 1) return;
            for (int k = 1; k <= n; k++)
            {
                int slot = (Slot + k) % n;
                if (HeroSystem.HeroUnit(s, Teams.At(s, runner.HumanPlayer, slot)) == null) continue;
                Select(slot);
                JumpToHero();
                return;
            }
            Select((Slot + 1) % n);
        }

        /// <summary>What the hero is doing, in words, for its mode; while dead, the respawn count in whole seconds (rounded up).</summary>
        public static string Intent(HeroState h) { return Intent(h.Mode, h.RespawnTicks); }

        static string Intent(HeroMode mode, int respawnTicks)
        {
            switch (mode)
            {
                case HeroMode.Fight: return "Fighting";
                case HeroMode.Retreat: return "Heading home to heal";
                case HeroMode.Defend: return "Guarding the town";
                case HeroMode.Dead: return "Respawning in " + ((respawnTicks + TicksPerSecond - 1) / TicksPerSecond) + " s";
                case HeroMode.Recall: return "Recalling to the hall";
                case HeroMode.Heal: return "Healing at the hall";
                case HeroMode.Rotate: return "Joining a fight";
                case HeroMode.Group: return "Waiting for the creeps";
                case HeroMode.Jungle: return "Clearing a camp";
                default: return "Pushing the trail";
            }
        }

        /// <summary>The Take points button is only useful on a map that has capture points.</summary>
        public static bool TakePointsVisible(MatchState s) { return s != null && s.Points != null && s.Points.Length > 0; }

        void Awake()
        {
            document = GetComponent<UIDocument>();
            runner = FindAnyObjectByType<MatchRunner>();
            placement = FindAnyObjectByType<PlacementController>();
            rtsCamera = FindAnyObjectByType<RtsCamera>();
        }

        void OnEnable() { if (runner != null) runner.MatchStarted += Bind; }

        void OnDisable() { if (runner != null) runner.MatchStarted -= Bind; root = null; }

        void Bind()
        {
            var doc = document != null ? document.rootVisualElement : null;
            if (doc == null || runner == null || runner.Match == null) return;
            root = doc;
            panel = doc.Q("hero-panel");
            panel.pickingMode = PickingMode.Position;
            PanelKit.Frame(panel);
            WindowFrame.Attach(panel);
            hpFill = doc.Q("hero-hp-fill");
            hpFill.pickingMode = PickingMode.Ignore;
            nameLabel = doc.Q<Label>("hero-name"); levelLabel = doc.Q<Label>("hero-level");
            hpLabel = doc.Q<Label>("hero-hp"); purseLabel = doc.Q<Label>("hero-purse");
            intentLabel = doc.Q<Label>("hero-intent");
            toast = doc.Q<Label>("hero-toast");
            toast.pickingMode = PickingMode.Ignore;
            toast.AddToClassList("hidden");

            var portraitMount = doc.Q("hero-portrait");
            portraitMount.Clear();
            portrait = new HeroPortrait(true, "portrait--panel");
            portraitMount.Add(portrait.Root);
            // The core game: nobody orders a hero, and the card says so first.
            doingLabel = null;
            foreach (var n in new[] { "hero-how", "hero-doing", "hero-items-caption" }) { var old = panel.Q(n); if (old != null) old.RemoveFromHierarchy(); }
            if (CoreScreen.On(runner))
            {
                var top = panel.Q(className: "hero-panel__top");
                top.parent.Insert(top.parent.IndexOf(top), HudArt.Text("Fights without your orders. Help with gear, and with soldiers on the same trail.", "hero-panel__how", null, "hero-how"));
                doingLabel = HudArt.Text("", "hero-panel__now", null, "hero-doing");
                top.parent.Insert(top.parent.IndexOf(top) + 1, doingLabel);
                var lowerRow = panel.Q(className: "hero-panel__lower");
                lowerRow.parent.Insert(lowerRow.parent.IndexOf(lowerRow), HudArt.Text("Items", "hero-panel__how", null, "hero-items-caption"));
            }
            roleLabel = doc.Q<Label>("hero-role");
            hpTicks = doc.Q("hero-hp-ticks");
            damageLabel = doc.Q<Label>("hero-damage"); rangeLabel = doc.Q<Label>("hero-range");
            deathsLabel = doc.Q<Label>("hero-deaths"); nextLabel = doc.Q<Label>("hero-next-item");
            var ability = doc.Q("hero-ability"); ability.Clear();
            abilityIcon = HudArt.Icon(null, "hero-ability__icon");
            abilitySweep = new RadialCooldown();
            abilityIcon.Add(abilitySweep);
            ability.Add(abilityIcon);
            var words = HudArt.Box("hero-ability__words", ability);
            var line = HudArt.Box("hero-ability__line", words);
            abilityName = HudArt.Text("", "hero-ability__name", line, "hero-ability-name");
            abilityState = HudArt.Text("", "hero-ability__state", line, "hero-ability-state");
            ability.pickingMode = PickingMode.Position;
            HoverCard.Attach(ability, AbilityCard); // what it does in numbers
            abilityCost = CoreScreen.On(runner) ? HudArt.Text("", "hero-ability__cost", words, "hero-ability-cost") : null; // the core game: mana, wait, kind of damage
            signatureLabel = HudArt.Text("", "hero-ability__signature hidden", words, "hero-signature"); // hero paths round
            shownSignature = ""; shownSignatureTick = -1;
            var items = doc.Q("hero-items"); items.Clear();
            for (int i = 0; i < itemSlots.Length; i++)
            {
                int at = i;
                itemSlots[i] = HudArt.Box("item-slot", items, "hero-item-" + i);
                itemSlots[i].pickingMode = PickingMode.Position;
                HoverCard.Attach(itemSlots[i], () => ItemCard(at));
                itemShown[i] = -2;
            }
            // The next item: its picture, its name, and the hero's gold filling up to its price.
            var doing = nextLabel.parent;
            var oldNext = panel.Q("hero-next");
            if (oldNext != null) oldNext.RemoveFromHierarchy();
            nextRow = HudArt.Box("hero-next", null, "hero-next");
            nextRow.pickingMode = PickingMode.Position;
            nextPicture = HudArt.Box("pn-slot hero-next__picture", nextRow);
            var nextWords = HudArt.Box("hero-next__words", nextRow);
            nextName = HudArt.Text("", "hero-next__name", nextWords, "hero-next-name");
            var track = HudArt.Box("pn-bar", nextWords);
            nextFill = HudArt.Box("pn-bar__fill pn-bar__fill--gold", track);
            HudArt.Box("pn-price__coin pn-price__coin--gold icon-i-gold", nextRow);
            nextGold = HudArt.Text("", "hero-next__gold num", nextRow, "hero-next-gold");
            HoverCard.Attach(nextRow, () => shownNextItem >= 0 ? GameCards.ForItem(runner.Match.State, runner.Match.Defs, runner.HumanPlayer, shownNextItem) : null);
            var lower = doing.parent;
            lower.parent.Insert(lower.parent.IndexOf(lower) + 1, nextRow);
            shownNextItem = -2; shownNextGold = shownNextPrice = -1;
            shownAbilityClass = null; shownRole = shownNext = "";
            shownRoleKey = shownAbilityStateKey = int.MinValue; shownNextKeyItem = -3;
            shownTicksMax = shownDamage = shownRange = shownDeaths = shownAbilityDef = -1;

            foreach (var caption in doc.Query<Label>(className: "hero-panel__caption").ToList()) caption.text = Wood.Plain(caption.text);
            var stances = doc.Q("hero-stances"); stances.Clear();
            for (int i = 0; i < stanceButtons.Length; i++)
            {
                var stance = (HeroStance)i;
                stanceButtons[i] = AddButton(stances, "hero-stance-" + StanceKeys[i], StanceNames[i], () => SetStance(stance));
                int n = i;
                HoverCard.Attach(stanceButtons[i], () => StanceCard(n));
            }
            var focuses = doc.Q("hero-focuses"); focuses.Clear();
            for (int i = 0; i < focusButtons.Length; i++)
            {
                var focus = (HeroFocus)i;
                focusButtons[i] = AddButton(focuses, "hero-focus-" + FocusKeys[i], FocusNames[i], () => SetFocus(focus));
                int n = i;
                HoverCard.Attach(focusButtons[i], () => PanelKit.Words(focusButtons[n].text, "plan", FocusWords[n]));
            }
            shownStance = shownFocus = shownLevel = shownMax = shownPurse = -1;
            shownHp = int.MinValue;
            shownIntent = shownName = ""; shownIntentKey = int.MinValue;
            shownPointsButton = true;
            toastReady = false;
            shownLaneWord = false;
            // A new match (Play again, a load) starts on the first hero, not on the slot the last match had picked.
            Slot = 0;
        }

        /// <summary>A hero's page for the round i: what they are, and what they do by themselves.</summary>
        public static CardInfo About(Match m, HeroState h)
        {
            var hero = m.Defs.heroes[h.Def];
            var c = new CardInfo { Title = hero.name, IconClass = HudArt.Portrait(m.Defs, h.Def) };
            if (!string.IsNullOrEmpty(hero.story)) c.Effects.Add(hero.story);
            c.Effects.Add(HudArt.RoleWords(m.Defs, h.Def));
            c.Effects.Add(hero.ability.name + ": " + AbilityText(hero.ability, false).Replace("  ·  ", ", "));
            CoreAbilities(m, h, c);
            c.Effects.Add("Level " + h.Level + ", " + h.Items.Count + " pieces of gear. Heroes ride, fight and go home to heal by themselves.");
            return c;
        }

        CardInfo AbilityCard()
        {
            var m = runner != null ? runner.Match : null;
            var h = m != null ? Teams.At(m.State, runner.HumanPlayer, Slot) : null;
            var ab = h != null ? m.Defs.heroes[h.Def].ability : null;
            if (ab == null) return null;
            var c = new CardInfo { Title = ab.name, IconClass = HudArt.Ability(m.Defs, h.Def) };
            foreach (var part in AbilityText(ab, !AgeOfVillages.Sim.Stream.On(m.State)).Split(new[] { "  ·  " }, System.StringSplitOptions.RemoveEmptyEntries)) c.Effects.Add(char.ToUpperInvariant(part[0]) + part.Substring(1));
            CoreAbilities(m, h, c); // the core game: the second ability, and the Sapper's charges
            c.Hint = "The hero uses it by itself";
            return c;
        }

        CardInfo ItemCard(int at)
        {
            var m = runner != null ? runner.Match : null;
            var h = m != null ? Teams.At(m.State, runner.HumanPlayer, Slot) : null;
            if (h == null) return null;
            if (at >= h.Items.Count) return PanelKit.Words("Empty slot", "craft", CoreScreen.On(runner) ? "The town's shop makes the hero's next item" : "The hero buys its next item when it has the gold and the shop has made it");
            var c = GameCards.ForItem(m.State, m.Defs, runner.HumanPlayer, h.Items[at]);
            c.Blocked = "";
            c.Hint = "Carried";
            return c;
        }

        // A stance is how hurt the hero may be before it goes home: the rules' own number.
        CardInfo StanceCard(int stance)
        {
            var m = runner != null ? runner.Match : null;
            var table = m != null ? m.Defs.rules.heroRetreatPercent : null;
            int pct = table != null && stance < table.Count ? table[stance] : 0;
            return PanelKit.Words(StanceNames[stance], "boon", pct > 0 ? "Goes home to heal below " + pct + "% health" : "Never goes home to heal");
        }

        static readonly string[] FocusWords =
        {
            "Marches with the soldiers and takes towers", "Goes after enemy heroes", "Takes and holds the points on the map", "Stays by your town",
        };

        static Button AddButton(VisualElement row, string name, string text, System.Action click)
        {
            var b = new Button(click) { focusable = false, name = name, text = text };
            b.ClearClassList();
            b.AddToClassList("hero-button");
            row.Add(b);
            return b;
        }

        /// <summary>Sends the selected hero this stance.</summary>
        public void SetStance(HeroStance stance)
        {
            if (runner == null || runner.Match == null || (placement != null && placement.InputBlocked)) return;
            runner.Enqueue(new SetHeroStance { Player = runner.HumanPlayer, Hero = Slot, Stance = stance });
        }

        /// <summary>Sends the selected hero this focus.</summary>
        public void SetFocus(HeroFocus focus)
        {
            if (runner == null || runner.Match == null || (placement != null && placement.InputBlocked)) return;
            runner.Enqueue(new SetHeroFocus { Player = runner.HumanPlayer, Hero = Slot, Focus = focus });
        }

        /// <summary>Moves the camera so the selected hero is in the middle of the view (does nothing while it is dead).</summary>
        public void JumpToHero()
        {
            if (runner == null || runner.Match == null) return;
            var s = runner.Match.State;
            var hero = HeroSystem.HeroUnit(s, Teams.At(s, runner.HumanPlayer, Slot));
            if (hero == null) return;
            if (rtsCamera == null) rtsCamera = FindAnyObjectByType<RtsCamera>();
            if (rtsCamera != null) rtsCamera.LookAt(WorldSpace.FromMilli(hero.Pos), rtsCamera.Height);
        }

        void LateUpdate()
        {
            if (root == null) Bind();
            if (root == null || runner.Match == null) return;
            var s = runner.Match.State;
            // The panel shows the selected hero; the roster strip shows the whole team.
            var h = Teams.At(s, runner.HumanPlayer, Slot);
            if (h == null) return;
            ReadHotkey();

            var heroes = runner.Match.Defs.heroes;
            if (heroes == null || h.Def < 0 || h.Def >= heroes.Count) { if (panel != null) panel.style.display = DisplayStyle.None; return; }
            var unit = HeroSystem.HeroUnit(s, h);
            bool alive = unit != null;
            if (alive) lastMaxHp = unit.MaxHp;
            else if (lastMaxHp == 0) lastMaxHp = heroes[h.Def].unit.hp; // picked while down
            int hp = alive ? unit.Hp : 0;
            int max = Mathf.Max(1, lastMaxHp);

            SetText(nameLabel, heroes[h.Def].name, ref shownName);
            if (h.Level != shownLevel)
            {
                levelLabel.text = "Level " + h.Level;
                shownLevel = h.Level;
            }
            if (hp != shownHp || max != shownMax)
            {
                hpLabel.text = hp + " / " + max;
                hpFill.style.width = Length.Percent(100f * hp / max);
                hpFill.EnableInClassList("low", hp * 100 < max * 35);
                shownHp = hp; shownMax = max;
            }
            int purse = h.Purse / 1000;
            if (purse != shownPurse) { purseLabel.text = purse.ToString(); shownPurse = purse; }
            var purseRow = purseLabel.parent?.parent;
            if (purseRow != null) purseRow.style.display = AgeOfVillages.Sim.Stream.On(s) ? DisplayStyle.None : StyleKeyword.Null; // the core game: no hero gold
            // The words are built only when what they say changes (this runs every frame).
            int intentKey = alive ? (int)h.Mode : -1 - (h.RespawnTicks + TicksPerSecond - 1) / TicksPerSecond;
            if (intentKey != shownIntentKey || shownIntent == null)
            {
                SetText(intentLabel, alive ? Intent(h) : Intent(HeroMode.Dead, h.RespawnTicks), ref shownIntent);
                shownIntentKey = intentKey;
            }

            if ((int)h.Stance != shownStance)
            {
                for (int i = 0; i < stanceButtons.Length; i++) stanceButtons[i].EnableInClassList("current", i == (int)h.Stance);
                shownStance = (int)h.Stance;
            }
            if ((int)h.Focus != shownFocus)
            {
                for (int i = 0; i < focusButtons.Length; i++) focusButtons[i].EnableInClassList("current", i == (int)h.Focus);
                shownFocus = (int)h.Focus;
            }
            bool points = TakePointsVisible(s);
            if (points != shownPointsButton)
            {
                focusButtons[(int)HeroFocus.Points].EnableInClassList("hidden", !points);
                shownPointsButton = points;
            }

            bool laneWord = s.Map.Lanes != null && s.Map.Lanes.Length > 0;
            if (laneWord != shownLaneWord)
            {
                focusButtons[(int)HeroFocus.Push].text = laneWord ? "Lane" : FocusNames[(int)HeroFocus.Push];
                shownLaneWord = laneWord;
            }

            UpdateV2(s, runner.Match.Defs, h, unit, alive, max);
            UpdateToast(h, alive);
        }

        void UpdateV2(MatchState s, GameDefs d, HeroState h, Unit unit, bool alive, int max)
        {
            var def = d.heroes[h.Def];
            portrait.Show(d, h, alive);
            var plan = TeamSystem.Of(s, h);
            int roleKey = (h.Def * 64 + h.Lane + 1) * 2 + (plan != null && plan.Roams ? 1 : 0);
            if (roleKey != shownRoleKey || shownRole == null)
            {
                string role = (AgeOfVillages.Sim.Stream.On(s) ? HudArt.RoleWords(d, h.Def) : def.role) + "  ·  " + HeroNames.Lane(s.Map, h.Lane, plan != null && plan.Roams);
                SetText(roleLabel, role, ref shownRole);
                shownRoleKey = roleKey;
            }
            if (max != shownTicksMax) { HealthTicks.Draw(hpTicks, max); shownTicksMax = max; }
            int damage = alive ? unit.Damage : def.unit.damage + ShopSystem.DamageBonus(d, h);
            if (damage != shownDamage) { damageLabel.text = damage.ToString(); shownDamage = damage; }
            int range = def.unit.range / 1000;
            if (range != shownRange) { rangeLabel.text = range.ToString(); shownRange = range; }
            var ev = MatchEvents.Current;
            int deaths = ev != null ? ev.Deaths(h.Index) : 0;
            if (deaths != shownDeaths) { deathsLabel.text = deaths.ToString(); shownDeaths = deaths; }

            var ab = def.ability;
            if (h.Def != shownAbilityDef)
            {
                if (shownAbilityClass != null) abilityIcon.RemoveFromClassList(shownAbilityClass);
                shownAbilityClass = HudArt.Ability(d, h.Def);
                abilityIcon.AddToClassList(shownAbilityClass);
                abilityName.text = ab != null ? ab.name : "";
                shownAbilityDef = h.Def;
                shownWait = -1;
            }
            if (s.Tick != shownSignatureTick || h.Index != shownSignatureHero)
            {
                ShowSignature(s, d, h); // both follow the sim: once a tick, not every frame
                nextWanted = ShopSystem.NextWanted(s, d, h, false);
                if (doingLabel != null) PanelKit.Set(doingLabel, HeroDoing.Line(s, d, h));
                shownSignatureTick = s.Tick; shownSignatureHero = h.Index;
            }
            if (ab != null && plan != null)
            {
                int full = Mathf.Max(1, ShopSystem.AbilityCooldown(d, h, Signatures.AbilityOf(s, d, h).cooldownTicks));
                int left = alive ? plan.AbilityCooldown : full;
                abilitySweep.SetRemaining(left / (float)full);
                if (abilityCost != null && full != shownWait)
                {
                    var st = CoreStats.Hero(d, h.Def);
                    var kind = StreamStats.Kind(st != null ? st.ability : null);
                    var area = StreamHeroes.AreaOf(d, h.Def);
                    abilityCost.text = (st != null ? st.abilityMana + " mana  ·  " : "") + HudArt.Seconds(full) + " s  ·  " + (ab.damage > 0 ? kind + " damage" : "Healing")
                        + (area != null && st != null ? "\n" + area.name + ": " + st.areaMana + " mana  ·  " + HudArt.Seconds(area.cooldownTicks) + " s" : ""); // the second ability, by name
                    abilityCost.style.color = CoreStats.Colour(kind);
                    shownWait = full;
                }
                int stateKey = !alive ? -2 : left <= 0 ? -1 : HudArt.Seconds(left);
                if (stateKey != shownAbilityStateKey)
                {
                    abilityState.text = !alive ? "" : left <= 0 ? "ready" : HudArt.Seconds(left) + " s";
                    shownAbilityStateKey = stateKey;
                }
                abilityState.EnableInClassList("ready", alive && left <= 0);
            }
            ItemSlotsView.Show(d, h, itemSlots, itemShown);
            int next = nextWanted;
            int nextPrice = next >= 0 && d.shop != null && next < d.shop.items.Count ? ShopSystem.PriceGold(d, ShopSystem.Of(s, h.Owner), next) : 0;
            int off = EconSystem.DiscountPercent(s, d, h.Owner); // glue round: the price above is already the discounted one
            if (next != shownNextKeyItem || h.Purse / 1000 != shownNextKeyPurse || nextPrice != shownNextKeyPrice || off != shownNextKeyOff || shownNext == null)
            {
                string nextText = next >= 0 && d.shop != null && next < d.shop.items.Count
                    ? d.shop.items[next].Label + (AgeOfVillages.Sim.Stream.On(s) ? "" : "  ·  " + (h.Purse / 1000) + " / " + nextPrice)
                    : "nothing wanted";
                if (off > 0 && next >= 0) nextText += " (" + off + "% off)";
                SetText(nextLabel, nextText, ref shownNext);
                shownNextKeyItem = next; shownNextKeyPurse = h.Purse / 1000; shownNextKeyPrice = nextPrice; shownNextKeyOff = off;
            }
            ShowNext(d, next, h.Purse / 1000, next >= 0 ? nextPrice : 0);
        }

        VisualElement nextRow, nextPicture, nextFill;
        Label nextName, nextGold;
        int shownNextItem = -2, shownNextGold = -1, shownNextPrice = -1;

        void ShowNext(GameDefs d, int item, int gold, int price)
        {
            if (item != shownNextItem)
            {
                shownNextItem = item;
                nextPicture.Clear();
                if (item >= 0) nextPicture.Add(CoreShop.Icon(d.shop.items[item], "pn-slot__image"));
                nextName.text = item >= 0 ? d.shop.items[item].name : "Wants nothing more";
                nextRow.EnableInClassList("hero-next--none", item < 0);
            }
            if (gold == shownNextGold && price == shownNextPrice) return;
            shownNextGold = gold; shownNextPrice = price;
            nextGold.text = price > 0 ? gold + " / " + price : gold.ToString();
            nextGold.EnableInClassList("hero-next__gold--ok", price > 0 && gold >= price);
            nextFill.style.width = Length.Percent(price > 0 ? Mathf.Min(100f, 100f * gold / price) : 0f);
        }

        /// <summary>
        /// Hero paths round: the line under the ability, e.g. "Lasso Hand: Lasso jumps to a second target · 2/3 items",
        /// "First mark: ... · full at 6 items", "Full: ...", with "· needs a Stable" while the capstone waits for its
        /// home. Greyed until the first mark. "Pick a build for a signature" before the pick; nothing then in the core game, whose heroes follow the faction.
        /// </summary>
        public static string SignatureText(MatchState s, GameDefs d, HeroState h, out int stage)
        {
            stage = 0;
            if (!Signatures.Active(d) || BuildPaths.Count(d, h.Def) == 0) return "";
            var p = Signatures.PathOf(s, d, h);
            if (p == null || p.signature == null) return BuildBoard.On(s, d) ? "" : "Pick a build for a signature";
            stage = Signatures.Stage(s, d, h);
            int owned = Signatures.OwnedOf(s, d, h, BuildPaths.ChosenIndex(s, d, h));
            int mark = Signatures.Rules(d).markItems;
            string head = stage == 2 ? "Full " + p.signature.name : stage == 1 ? p.signature.name + ", first mark" : p.signature.name;
            string tail = stage == 2 ? "" : stage == 1 ? " · full at 6 items" : " · " + System.Math.Min(owned, mark) + "/" + mark + " items";
            if (stage < 2 && StreamItems.On(d)) tail = " · " + (stage == 1 ? "full at " + d.houseRules.stream.fullItems + " completed items" : "starts with the first completed item");
            int home = Signatures.MissingHome(s, d, h);
            if (stage < 2 && home >= 0) tail += " · needs a " + d.buildings[home].name;
            return head + ": " + p.signature.text + tail;
        }

        void ShowSignature(MatchState s, GameDefs d, HeroState h)
        {
            if (signatureLabel == null) return;
            string text = SignatureText(s, d, h, out int stage), style = StyleTag.Mine(s, d, h.Owner);
            if (text.Length > 0 && style != null) text = StyleTag.Coloured(style) + "\n" + text;
            if (text == shownSignature) return;
            shownSignature = text;
            signatureLabel.text = text;
            signatureLabel.EnableInClassList("hidden", text.Length == 0);
            signatureLabel.EnableInClassList("hero-ability__signature--off", stage == 0);
            signatureLabel.EnableInClassList("hero-ability__signature--full", stage == 2);
        }

        // The core game's second ability (and the Sapper's charges) on the ability's card, in the data's words and numbers.
        static void CoreAbilities(Match m, HeroState h, CardInfo c)
        {
            if (!AgeOfVillages.Sim.Stream.On(m.State)) return;
            var a = StreamHeroes.AreaOf(m.Defs, h.Def);
            if (a != null) c.Effects.Add("Also " + a.name + ": " + a.blurb + ", " + (a.damage + a.perLevel * (h.Level - 1)) + " damage to every enemy soldier in " + (a.radius / 1000f).ToString("0.#") + " tiles once " + a.least + " stand together, every " + HudArt.Seconds(a.cooldownTicks) + " s" + (a.heal > 0 ? "; friends there get " + a.heal + " health" : ""));
            var t = m.Defs.houseRules.stream.heroTrap;
            if (StreamHeroes.LaysTraps(m.Defs, h.Def)) c.Effects.Add(t.name + ": " + t.blurb + " (" + (t.damage + t.perLevel * (h.Level - 1)) + " damage round it; at most " + t.most + "; the enemy cannot see them)");
        }

        static string AbilityText(AbilityDef a, bool bonds)
        {
            string text = "";
            if (a.damage > 0) text = a.damage + " damage" + (a.targets > 1 ? " to " + a.targets : "");
            if (a.heal > 0) text += (text.Length > 0 ? ", " : "") + "heals " + a.heal;
            if (a.stunTicks > 0) text += (text.Length > 0 ? ", " : "") + "stuns " + (a.stunTicks / 10f).ToString("0.#") + " s";
            text += (text.Length > 0 ? "  ·  " : "") + "every " + (a.cooldownTicks / 10) + " s";
            if (bonds && a.bondPercent > 0) text += "  ·  bond +" + a.bondPercent + "%";
            return text;
        }

        void UpdateToast(HeroState h, bool alive)
        {
            if (!toastReady)
            {
                // The first reading after a bind is the starting state, not news.
                lastLevel = h.Level; lastAlive = alive; toastReady = true;
                return;
            }
            if (!alive && lastAlive) Say(runner.Match.State.TeamSize > 1 ? nameLabel.text + " died" : "Your hero died");
            else if (h.Level > lastLevel) Say(nameLabel.text + " reached level " + h.Level);
            lastLevel = h.Level; lastAlive = alive;
            if (toastUntil > 0f && Time.unscaledTime >= toastUntil)
            {
                toastUntil = 0f;
                toast.AddToClassList("hidden");
            }
        }

        void Say(string text)
        {
            toast.text = text;
            toast.RemoveFromClassList("hidden");
            toastUntil = Time.unscaledTime + ToastSeconds;
        }

        int shownIntentKey = int.MinValue, shownRoleKey = int.MinValue, shownAbilityStateKey = int.MinValue;
        int shownSignatureTick = -1, shownSignatureHero = -1, nextWanted = -1;
        int shownNextKeyItem = -3, shownNextKeyPurse = -1, shownNextKeyPrice = -1, shownNextKeyOff = -1;

        static void SetText(Label label, string text, ref string shown)
        {
            if (text == shown) return;
            label.text = text;
            shown = text;
        }

        // Space: find the hero. Not while typing into a text field.
        void ReadHotkey()
        {
            var keyboard = Keyboard.current;
            if (keyboard == null || !keyboard.spaceKey.wasPressedThisFrame) return;
            if (Cine.CineCampaign.Playing) return; // Space skips the scene
            var focused = root.panel != null ? root.panel.focusController.focusedElement : null;
            if (focused is TextField) return;
            CycleNext();
        }
    }
}
