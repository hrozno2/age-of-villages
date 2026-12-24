using UnityEngine;

namespace AgeOfVillages.View
{
    // The Humans looks of the build board (the table is in PlaceholderModels.BoardLooks.cs).
    public static partial class PlaceholderModels
    {
        static Swatch?[] IronPaint() { return LookPaint(); }
        static void IronRoof(in LookRoof r) { }
        static void IronDress(LookSite at) { }
        static Swatch?[] BarnPaint() { return LookPaint(); }
        static void BarnRoof(in LookRoof r) { }
        static void BarnDress(LookSite at) { }
        static Swatch?[] TentPaint() { return LookPaint(); }
        static void TentRoof(in LookRoof r) { }
        static void TentDress(LookSite at) { }
    }
}
