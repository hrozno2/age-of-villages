using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The shared portrait used by the roster tiles, the enemy five, the hero panel and the scoreboard: the hero's
    /// own figure photographed in its people and side colours (PortraitStudio) on a backdrop in the hero's colour, in a
    /// frame (a ring for your side, a rounded square for theirs) in the side colour, a badge with the hero's ability in
    /// its colour, a level badge, and while the hero is dead a darkened face with the respawn seconds over it. Until the
    /// photograph is taken (and where none can be) the drawn silhouette stands in.
    /// </summary>
    public sealed class HeroPortrait
    {
        public readonly VisualElement Root;
        readonly VisualElement well, face, photo, role;
        readonly Label level, respawn;
        int shownDef = -1, shownOwner = -1, shownLevel = -1, shownRespawn = -1, asked;
        string faceClass, roleClass;

        /// <summary>The colour of the hero shown (for a band beside the portrait).</summary>
        public Color Colour { get; private set; }

        public HeroPortrait(bool ally, string size = "portrait--tile")
        {
            Root = HudArt.Box("portrait " + size + (ally ? " portrait--ally" : " portrait--enemy"));
            well = HudArt.Box("portrait__well", Root);
            face = HudArt.Icon(null, "portrait__face");
            well.Add(face);
            photo = HudArt.Box("portrait__photo hidden", well);
            role = HudArt.Icon(null, "portrait__role");
            Root.Add(role);
            level = HudArt.Text("", "portrait__level", Root);
            respawn = HudArt.Text("", "portrait__respawn hidden", Root);
        }

        /// <summary>Shows this hero; cheap when nothing changed.</summary>
        public void Show(GameDefs d, HeroState h, bool alive, bool jailed = false)
        {
            if (h == null) return;
            if (h.Def != shownDef || h.Owner != shownOwner)
            {
                if (faceClass != null) face.RemoveFromClassList(faceClass);
                faceClass = HudArt.Portrait(d, h.Def);
                face.AddToClassList(faceClass);
                if (roleClass != null) role.RemoveFromClassList(roleClass);
                roleClass = HudArt.Ability(d, h.Def);
                role.AddToClassList(roleClass);
                shownDef = h.Def;
                shownOwner = h.Owner;
                string id = HudArt.HeroId(d, h.Def);
                Colour = HudArt.HeroColour(id);
                role.style.backgroundColor = Colour;
                well.style.backgroundImage = new StyleBackground(PortraitStudio.Backdrop(Colour));
                photo.AddToClassList("hidden");
                face.RemoveFromClassList("hidden");
                AskPhoto(id, h.Owner);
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

        // On its own: a lambda inside Show made Show allocate on every call, photo or not.
        void AskPhoto(string id, int owner)
        {
            int ask = ++asked;
            PortraitStudio.Ask(id, owner, null, PortraitStudio.Small, tex =>
            {
                if (ask != asked) return; // another hero came in since
                photo.style.backgroundImage = new StyleBackground(tex);
                photo.RemoveFromClassList("hidden");
                face.AddToClassList("hidden");
            });
        }
    }
}
