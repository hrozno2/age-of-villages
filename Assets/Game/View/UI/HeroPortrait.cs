using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The shared portrait used by the roster tiles, the enemy five, the hero panel and the scoreboard: the hero's
    /// silhouette in a frame (a ring for your side, a rounded square for theirs) in the side colour, a level badge, and
    /// while the hero is dead a greyed face with the respawn seconds over it.
    /// </summary>
    public sealed class HeroPortrait
    {
        public readonly VisualElement Root;
        readonly VisualElement face;
        readonly Label level, respawn;
        int shownDef = -1, shownLevel = -1, shownRespawn = -1;
        string faceClass;

        public HeroPortrait(bool ally, string size = "portrait--tile")
        {
            Root = HudArt.Box("portrait " + size + (ally ? " portrait--ally" : " portrait--enemy"));
            face = HudArt.Icon(null, "portrait__face");
            Root.Add(face);
            level = HudArt.Text("", "portrait__level", Root);
            respawn = HudArt.Text("", "portrait__respawn hidden", Root);
        }

        /// <summary>Shows this hero; cheap when nothing changed.</summary>
        public void Show(GameDefs d, HeroState h, bool alive, bool jailed = false)
        {
            if (h == null) return;
            if (h.Def != shownDef)
            {
                if (faceClass != null) face.RemoveFromClassList(faceClass);
                faceClass = HudArt.Portrait(d, h.Def);
                face.AddToClassList(faceClass);
                shownDef = h.Def;
            }
            if (h.Level != shownLevel) { level.text = h.Level.ToString(); shownLevel = h.Level; }
            int secs = alive ? -1 : HudArt.Seconds(h.RespawnTicks);
            if (secs >= 0 && jailed) secs += 100000; // the core game's Jail: its own words
            if (secs != shownRespawn)
            {
                respawn.EnableInClassList("hidden", secs < 0);
                if (secs >= 0) respawn.text = secs >= 100000 ? "In jail\n" + (secs - 100000) : secs.ToString();
                respawn.EnableInClassList("portrait__respawn--jail", secs >= 100000);
                Root.EnableInClassList("portrait--dead", secs >= 0);
                shownRespawn = secs;
            }
        }
    }
}
