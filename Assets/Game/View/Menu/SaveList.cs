using System;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The saves in the main menu and the pause menu: the newest ten, one a row. A click on a row loads it; Delete at its
    /// end asks first, with Keep where Delete was, so a double click deletes nothing.
    /// </summary>
    public sealed class SaveList : VisualElement
    {
        const int Most = 10;
        readonly string prefix;
        readonly Func<string, string, Action, Button> button;
        readonly Action<SlotInfo> load;

        /// <summary>button: how the screen makes its buttons (name, text, click). A row's are named prefix + slot, prefix +
        /// "delete-" + slot (Delete, then Keep) and prefix + "gone-" + slot (Delete for good).</summary>
        public SaveList(string prefix, Func<string, string, Action, Button> button, Action<SlotInfo> load)
        {
            this.prefix = prefix; this.button = button; this.load = load;
            AddToClassList("save-list");
            Fill();
        }

        void Fill()
        {
            Clear();
            var slots = SaveSlots.Newest();
            if (slots.Count == 0) MenuUi.Text("No saved match yet", "menu-hint", this);
            for (int i = 0; i < slots.Count && i < Most; i++) Row(MenuUi.Box("save-row", this), MatchLaunch.Describe(slots[i]), false);
            if (slots.Count > Most) MenuUi.Text("Older saves: " + (slots.Count - Most) + ". They come up when you delete one here.", "menu-hint", this, prefix + "older");
        }

        void Row(VisualElement row, SlotInfo save, bool asking)
        {
            row.Clear();
            var line = button(prefix + save.Slot, save.Text, () => load(save));
            line.AddToClassList("save-row__line");
            line.EnableInClassList("menu-button--broken", !save.Loads);
            line.SetEnabled(save.Loads && !asking);
            row.Add(line);
            if (asking)
            {
                var gone = button(prefix + "gone-" + save.Slot, "Delete for good", () => { SaveSlots.Delete(save.Slot); Fill(); });
                gone.AddToClassList("save-row__side");
                gone.AddToClassList("menu-button--danger");
                row.Add(gone);
            }
            var side = button(prefix + "delete-" + save.Slot, asking ? "Keep" : "Delete", () => Row(row, save, !asking));
            side.AddToClassList("save-row__side");
            row.Add(side);
        }
    }
}
