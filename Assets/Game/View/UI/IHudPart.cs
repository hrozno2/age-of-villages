using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// A self-contained piece of the HUD that a work stream owns. <see cref="HudController"/> builds every part once
    /// after its own setup (and again whenever it rebinds) and refreshes it wherever the HUD refreshes.
    /// </summary>
    public interface IHudPart
    {
        void Build(VisualElement root, MatchRunner runner);
        void Refresh();
    }
}
