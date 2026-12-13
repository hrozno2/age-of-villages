using UnityEngine.UIElements;

namespace AgeOfVillages.View
{
    /// <summary>
    /// A self-contained piece of the HUD that a work stream owns. <see cref="HudController"/> builds every part once
    /// after its own setup (and again whenever it rebinds) and refreshes it wherever the HUD refreshes.
    /// The same instance is kept for the life of the controller, and the document root is not rebuilt on a restart,
    /// so <see cref="Build"/> may be called more than once on the same root: it must first remove whatever its
    /// earlier call added (named elements, callbacks), or a stale copy will answer the next <c>root.Q</c>.
    /// </summary>
    public interface IHudPart
    {
        void Build(VisualElement root, MatchRunner runner);
        void Refresh();
    }
}
