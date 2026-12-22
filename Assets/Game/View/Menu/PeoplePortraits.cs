using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// The people screen's portraits, photographed from the game's own hero figures (PortraitStudio) in each people's
    /// look: a plate like a still from a film, one of the people's heroes against their homeland's sky with the name as
    /// its title, and under the poster the eight heroes as they ride for that people, each on their own colour. Until a
    /// photograph is taken the drawn bust (RaceBust) stands in.
    /// </summary>
    public static class PeoplePortraits
    {
        public static readonly string[] Heroes =
        {
            PlaceholderModels.MarshalId, PlaceholderModels.PreacherId, PlaceholderModels.TinkererId, PlaceholderModels.ProspectorId,
            PlaceholderModels.OutlawId, PlaceholderModels.WranglerId, PlaceholderModels.SapperId, PlaceholderModels.SawbonesId,
        };

        /// <summary>Who stands for a people on its plate: the hero that suits its tale best.</summary>
        public static string Lead(string race)
        {
            switch (race)
            {
                case "elf": return PlaceholderModels.WranglerId;
                case "orc": return PlaceholderModels.OutlawId;
                case "glacian": return PlaceholderModels.ProspectorId;
                case "ancient_elf": return PlaceholderModels.PreacherId;
                case "hag": return PlaceholderModels.SawbonesId;
                default: return PlaceholderModels.MarshalId;
            }
        }

        /// <summary>The figures' race id for a people ("" is human).</summary>
        static string Look(string race) { return race == "human" || race == null ? "" : race; }

        /// <summary>The poster's plate: homeland, lead hero, a brass rule and the people's name as the title.</summary>
        public static VisualElement Plate(string race, string name)
        {
            var plate = MenuUi.Box("sk-plate", null);
            plate.pickingMode = PickingMode.Ignore;
            plate.style.backgroundImage = new StyleBackground(PortraitStudio.Homeland(Look(race)));
            var bust = new RaceBust(race);
            bust.AddToClassList("sk-plate__bust");
            plate.Add(bust);
            var photo = MenuUi.Box("sk-plate__photo", plate);
            photo.pickingMode = PickingMode.Ignore;
            Develop(photo, bust, Lead(race), race, PortraitStudio.PlateWidth, PortraitStudio.PlateHeight);
            var shade = MenuUi.Box("sk-plate__shade fe-vignette", plate);
            shade.pickingMode = PickingMode.Ignore;
            var title = MenuUi.Box("sk-plate__title", plate);
            title.pickingMode = PickingMode.Ignore;
            title.style.backgroundImage = new StyleBackground(PortraitStudio.Fade);
            MenuUi.Text(name.ToUpperInvariant(), "sk-plate__name", title);
            return plate;
        }

        /// <summary>The people's eight heroes in a row, each a small face on the hero's own colour.</summary>
        public static VisualElement Riders(string race)
        {
            var row = MenuUi.Box("sk-riders", null);
            row.pickingMode = PickingMode.Ignore;
            foreach (var hero in Heroes)
            {
                var face = MenuUi.Box("sk-rider", row);
                face.pickingMode = PickingMode.Ignore;
                face.style.backgroundImage = new StyleBackground(PortraitStudio.Backdrop(HudArt.HeroColour(hero)));
                var photo = MenuUi.Box("sk-rider__photo", face);
                photo.pickingMode = PickingMode.Ignore;
                Develop(photo, null, hero, race, PortraitStudio.Small, PortraitStudio.Small);
            }
            return row;
        }

        /// <summary>A people's small face for a chip: its lead hero against its homeland.</summary>
        public static VisualElement Face(string race)
        {
            var face = MenuUi.Box("sk-face", null);
            face.pickingMode = PickingMode.Ignore;
            face.style.backgroundImage = new StyleBackground(PortraitStudio.Homeland(Look(race)));
            var bust = new RaceBust(race);
            bust.AddToClassList("sk-face__bust");
            face.Add(bust);
            var photo = MenuUi.Box("sk-face__photo", face);
            photo.pickingMode = PickingMode.Ignore;
            Develop(photo, bust, Lead(race), race, PortraitStudio.Small, PortraitStudio.Small);
            return face;
        }

        // The photograph comes in when it is taken (at once when it was taken before); the stand-in goes.
        static void Develop(VisualElement photo, VisualElement standIn, string hero, string race, int width, int height)
        {
            PortraitStudio.Ask(hero, 0, Look(race), width, height, tex =>
            {
                photo.style.backgroundImage = new StyleBackground(tex);
                if (standIn != null) standIn.style.display = DisplayStyle.None;
            });
        }
    }
}
