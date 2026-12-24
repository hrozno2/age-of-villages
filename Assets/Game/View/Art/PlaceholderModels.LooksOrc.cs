using UnityEngine;

namespace AgeOfVillages.View
{
    // The Orcs looks of the build board (the table is in PlaceholderModels.BoardLooks.cs).
    public static partial class PlaceholderModels
    {
        static Swatch?[] SpikedPaint() { return LookPaint(); }
        static void SpikedRoof(in LookRoof r) { }
        static void SpikedDress(LookSite at) { }
        static Swatch?[] ScrapPaint() { return LookPaint(); }
        static void ScrapRoof(in LookRoof r) { }
        static void ScrapDress(LookSite at) { }
        static Swatch?[] HidePaint() { return LookPaint(); }
        static void HideRoof(in LookRoof r) { }
        static void HideDress(LookSite at) { }
    }
}
