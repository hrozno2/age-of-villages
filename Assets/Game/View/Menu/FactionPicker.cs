using System.Collections.Generic;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>Factions round: reads Resources/factions.json (its own file, next to defs.json).</summary>
    public static class FactionsLoader
    {
        public const string ResourceName = "factions";

        /// <summary>The faction rules, or null (with a warning) when the file is missing or does not fit the defs.</summary>
        public static FactionRules Load(GameDefs defs)
        {
            var asset = Resources.Load<TextAsset>(ResourceName);
            if (asset == null) return null;
            var rules = JsonUtility.FromJson<FactionRules>(asset.text);
            var errors = FactionDefs.Validate(rules, defs);
            if (errors.Count > 0) { Debug.LogWarning("factions.json is inconsistent, factions are off: " + string.Join("; ", errors)); return null; }
            return rules;
        }
    }

    /// <summary>
    /// Factions round: the smallest faction picker, two rows of buttons (yours, the enemy's) on the team screen.
    /// MainMenu adds it with one line; MatchRunner reads <see cref="ForMatch"/> when it makes the match.
    /// </summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class FactionPicker
    {
        /// <summary>The picked faction ids (null: none, today's game).</summary>
        public static string Mine, Theirs;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        static void ResetStatics() { Mine = null; Theirs = null; }

        /// <summary>The factions for a new match, by player, or null when neither side has one.</summary>
        public static string[] ForMatch(int humanPlayer)
        {
            if (Mine == null && Theirs == null) return null;
            var f = new string[2];
            f[humanPlayer == 1 ? 1 : 0] = Mine;
            f[humanPlayer == 1 ? 0 : 1] = Theirs;
            return f;
        }

        /// <summary>Adds the picker to the card (nothing when the game has no faction rules).</summary>
        public static void Add(VisualElement card, GameDefs defs)
        {
            var rules = defs != null ? defs.factions : null;
            if (rules == null || rules.factions == null || rules.factions.Count == 0) return;
            var box = MenuUi.Box("team-comp", card, "faction-picker");
            var info = MenuUi.Text("", "team-comp__line", null, "faction-info");
            Row(box, rules, "YOUR FACTION", "faction-mine", true, info);
            Row(box, rules, "ENEMY FACTION", "faction-theirs", false, info);
            box.Add(info);
            Describe(info, rules, Mine);
        }

        static void Row(VisualElement box, FactionRules rules, string key, string name, bool mine, Label info)
        {
            var row = MenuUi.Box("menu-row", box, name);
            MenuUi.Text(key, "team-enemy__key", row);
            var buttons = new List<Button>();
            var ids = new List<string> { null };
            foreach (var f in rules.factions) ids.Add(f.id);
            foreach (var id in ids)
            {
                string pick = id;
                string label = id == null ? "None" : Short(rules, id);
                Button b = null;
                b = MenuUi.Button(name + "-" + (id ?? "none"), label, () =>
                {
                    if (mine) Mine = pick; else Theirs = pick;
                    for (int i = 0; i < buttons.Count; i++) buttons[i].EnableInClassList("menu-button--primary", ids[i] == pick);
                    Describe(info, rules, pick);
                }, (mine ? Mine : Theirs) == id);
                buttons.Add(b);
                row.Add(b);
            }
        }

        static string Short(FactionRules rules, string id)
        {
            var f = rules.factions[FactionDefs.Index(rules, id)];
            var n = f.name ?? id;
            return n.StartsWith("The ") ? n.Substring(4) : n;
        }

        static void Describe(Label info, FactionRules rules, string id)
        {
            int i = FactionDefs.Index(rules, id);
            if (i < 0) { info.text = "No faction: the town plays as it always has."; return; }
            var f = rules.factions[i];
            info.text = f.name + ": " + f.blurb + "  " + (f.unique != null ? f.unique.name + ": " + f.uniqueText : "") + "  " + f.passiveName + ": " + f.passiveText;
        }
    }
}
