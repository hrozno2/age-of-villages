using System;
using AgeOfVillages.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// A map on the set-up page and the loading screen. Every map the setup offers has a saved picture: its own ground from
    /// straight above with the trails on it (Resources/Maps, made by MapPictureTest). On it stand, where this seed has them,
    /// the two towns, the towers and the word for a trail. A map without a picture is drawn by MapPreview.
    /// </summary>
    public static class MapPicture
    {
        /// <summary>The map's saved picture, the whole map from edge to edge; null when it has none.</summary>
        public static Texture2D Saved(MapLayout layout) { return Resources.Load<Texture2D>("Maps/" + layout); }

        public static void Show(VisualElement on, MapLayout layout, int seed)
        {
            try
            {
                var ground = Saved(layout);
                if (ground == null)
                {
                    var drawn = MapPreview.Make(layout, seed, 360);
                    on.style.backgroundImage = new StyleBackground(drawn);
                    on.RegisterCallback<DetachFromPanelEvent>(_ => UnityEngine.Object.Destroy(drawn));
                    return;
                }
                on.style.backgroundImage = new StyleBackground(ground);
                var map = MapGenerator.Create(layout, seed);
                foreach (var t in map.LaneTowers) Mark(on, map, t.Origin, 1f, "icon-i-tower", Side(t.Owner));
                for (int p = 0; p < map.TownHalls.Length; p++)
                    MenuUi.Text(Yours(p) ? "You" : "They", "fe-mark__name", Mark(on, map, map.TownHalls[p], 1.5f, "icon-i-hall", "fe-mark--town " + Side(p)));
                var way = map.Lanes[0].Waypoints;
                var word = MenuUi.Text("Trail", "fe-mark__name fe-mark__trail", on);
                Place(word, map, way[way.Length / 2], 0.5f);
            }
            catch (Exception e) { Debug.LogWarning("No picture of " + layout + ": " + e.Message); }
        }

        static bool Yours(int owner) { return Palette.Seen(owner) == 0; }

        static string Side(int owner) { return Yours(owner) ? "fe-mark--us" : "fe-mark--them"; }

        // An icon on the picture; middle: from the tile's corner to the middle of what stands there, in tiles.
        static VisualElement Mark(VisualElement on, MapDef map, TilePos at, float middle, string icon, string cls)
        {
            var mark = MenuUi.Box("fe-mark " + cls, on);
            mark.pickingMode = PickingMode.Ignore;
            Place(mark, map, at, middle);
            mark.Add(HudArt.Icon(icon, "fe-mark__icon"));
            return mark;
        }

        static void Place(VisualElement mark, MapDef map, TilePos at, float middle)
        {
            mark.style.left = Length.Percent(100f * (at.X + middle) / map.Width);
            mark.style.bottom = Length.Percent(100f * (at.Y + middle) / map.Height);
        }
    }
}
