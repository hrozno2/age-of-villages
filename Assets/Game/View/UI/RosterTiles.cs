using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The roster's tiles ("roster-tile-N"), looked up once and kept while they stay on the panel. A query walks the
    /// whole HUD tree, which parts that run every frame cannot afford.
    /// </summary>
    public sealed class RosterTiles
    {
        static readonly string[] Names = MakeNames();
        readonly VisualElement[] tiles = new VisualElement[Names.Length];
        VisualElement root;

        static string[] MakeNames()
        {
            var n = new string[Sim.Teams.MaxSize];
            for (int i = 0; i < n.Length; i++) n[i] = "roster-tile-" + i;
            return n;
        }

        public void Bind(VisualElement root)
        {
            this.root = root;
            for (int i = 0; i < tiles.Length; i++) tiles[i] = null;
        }

        /// <summary>The tile of a slot, or null when the roster has none.</summary>
        public VisualElement Get(int slot)
        {
            if (root == null || slot < 0 || slot >= tiles.Length) return null;
            var t = tiles[slot];
            if (t == null || t.panel == null || t.name != Names[slot]) tiles[slot] = t = root.Q(Names[slot]);
            return t;
        }
    }
}
