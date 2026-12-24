using UnityEngine;

namespace AgeOfVillages.View
{
    // The Elves looks of the build board (the table is in PlaceholderModels.BoardLooks.cs).
    public static partial class PlaceholderModels
    {
        static Swatch?[] LivingPaint() { return LookPaint(); }
        static void LivingRoof(in LookRoof r) { }
        static void LivingDress(LookSite at) { }
        static Swatch?[] SilverPaint() { return LookPaint(); }
        static void SilverRoof(in LookRoof r) { }
        static void SilverDress(LookSite at) { }
        static Swatch?[] SailPaint() { return LookPaint(); }
        static void SailRoof(in LookRoof r) { }
        static void SailDress(LookSite at) { }
    }
}
