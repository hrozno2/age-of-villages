using UnityEngine;

namespace AgeOfVillages.View
{
    // What moves on the war table.
    public sealed partial class WarTable
    {
        void BuildLife() { }
        bool LifeFrame(float time, float dt) { return false; }
        void DrawLife(float time, bool soft) { }
    }
}
